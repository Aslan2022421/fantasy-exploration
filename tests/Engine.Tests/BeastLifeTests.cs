using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// G15 公母、成年與幼崽：野獸有公母（看得到）；一群偶爾有幼崽（名字看得到、較小較弱、跟著成年走）；R25 野外散著放的也帶幼崽、切肉都一份；人、怪物、蟲、不死族沒有
public class BeastLifeTests
{
    public BeastLifeTests() => TestData.Load();

    [Fact]
    public void 野獸有公母_人怪物蟲不死族沒有()
    {
        var sexes = new HashSet<BeastSex>();
        var rng = new Random(3);
        for (var i = 0; i < 30; i++) sexes.Add(GameObjectFactory.Create("Wolf", new Random(i)).GetPart<BeastLife>()!.Sex);
        Assert.Equal(2, sexes.Count);
        Assert.NotNull(GameObjectFactory.Create("Deer").GetPart<BeastLife>());
        Assert.NotNull(GameObjectFactory.Create("Camel").GetPart<BeastLife>());
        Assert.NotNull(GameObjectFactory.Create("Horse").GetPart<BeastLife>());
        foreach (var name in new[] { "Goblin", "Villager", "Skeleton", "CaveSpider", "GiantBeetle", "Ogre" })
            Assert.Null(GameObjectFactory.Create(name).GetPart<BeastLife>());
        var look = GameObjectFactory.Create("Wolf").GetPart<BeastLife>()!.Text;
        Assert.Contains("的。", look);
        Assert.True(look.StartsWith("公") || look.StartsWith("母"));
    }

    [Fact]
    public void 幼崽名字看得到_比較小比較弱_切肉一份_跟著成年走()
    {
        // 一群裡偶爾有幼崽（多試幾群）
        var young = new List<GameObject>();
        for (var seed = 0; seed < 80 && young.Count == 0; seed++)
        {
            var g = new GameState(5) { UseLight = false };
            var zone = g.Zone;
            foreach (var o in zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) zone.Remove(o);
            var rng = new Random(seed);
            var reach = new bool[Zone.Width, Zone.Height];
            for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++)
                reach[x, y] = zone.ObjectsAt(x, y).All(o => o.GetPart<Physics>()?.Solid != true) && x > 2 && x < Zone.Width - 2 && y > 2 && y < Zone.Height - 2;
            young = ZoneBuilder.AddPack(zone, "Wolf", 5, rng, reach).Where(o => o.GetPart<BeastLife>() is { Young: true }).ToList();
        }
        Assert.NotEmpty(young);
        var cub = young[0];
        var adult = GameObjectFactory.Create("Wolf");
        Assert.StartsWith("幼", cub.Name);
        Assert.True(cub.Stat(Stats.Hitpoints) < adult.Stat(Stats.Hitpoints));
        Assert.True(cub.Stat(Stats.Strength) < adult.Stat(Stats.Strength));
        Assert.True(cub.GetPart<Corpse>()!.Weight < adult.GetPart<Corpse>()!.Weight);

        // 肉：成年與幼崽都一份（R25）
        var g2 = new GameState(5) { UseLight = false };
        g2.Actions.VaryEnergy = false;
        foreach (var o in g2.Zone.AllObjects().Where(o => o != g2.Player && o.IsCreature).ToList()) g2.Zone.Remove(o);
        TestData.NeverThirsty(g2);
        TestData.Look(g2);
        var cub2 = GameObjectFactory.Create("Wolf");
        cub2.GetPart<BeastLife>()!.GetType().GetMethod("MakeYoung", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(cub2.GetPart<BeastLife>(), null);
        var adult2 = GameObjectFactory.Create("Wolf");
        adult2.GetPart<Corpse>()!.Chance = 100;
        cub2.GetPart<Corpse>()!.Chance = 100;
        g2.Zone.Add(adult2, g2.Player.X, g2.Player.Y);
        g2.Zone.Add(cub2, g2.Player.X, g2.Player.Y);
        Damage.Deal(adult2, 1000);
        Damage.Deal(cub2, 1000);
        var corpses = g2.Zone.ObjectsAt(g2.Player.X, g2.Player.Y).Where(o => o.HasPart<Butcherable>()).ToList();
        Assert.Equal(2, corpses.Count);
        Assert.All(corpses, c => Assert.Equal(1, c.GetPart<Butcherable>()!.Amount));

        // 幼崽沒事時會往成年同一種走過去
        var g3 = new GameState(5) { UseLight = true };
        foreach (var o in g3.Zone.AllObjects().Where(o => o != g3.Player && o.IsCreature).ToList()) g3.Zone.Remove(o);
        var parent = GameObjectFactory.Create("Wolf");
        var baby = GameObjectFactory.Create("Wolf");
        baby.GetPart<BeastLife>()!.GetType().GetMethod("MakeYoung", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(baby.GetPart<BeastLife>(), null);
        var (dx, dy) = TestData.FreeDir(g3);
        g3.Zone.Add(parent, g3.Player.X + dx * 2, g3.Player.Y + dy * 2);
        g3.Zone.Add(baby, g3.Player.X + dx * 3, g3.Player.Y + dy * 3);
        g3.Zone.TryMove(parent, g3.Player.X + dx * 2, g3.Player.Y + dy * 2);
        var before = Math.Max(Math.Abs(parent.X - baby.X), Math.Abs(parent.Y - baby.Y));
        for (var i = 0; i < 15 && Math.Max(Math.Abs(parent.X - baby.X), Math.Abs(parent.Y - baby.Y)) >= before; i++) g3.Wait();
        Assert.True(Math.Max(Math.Abs(parent.X - baby.X), Math.Abs(parent.Y - baby.Y)) <= 1);
    }

    // R25：野外的野獸是一只一只散著放，同一種兩只以上也照樣有機會帶幼崽
    [Fact]
    public void 野外散著放的野獸也會帶幼崽()
    {
        var g = new GameState(5) { UseLight = false };
        var zm = g.World;
        var spot = (from x in Enumerable.Range(0, 80) from y in Enumerable.Range(0, 25)
                    where zm.SettlementAt(x, y) == null && zm.TerrainAt(x, y) == "WorldGrassland"
                    && zm.Lairs.At(x, y) == null && zm.Ruins.At(x, y) == null
                    select (x, y)).First();
        var found = false;
        for (var seed = 0; seed < 30 && !found; seed++)
        {
            var zone = ZoneBuilder.Surface(zm, spot.x, spot.y, new Random(seed));
            found = zone.Creatures.Any(o => o.GetPart<BeastLife>() is { Young: true });
        }
        Assert.True(found);
    }

    // R25：雞與馬切肉得一份雞肉、馬肉，價錢與飽食照生肉
    [Fact]
    public void 雞與馬切肉得一份雞肉馬肉_價錢飽食照生肉()
    {
        var raw = GameObjectFactory.Create("RawMeat");
        foreach (var (who, meat, name) in new[] { ("Chicken", "ChickenMeat", "雞肉"), ("Horse", "HorseMeat", "馬肉") })
        {
            Assert.Equal(meat, GameObjectFactory.Create(who).GetPart<Corpse>()!.Meat);
            var m = GameObjectFactory.Create(meat);
            Assert.Equal(name, m.BaseName);
            Assert.Equal(raw.GetPart<Food>()!.Satiation, m.GetPart<Food>()!.Satiation);
            Assert.Equal(raw.GetPart<Commerce>()!.Value, m.GetPart<Commerce>()!.Value);
            Assert.NotNull(m.GetPart<Food>()!.Roasted);
            var cooked = GameObjectFactory.Create(m.GetPart<Food>()!.Roasted);
            Assert.Equal("烤" + name, cooked.BaseName);
        }
    }
}
