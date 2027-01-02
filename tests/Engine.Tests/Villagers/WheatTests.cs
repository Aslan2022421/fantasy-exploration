using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 麥子整條：麥田、穀倉、磨坊、釀酒工坊、店家（WheatStore、GameState.Processing、WorkHouses）
public class WheatTests : IClassFixture<WheatTests.Shared>
{
    private const string Folk = "Village:1.1";

    private readonly Shared shared;

    public WheatTests(Shared shared) => this.shared = shared;

    // 幾座靠種麥維生的聚落，只生成中心一次，只讀不改
    public sealed class Shared
    {
        public List<(ZoneManager World, Settlement Town, Zone Zone, VillagePlan Plan)> Towns { get; }

        public Shared()
        {
            TestData.Load();
            Towns = (from seed in Enumerable.Range(1, 12) let zm = new ZoneManager(seed)
                from v in zm.Villages.Where(v => VillageTrades.LivelihoodOf(zm, v.x, v.y) == "種麥").Take(1)
                select (zm, zm.SettlementAt(v.x, v.y)!, zm.GetZone(v.x, v.y, Zone.SurfaceZ), VillagePlan.Of(zm, v.x, v.y))).Take(5).ToList();
        }
    }

    private static int Has(GameObject o, string blueprint) => o.GetPart<Inventory>()!.Objects.Where(i => i.Blueprint == blueprint).Sum(i => i.Count);

    [Fact]
    public void 種麥的村子有磨坊_釀酒工坊_穀倉有麥子_有人賣麵粉()
    {
        Assert.NotEmpty(shared.Towns);
        var (crates, mills) = (0, 0);
        foreach (var (zm, town, zone, plan) in shared.Towns)
        {
            var uses = WorkHouses.For(zm, zone.WX, zone.WY);
            Assert.Equal(new[] { "Mill", "Granary", "Brewery" }, uses.Take(3));
            if (plan.HouseOf("Mill") is { } mill)
            {
                mills++;
                var quern = mill.Cells.SelectMany(p => zone.ObjectsAt(p.x, p.y)).First(o => o.Blueprint == "Quern").GetPart<Workplace>()!;
                Assert.Equal(("Wheat", 1, "Flour", 1), (quern.Uses, quern.Needs, quern.Makes, quern.Yield));
                Assert.Equal("磨坊", Signboards.TextOf(zone, mill));
            }
            if (plan.HouseOf("Brewery") is { } brewery)
            {
                var things = brewery.Cells.SelectMany(p => zone.ObjectsAt(p.x, p.y)).ToList();
                Assert.Contains(things, o => o.Blueprint == "Still" && o.GetPart<Workplace>() is { Uses: "Wheat", Needs: 1, Yield: 5 });
                Assert.Contains(things, o => o.Blueprint == WorkHouses.Barrel);
                Assert.Equal("釀酒工坊", Signboards.TextOf(zone, brewery));
            }
            foreach (var crate in zone.AllObjects().Where(o => o.Blueprint == "GrainCrate"))
            {
                crates++;
                Assert.Equal(GameState.MostCarried, Has(crate, "Wheat"));
            }
            if (town.Size != SettlementSize.Small) continue;
            var miller = Assert.Single(zone.Creatures, o => o.Blueprint == "Miller");
            Assert.Equal("麵粉、餅乾", ShopKind.Of(miller).Sells);
            Assert.Equal(GameState.MostCarried, Has(miller, "Flour"));
        }
        Assert.True(crates > 0 && mills > 0);
    }

    [Fact]
    public void 郊外種的是麥子_由農夫收_別的聚落照舊種地形的作物()
    {
        var fields = 0;
        foreach (var (zm, town, _, _) in shared.Towns.Take(2))
            foreach (var (x, y) in from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3) select (x: town.Home.x + dx, y: town.Home.y + dy))
            {
                if (zm.HomeOf(x, y) != null) continue;
                var zone = zm.GetZone(x, y, Zone.SurfaceZ);
                var plants = zone.AllObjects().Where(o => o.Tags.ContainsKey("Field")).ToList();
                if (plants.Count == 0) continue;
                fields++;
                Assert.All(plants, o => Assert.Equal(("WheatPlant", VillageOutskirts.FieldRegrowDays), (o.Blueprint, o.GetPart<Harvestable>()!.RegrowDays)));
                Assert.Contains(zone.Creatures, o => o.Blueprint == "Farmer" && Has(o, "Wheat") > 0);
            }
        Assert.True(fields > 0);
        var world = shared.Towns[0].World;
        foreach (var v in world.Villages.Where(v => VillageTrades.LivelihoodOf(world, v.x, v.y) != "種麥"))
            Assert.DoesNotContain("WheatPlant", VillageOutskirts.CropsOf(world, v, world.TerrainAt(v.x, v.y)));
    }

    // 空地上一個村民、一個糧箱、一個工作的地方、一個店家
    private static (GameState g, GameObject who, GameObject crate, GameObject place, GameObject shop) Yard(string thing, string makes, int wheat, string keeper)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var who = ConditionTests.Put(g, "Villager", 8, 0, hostile: false);
        who.GetPart<Brain>()!.Faction = Folk;
        who.GetPart<Brain>()!.Wanders = true;
        var crate = Thing(g, "Basket", 10, 3);
        if (wheat > 0)
        {
            var pile = GameObjectFactory.Create("Wheat");
            pile.GetPart<Stacker>()!.Count = wheat;
            crate.GetPart<Inventory>()!.Add(pile);
        }
        var place = Thing(g, thing, 14, 0);
        place.GetPart<Workplace>()!.Makes = makes;
        return (g, who, crate, place, ConditionTests.Put(g, keeper, 12, -3, hostile: false));
    }

    private static GameObject Thing(GameState g, string blueprint, int dx, int dy)
    {
        var o = GameObjectFactory.Create(blueprint);
        o.GetPart<Physics>()!.Owner = Folk;
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return o;
    }

    private static int Total(GameState g, string blueprint) => g.Zone.AllObjects().Where(o => o.HasPart<Inventory>()).Sum(o => Has(o, blueprint));

    private static bool Until(GameState g, int turns, Func<bool> done)
    {
        for (var i = 0; i < turns && !done(); i++) Step(g);
        return done();
    }

    // 過一回合；天黑就跳到天亮，晚上沒有人工作
    private static void Step(GameState g)
    {
        while (!g.Now.IsDay) g.Actions.Segments += (long)Calendar.TurnsPerHour * ActionManager.SegmentsPerTurn;
        g.Wait();
    }

    [Fact]
    public void 磨坊_麥子少一份_麵粉多一份_送到店裡()
    {
        var (g, _, crate, _, miller) = Yard("Quern", "Flour", 2, "Miller");
        Assert.True(Until(g, 600, () =>
        {
            Assert.Equal(2, Total(g, "Wheat") + Total(g, "Flour"));
            return Has(miller, "Flour") > 0;
        }));
        Assert.True(Has(crate, "Wheat") < 2);
        Assert.All(miller.GetPart<Inventory>()!.Objects.Where(o => o.Blueprint == "Flour"), o => Assert.True(o.HasTag(Restocker.StockTag)));
    }

    [Fact]
    public void 沒有麥子就不磨()
    {
        var (g, who, _, _, _) = Yard("Quern", "Flour", 0, "Miller");
        for (var i = 0; i < 300; i++)
        {
            g.Wait();
            Assert.False(who.HasEffect<WorkingEffect>());
        }
        Assert.Equal(0, Total(g, "Flour"));
    }

    // 1 份作物 5 份酒，一批佔一個空桶，喝完桶才空出來
    [Fact]
    public void 釀酒_一份作物五杯_要空桶_喝完才有桶再釀()
    {
        var (g, _, _, _, keeper) = Yard("Still", "BeerMug", 3, "Innkeeper");
        for (var i = 0; i < 200; i++) Step(g);
        Assert.Equal((3, 0), (Total(g, "Wheat"), Total(g, "BeerMug")));
        Thing(g, WorkHouses.Barrel, 16, 3);
        Assert.True(Until(g, 600, () => Has(keeper, "BeerMug") == 5));
        for (var i = 0; i < 100; i++) Step(g);
        Assert.Equal((2, 5), (Total(g, "Wheat"), Total(g, "BeerMug")));
        keeper.GetPart<Inventory>()!.Objects.RemoveAll(o => o.Blueprint == "BeerMug");
        Assert.True(Until(g, 600, () => Has(keeper, "BeerMug") == 5));
        Assert.Equal(1, Total(g, "Wheat"));
    }

    [Fact]
    public void 材料要兩份的_一次拿兩份()
    {
        var (g, _, _, place, miller) = Yard("Quern", "Flour", 2, "Miller");
        var work = place.GetPart<Workplace>()!;
        (work.Needs, work.Yield) = (2, 2);
        Assert.True(Until(g, 600, () => Has(miller, "Flour") == 2));
        Assert.Equal(0, Total(g, "Wheat"));
    }

    [Fact]
    public void 做到一半存檔_材料與成品都還在()
    {
        var (g, who, _, _, _) = Yard("Quern", "Flour", 1, "Miller");
        Assert.True(Until(g, 600, () => Has(who, "Flour") > 0));
        var again = ConditionTests.Reload(g);
        Assert.Equal((0, 1), (Total(again, "Wheat"), Total(again, "Flour")));
        var miller = again.Zone.Creatures.Single(o => o.Blueprint == "Miller");
        Assert.True(Until(again, 600, () => Has(miller, "Flour") == 1));
    }

    [Fact]
    public void 補貨不清掉村裡自己做的()
    {
        var (_, _, _, _, keeper) = Yard("Still", "", 0, "Innkeeper");
        var mugs = GameObjectFactory.Create("WineMug");
        mugs.GetPart<Stacker>()!.Count = 5;
        Restocker.TakeLocal(keeper, mugs);
        keeper.GetPart<Restocker>()!.Stock(new Random(1), 1);
        Assert.Equal(5, keeper.GetPart<Inventory>()!.Objects.Where(o => o.HasTag(Restocker.LocalTag)).Sum(o => o.Count));
        Assert.True(Has(keeper, "WineMug") > 5);
    }

    [Fact]
    public void 郊外的麥子每天送進糧箱_放滿就不再放()
    {
        var g = new GameState(1);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        Assert.True(WheatStore.PerDay(g.World, (g.Zone.WX, g.Zone.WY)) > 0);
        var crate = g.Zone.AllObjects().First(o => o.HasPart<Container>() && o.Owner.Length > 0);
        crate.GetPart<Inventory>()!.Objects.Clear();
        crate.AddPart(new WheatStore());
        g.Wait();
        g.Wait();
        Assert.Equal(0, Has(crate, "Wheat"));
        g.Actions.Segments += 3L * Calendar.TurnsPerDay * ActionManager.SegmentsPerTurn;
        g.Wait();
        g.Wait();
        Assert.Equal(GameState.MostCarried, Has(crate, "Wheat"));
    }

    [Fact]
    public void 沒有空桶就不站著釀()
    {
        var (g, who, _, _, _) = Yard("Still", "BeerMug", 3, "Innkeeper");
        for (var i = 0; i < 300; i++)
        {
            g.Wait();
            Assert.False(who.HasEffect<WorkingEffect>());
        }
    }

    [Fact]
    public void 麵粉先留一批給廚房_兩份做兩份餅乾_送給磨坊主人()
    {
        var (g, _, crate, _, miller) = Yard("Quern", "Flour", 2, "Miller");
        // 店裡已經滿了，廚房要的照樣磨
        var full = GameObjectFactory.Create("Flour");
        full.GetPart<Stacker>()!.Count = GameState.MostCarried;
        Restocker.TakeLocal(miller, full);
        var oven = GameObjectFactory.Create("Oven");
        oven.AddPart(new Workplace { Does = "烤餅乾", Uses = "Flour", Needs = 2, Yield = 2, Makes = WorkHouses.Biscuit, SellsTo = "Miller" });
        g.Zone.Add(oven, g.Player.X + 14, g.Player.Y + 5);
        Assert.True(Until(g, 2000, () => Has(miller, "Biscuit") > 0));
        Assert.Equal((0, 2), (Total(g, "Wheat"), Total(g, "Biscuit")));
        Assert.Equal(0, Has(crate, "Flour"));
        Assert.InRange(Has(miller, "Flour"), 1, GameState.MostCarried);
    }

    [Fact]
    public void 餅乾五枚_恢復一千_小麥啤酒跟別的酒一樣_會醉()
    {
        Assert.Equal(5, GameObjectFactory.Create("Biscuit").ValueEach);
        Assert.Equal(GameObjectFactory.Create("CiderMug").ValueEach, GameObjectFactory.Create("BeerMug").ValueEach);
        var g = ConditionTests.Field();
        var fatigue = g.Player.GetPart<Fatigue>() ?? g.Player.AddPart(new Fatigue());
        fatigue.Value = 5000;
        g.Perform(g.Bag.Add(GameObjectFactory.Create("BeerMug")), Mug.DrinkIt);
        Assert.InRange(fatigue.Value, 3900, 4100);
        Assert.Contains("你喝了一杯小麥啤酒。", g.Log);
        Assert.Equal(1, g.Player.GetPart<Alcohol>()!.Servings);
    }

    // 郊外只剩十株麥子：一天不到半份，攢到第三天有一份
    [Fact]
    public void 一天不到一份的零頭留到下一天_存讀檔還在()
    {
        var g = new GameState(1);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var home = (x: g.Zone.WX, y: g.Zone.WY);
        var plants = ZoneManager.OutskirtsOf(g.World.SettlementAt(home.x, home.y)!).Select(p => g.World.GetZone(p.x, p.y, Zone.SurfaceZ))
            .SelectMany(z => z.AllObjects().Where(o => o.Blueprint == WheatStore.Plant).ToList()).ToList();
        foreach (var o in plants.Skip(10)) o.Zone!.Remove(o);
        var perDay = WheatStore.PerDay(g.World, home);
        Assert.InRange(perDay, 0.34, 0.99);
        List<GameObject> Crates() => g.Zone.AllObjects().Where(o => o.HasPart<WheatStore>()).ToList();
        foreach (var o in Crates()) o.GetPart<Inventory>()!.Objects.Clear();
        g.Wait();
        for (var day = 1; day <= 3; day++)
        {
            foreach (var o in Crates()) o.GetPart<WheatStore>()!.LastDay--;
            g.Wait();
            Assert.Equal((int)(day * perDay), Crates().Sum(o => Has(o, "Wheat")));
            g = ConditionTests.Reload(g);
            Assert.All(Crates(), o => Assert.Equal(day * perDay % 1, o.GetPart<WheatStore>()!.Leftover, 6));
        }
        Assert.True(Crates().Sum(o => Has(o, "Wheat")) > 0);
    }

    [Fact]
    public void 沒蓋成穀倉的_麥子放在磨坊的藤籃()
    {
        var zm = Enumerable.Range(1, 30).Select(seed => new ZoneManager(seed)).First(zm => VillageTrades.LivelihoodOf(zm, zm.Villages[0].x, zm.Villages[0].y) == "種麥"
            && VillagePlan.Of(zm, zm.Villages[0].x, zm.Villages[0].y).HouseOf("Granary") == null);
        var (x, y) = zm.Villages[0];
        var (zone, mill) = (zm.GetZone(x, y, Zone.SurfaceZ), VillagePlan.Of(zm, x, y).HouseOf("Mill")!);
        var stores = zone.AllObjects().Where(o => o.HasPart<WheatStore>()).ToList();
        Assert.NotEmpty(stores);
        Assert.All(stores, o => Assert.True(mill.Covers(o.X, o.Y) && Has(o, "Wheat") == GameState.MostCarried));
    }

    // 真的村子過三天：麥子變成麵粉、餅乾、小麥啤酒，都送到店裡；老闆一直有酒賣
    [Fact]
    [Trait("Speed", "Slow")]
    public void 種麥的村子過三天_磨麵粉_烤餅乾_釀小麥啤酒_都送到店裡()
    {
        // 第一個蓋了釀酒工坊的開局村
        var g = new GameState(Enumerable.Range(1, 30).First(seed => new ZoneManager(seed) is var zm && VillagePlan.Of(zm, zm.Villages[0].x, zm.Villages[0].y).HouseOf("Brewery") != null));
        TestData.NeverTired(g);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        Assert.Equal("種麥", VillageTrades.LivelihoodOf(g.World, g.Zone.WX, g.Zone.WY));
        var miller = g.Zone.Creatures.Single(o => o.Blueprint == "Miller");
        var seen = new Dictionary<string, int>();
        var (flour, delivered) = (Has(miller, "Flour"), 0);
        int Mugs(string blueprint) => g.World.Zones.Values.Where(z => (z.WX, z.WY) == (g.Zone.WX, g.Zone.WY)).SelectMany(z => z.Creatures).Where(VillageBuilder.IsInnStaff).Sum(o => Has(o, blueprint));
        for (var i = 0; i < 3 * Calendar.TurnsPerDay; i++)
        {
            g.Wait();
            delivered += Math.Max(0, Has(miller, "Flour") - flour);
            flour = Has(miller, "Flour");
            seen["Biscuit"] = Math.Max(seen.GetValueOrDefault("Biscuit"), Has(miller, "Biscuit"));
            seen["BeerMug"] = Math.Max(seen.GetValueOrDefault("BeerMug"), Mugs("BeerMug"));
            Assert.True(Mugs("WineMug") > 0 && Mugs("CiderMug") == 0);
        }
        Assert.True(delivered > 0 && seen["Biscuit"] > 0 && seen["BeerMug"] > 0, $"麵粉 {delivered}、餅乾 {seen["Biscuit"]}、小麥啤酒 {seen["BeerMug"]}");
        Assert.True(Mugs("BeerMug") > 0);
    }
}
