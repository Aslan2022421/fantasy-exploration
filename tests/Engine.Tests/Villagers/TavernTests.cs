using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 酒館：每個聚落一間、老闆與椅子在同一間屋裡、村民來坐下點酒、冒險者買一杯喝
public class TavernTests
{
    public TavernTests() => TestData.Load();

    [Fact]
    public void 每個聚落的中心都有一間()
    {
        var zm = new ZoneManager(3);
        foreach (var (x, y) in zm.Villages.Take(6))
        {
            var zone = zm.GetZone(x, y, Zone.SurfaceZ);
            var keeper = Assert.Single(zone.Creatures, o => o.Blueprint == "Innkeeper");
            var chairs = zone.AllObjects().Where(o => o.Blueprint == "TavernChair").ToList();
            Assert.InRange(chairs.Count, 6, 8);
            // 客房在二樓
            Assert.DoesNotContain(zone.AllObjects(), o => o.Blueprint == "InnBed");
            var room = VillageBuilder.Rooms(zone, elders: true).Single(r => r.Contains((keeper.X, keeper.Y)));
            Assert.All(chairs, c => Assert.Contains((c.X, c.Y), room));
            // 老闆有種族與名字，跟其他村民一樣
            Assert.NotEqual("", Person.Of(keeper).Name);
            Assert.Contains(keeper.GetPart<Inventory>()!.Objects, o => o.HasPart<Mug>());
        }
    }

    // 空地上一個老闆、一張酒館椅子、一個會閒晃的村民
    private static (GameState g, GameObject keeper, GameObject chair, GameObject who) Bar(bool brewery = false)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var keeper = ConditionTests.Put(g, "Innkeeper", 12, 0, hostile: false);
        keeper.GetPart<Restocker>()!.Stock(new Random(1), 1);
        var chair = GameObjectFactory.Create("TavernChair");
        g.Zone.Add(chair, g.Player.X + 14, g.Player.Y);
        var who = ConditionTests.Put(g, "Villager", 6, 0, hostile: false);
        who.GetPart<Brain>()!.Wanders = true;
        // 有蒸餾器就是自己釀酒的村子
        if (brewery) g.Zone.Add(GameObjectFactory.Create("Still"), g.Player.X + 18, g.Player.Y);
        return (g, keeper, chair, who);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 村民來坐下點酒_錢給老闆_自己釀酒的村子才少一杯(bool brewery)
    {
        var (g, keeper, chair, who) = Bar(brewery);
        var coins = GameState.CoinsOf(keeper);
        int Mugs() => keeper.GetPart<Inventory>()!.Objects.Where(o => o.HasPart<Mug>()).Sum(o => o.Count);
        var mugs = Mugs();
        for (var i = 0; i < 3000 && !g.Log.Any(l => l.Contains("點了")); i++) g.Wait();
        Assert.Contains(g.Log, l => l.Contains("點了一杯"));
        Assert.Equal((chair.X, chair.Y), (who.X, who.Y));
        Assert.True(who.HasEffect<SittingEffect>());
        Assert.Equal(coins + 1, GameState.CoinsOf(keeper));
        Assert.Equal(brewery ? mugs - 1 : mugs, Mugs());
        // 坐著的時候人不動
        for (var i = 0; i < 5000 && who.HasEffect<SittingEffect>(); i++)
        {
            Assert.Equal((chair.X, chair.Y), (who.X, who.Y));
            g.Wait();
        }
        Assert.False(who.HasEffect<SittingEffect>());
    }

    [Fact]
    public void 每種酒留一杯給冒險者_只剩一杯就坐著不點()
    {
        var (g, keeper, _, who) = Bar(brewery: true);
        keeper.GetPart<Inventory>()!.Add(GameObjectFactory.Create("BeerMug"));
        foreach (var o in keeper.GetPart<Inventory>()!.Objects.Where(o => o.HasPart<Mug>())) o.GetPart<Stacker>()!.Count = 1;
        for (var i = 0; i < 3000 && !who.HasEffect<SittingEffect>(); i++) g.Wait();
        Assert.True(who.HasEffect<SittingEffect>());
        Assert.DoesNotContain(g.Log, l => l.Contains("點了"));
        Assert.Equal(2, keeper.GetPart<Inventory>()!.Objects.Count(o => o.HasPart<Mug>()));
    }

    [Fact]
    public void 老闆睡著就不開()
    {
        var (g, keeper, _, _) = Bar();
        keeper.ApplyEffect(new AsleepEffect { Duration = Effect.Indefinite });
        for (var i = 0; i < 1500; i++) g.Wait();
        Assert.DoesNotContain(g.Log, l => l.Contains("點了"));
    }

    [Fact]
    public void 冒險者買一杯喝掉()
    {
        var g = ConditionTests.Field();
        var fatigue = g.Player.GetPart<Fatigue>() ?? g.Player.AddPart(new Fatigue());
        fatigue.Value = 5000;
        var mug = g.Bag.Add(GameObjectFactory.Create("WineMug"));
        g.Perform(mug, Mug.DrinkIt);
        Assert.DoesNotContain(g.Bag.Objects, o => o.HasPart<Mug>());
        Assert.Contains("你喝了一杯葡萄酒。", g.Log);
        Assert.InRange(fatigue.Value, 3900, 4100);
        Assert.Equal(1, g.Player.GetPart<Alcohol>()!.Servings);
    }
}
