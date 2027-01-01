using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 水裡的生物、長在地上的生物、咬中會中毒的（GameObject.Habitat、PoisonOnHit）
public class HabitatTests
{
    public HabitatTests() => TestData.Load();

    // 空的一區，左半邊是陸地，x 30 以右是淺水，50 以右是深水；冒險者站在 (10, 12)
    private static GameState Shore()
    {
        var g = new GameState(5, openField: true);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++) g.Zone.Add(GameObjectFactory.Create(x < 30 ? "Dirt" : x < 50 ? "ShallowWater" : "Water"), x, y);
        g.Zone.TryMove(g.Player, 10, 12);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        return g;
    }

    private static GameObject Put(GameState g, string blueprint, int x, int y)
    {
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, x, y);
        return o;
    }

    [Theory]
    [InlineData("Glowfish", false, true, true)]
    [InlineData("RiverFish", false, true, true)]
    [InlineData("Jellyfish", false, true, true)]
    [InlineData("Croc", true, true, true)]
    [InlineData("Hydra", true, true, true)]
    [InlineData("LizardMan", true, true, true)]
    [InlineData("Wolf", true, true, true)]
    public void 誰進得了哪裡(string blueprint, bool land, bool shallow, bool deep)
    {
        var g = Shore();
        var o = GameObjectFactory.Create(blueprint);
        Assert.Equal((land, shallow, deep), (g.Zone.CanEnter(o, 20, 5), g.Zone.CanEnter(o, 40, 5), g.Zone.CanEnter(o, 60, 5)));
        Assert.Equal((true, true, true), (g.Zone.CanEnter(g.Player, 20, 5), g.Zone.CanEnter(g.Player, 40, 5), g.Zone.CanEnter(g.Player, 60, 5)));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 魚游來游去都不上岸_深水看得過去也射得過去()
    {
        var g = Shore();
        var fish = Put(g, "RiverFish", 31, 12);
        var jelly = Put(g, "Jellyfish", 33, 12);
        g.Zone.TryMove(g.Player, 28, 12);
        var spots = new HashSet<(int, int)>();
        for (var i = 0; i < 200; i++)
        {
            g.Wait();
            spots.Add((fish.X, fish.Y));
            Assert.All(new[] { fish, jelly }, o => Assert.True(o.X >= 30));
        }
        Assert.True(spots.Count > 3);
        Assert.False(MissileCombat.Blocks(g.Zone, 60, 12));
        Assert.False(g.Zone.BlocksSight(60, 12));
    }

    [Fact]
    public void 跟深水裡的魚換位置_先問要不要下水()
    {
        var g = Shore();
        g.Zone.TryMove(g.Player, 49, 12);
        var fish = Put(g, "Glowfish", 50, 12);
        Assert.False(g.IsHostile(fish));
        g.PlayerStep(1, 0);
        Assert.Equal((49, 50), (g.Player.X, fish.X));
        Assert.Contains("下水游泳", g.Log[^1]);
        g.PlayerStep(1, 0);
        Assert.Equal(50, g.Player.X);
        Assert.NotEqual(50, fish.X);
    }

    [Theory]
    [InlineData("PuffMushroom")]
    [InlineData("ManEatingFlower")]
    public void 長在地上的從不離開_只打旁邊的_換不了位置(string blueprint)
    {
        var g = Shore();
        var plant = Put(g, blueprint, 14, 12);
        plant.GetPart<Brain>()!.Faction = "Goblins";
        plant.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        for (var i = 0; i < 30; i++) g.Wait();
        Assert.Equal((14, 12), (plant.X, plant.Y));
        Assert.DoesNotContain(g.Log, l => l.Contains(plant.Name) && l.Contains(g.Player.Name));
        g.Zone.TryMove(g.Player, 13, 12);
        for (var i = 0; i < 30; i++) g.Wait();
        Assert.Contains(g.Log, l => l.Contains(plant.Name));
        plant.ApplyEffect(new ConfusedEffect { Duration = 20, Level = 2, MentalPenalty = 3 });
        plant.ApplyEffect(new TerrifiedEffect { Duration = 40, Source = g.Player });
        for (var i = 0; i < 30; i++) g.Wait();
        Assert.Equal((14, 12), (plant.X, plant.Y));

        plant.RemoveEffects(_ => true);
        plant.GetPart<Brain>()!.Faction = "";
        plant.GetPart<Brain>()!.Opinions = "";
        Assert.False(g.IsHostile(plant));
        g.PlayerStep(1, 0);
        Assert.Equal((13, 14), (g.Player.X, plant.X));
    }

    [Theory]
    [InlineData("CaveSpider")]
    [InlineData("GiantScorpion")]
    public void 咬中會中毒_體質夠高就擋得下大半(string blueprint)
    {
        double Share(int constitution)
        {
            var poisoned = 0;
            for (var i = 0; i < 400; i++)
            {
                var victim = GameObjectFactory.Create("Goblin");
                victim.GetStat(Stats.Constitution)!.BaseValue = constitution;
                var e = AttackHitEvent.FromPool();
                (e.Attacker, e.Target, e.Rng) = (GameObjectFactory.Create(blueprint), victim, new Random(i));
                e.Attacker.FireEvent(e);
                e.Return();
                if (victim.GetEffect<PoisonedEffect>() is not { } poison) continue;
                poisoned++;
                Assert.InRange(poison.Duration, 6, 9);
                Assert.Equal(("3d3", 15), (poison.DamageDice, poison.Level));
            }
            return poisoned / 400.0;
        }
        // 修正 0 要擲 15 以上（70% 中毒）；修正 +5 要擲 10 以上（45%）
        Assert.InRange(Share(16), 0.62, 0.78);
        Assert.InRange(Share(26), 0.37, 0.53);
    }

    [Fact]
    public void 真的被巨蜘蛛咬到就中毒()
    {
        var g = Shore();
        var spider = Put(g, "CaveSpider", 11, 12);
        spider.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        for (var i = 0; i < 100 && !g.Player.HasEffect<PoisonedEffect>(); i++) g.Wait();
        Assert.True(g.Player.HasEffect<PoisonedEffect>());
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 水裡的生物生成時都在水裡()
    {
        var world = new ZoneManager(11);
        var count = 0;
        foreach (var land in new[] { "WorldReedMarsh", "WorldRiver", "WorldGreatLake", "WorldCoralReef" })
        {
            var zones = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
                where world.TerrainAt(x, y) == land && world.HomeOf(x, y) == null select (x, y)).Take(12).Select(p => world.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();
            Assert.All(zones, z => Assert.Contains(z.AllObjects(), o => o.IsWater));
            foreach (var o in zones.SelectMany(z => z.Creatures).Where(o => o.WaterOnly))
            {
                count++;
                Assert.Contains(o.Zone!.ObjectsAt(o.X, o.Y), w => w.IsWater);
            }
        }
        Assert.True(count > 10);
    }

    // 近的湖住的是岸邊地形的生物，發光魚另外放；海也用大湖那一張生物表，不能跟著有
    [Fact]
    [Trait("Speed", "Slow")]
    public void 近的湖與大湖都有發光魚_海與蘆葦沼沒有()
    {
        List<Zone> Some(string land, int most) => (from seed in Enumerable.Range(1, 8) let world = new ZoneManager(seed)
            from p in (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
                where world.TerrainAt(x, y) == land && world.SettlementAt(x, y) == null select (x, y)).Take(5)
            select world.GetZone(p.x, p.y, Zone.SurfaceZ)).Take(most).ToList();
        int Fish(Zone z) => z.Creatures.Count(o => o.Blueprint == "Glowfish");
        foreach (var land in new[] { TerrainFeatures.SmallLake, TerrainFeatures.Lake })
        {
            var zones = Some(land, 20);
            Assert.True(zones.Count >= 10, land);
            // 75% 的區有，留寬一點
            Assert.InRange(zones.Count(z => Fish(z) > 0) / (double)zones.Count, 0.45, 1);
            Assert.All(zones, z => Assert.InRange(Fish(z), 0, 8));
        }
        foreach (var land in new[] { TerrainFeatures.Sea, TerrainFeatures.Shoal, TerrainFeatures.DeepSea, "WorldReedMarsh" }) Assert.All(Some(land, 10), z => Assert.Equal(0, Fish(z)));
    }
}
