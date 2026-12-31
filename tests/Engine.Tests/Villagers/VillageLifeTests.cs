using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村民沒事時做的事（GameState.VillageLife）：睡床、坐椅子、去店裡買東西
public class VillageLifeTests
{
    public VillageLifeTests() => TestData.Load();

    private const string Home = "Village:1.1";

    // 空地上一個自己村子的人，離冒險者 dx 格；night 是把時間推到晚上
    private static (GameState g, GameObject o, Brain brain) One(string blueprint, int dx = 10, bool night = false)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        if (night) g.Actions.PassAlone(g.Player, 700, ActionManager.ActionCost);
        Assert.Equal(!night, g.Now.IsDay);
        var o = ConditionTests.Put(g, blueprint, dx, 0, hostile: false);
        var brain = o.GetPart<Brain>()!;
        brain.Faction = Home;
        return (g, o, brain);
    }

    private static GameObject Thing(GameState g, string blueprint, int dx, int dy, string owner = Home)
    {
        var o = GameObjectFactory.Create(blueprint);
        o.GetPart<Physics>()!.Owner = owner;
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return o;
    }

    // 開店的人，貨補滿（Put 會清掉身上的東西）
    private static GameObject Shop(GameState g, string blueprint, int dx)
    {
        var o = ConditionTests.Put(g, blueprint, dx, 0, hostile: false);
        o.GetPart<Restocker>()!.Stock(new Random(1), 1);
        return o;
    }

    private static bool Until(GameState g, int turns, Func<bool> done)
    {
        for (var i = 0; i < turns; i++)
        {
            if (done()) return true;
            g.Wait();
        }
        return done();
    }

    [Theory]
    [InlineData("Villager", true)]
    [InlineData("VillageElder", true)]
    [InlineData("Merchant", true)]
    [InlineData("Blacksmith", false)]
    [InlineData("Apothecary", false)]
    public void 晚上走去床上睡_鐵匠與藥師不睡(string blueprint, bool sleeps)
    {
        var (g, o, _) = One(blueprint, night: true);
        var bed = Thing(g, "Bed", 14, 3);
        Assert.Equal(sleeps, Until(g, 150, () => o.HasEffect<AsleepEffect>()));
        if (!sleeps) return;
        Assert.Equal((bed.X, bed.Y), (o.X, o.Y));
        var sleep = o.GetEffect<AsleepEffect>()!;
        Assert.True(sleep is { Voluntary: true, OnBed: true });
        Assert.Contains(sleep.Duration, Bed.Lengths);
        Assert.False(g.CanTalk(o, out _));
    }

    [Theory]
    [InlineData("白天")]
    [InlineData("別人的床")]
    [InlineData("壞的床")]
    [InlineData("剛有人用過")]
    [InlineData("冒險者放的床")]
    public void 不睡的情形(string why)
    {
        var (g, o, _) = One("Villager", night: why != "白天");
        var bed = Thing(g, "Bed", 12, 0, why == "別人的床" ? "Village:9.9" : Home);
        if (why == "壞的床") bed.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite });
        if (why == "剛有人用過") bed.GetPart<Bed>()!.LastIdleUsed = (int)g.Actions.Turns;
        if (why == "冒險者放的床") bed.Tags["DroppedByPlayer"] = "1";
        Assert.False(Until(g, 45, () => o.HasEffect<AsleepEffect>()));
    }

    [Fact]
    public void 兩個人一張床_只有一個睡得到()
    {
        var (g, a, _) = One("Villager", night: true);
        var b = ConditionTests.Put(g, "Villager", 11, 2, hostile: false);
        b.GetPart<Brain>()!.Faction = Home;
        Thing(g, "Bed", 12, 0);
        Assert.True(Until(g, 150, () => a.HasEffect<AsleepEffect>() || b.HasEffect<AsleepEffect>()));
        for (var i = 0; i < 100; i++) g.Wait();
        Assert.False(a.HasEffect<AsleepEffect>() && b.HasEffect<AsleepEffect>());
    }

    [Fact]
    public void 會開門走去睡()
    {
        var (g, o, _) = One("Villager", night: true);
        for (var y = 0; y < Zone.Height; y++) g.Zone.Add(GameObjectFactory.Create(y == 12 ? "Door" : "Rock"), g.Player.X + 13, y);
        Thing(g, "Bed", 16, 0);
        Assert.True(Until(g, 150, () => o.HasEffect<AsleepEffect>()));
    }

    [Fact]
    public void 坐椅子_再站起來()
    {
        var (g, o, _) = One("VillageElder");
        var chair = Thing(g, "Chair", 11, 0);
        // 坐下之後不要因為離開原位就走回去
        (o.GetPart<Brain>()!.HomeX, o.GetPart<Brain>()!.HomeY) = (chair.X, chair.Y);
        Assert.True(Until(g, 6000, () => o.HasEffect<SittingEffect>()));
        Assert.Equal((chair.X, chair.Y), (o.X, o.Y));
        Assert.Same(chair, o.GetEffect<SittingEffect>()!.Seat);
        Assert.True(Until(g, 6000, () => !o.HasEffect<SittingEffect>()));
    }

    [Fact]
    public void 村民去逛店_村長與商人不逛()
    {
        foreach (var (blueprint, shops) in new[] { ("Villager", true), ("VillageElder", false), ("Merchant", false) })
        {
            var (g, o, _) = One(blueprint);
            var smith = Shop(g, "Blacksmith", 25);
            Assert.Equal(shops, Until(g, 200, () => Math.Max(Math.Abs(o.X - smith.X), Math.Abs(o.Y - smith.Y)) == 1));
        }
    }

    [Fact]
    public void 村民到店裡買一份_付錢_一天一次()
    {
        var (g, o, brain) = One("Villager");
        var shop = Shop(g, "Butcher", 20);
        int Meat() => shop.GetPart<Inventory>()!.Objects.Where(i => i.HasTag(Restocker.StockTag) && i.HasPart<Food>()).Sum(i => i.Count);
        GameObject? Bought() => o.GetPart<Inventory>()!.Objects.SingleOrDefault(i => i.HasTag("Bought"));
        var (meat, coins) = (Meat(), GameState.CoinsOf(shop));
        Assert.True(Until(g, 300, () => Bought() != null));
        Assert.Equal(meat - 1, Meat());
        Assert.True(GameState.CoinsOf(shop) > coins);
        Assert.Equal(1, Bought()!.Count);
        Assert.Contains(g.Log, l => l.Contains("買了"));
        // 同一天不再去，隔天再買一份，前一天的用掉了
        var day = brain.ShopDay;
        while (g.Now.Ticks / Calendar.TurnsPerDay == day)
        {
            Assert.Equal(meat - 1, Meat());
            g.Wait();
        }
        Assert.True(Until(g, 600, () => Meat() == meat - 2));
        Assert.Equal(1, Bought()!.Count);
    }

    [Fact]
    public void 店裡每樣留一份_沒得買就不去()
    {
        var (g, o, _) = One("Villager");
        var shop = Shop(g, "Butcher", 20);
        foreach (var item in shop.GetPart<Inventory>()!.Objects.Where(i => i.HasPart<Stacker>())) item.GetPart<Stacker>()!.Count = 1;
        Assert.False(Until(g, 300, () => o.GetPart<Inventory>()!.Objects.Any(i => i.HasTag("Bought"))));
    }

    [Fact]
    public void 哥布林與山羊不做閒事()
    {
        foreach (var blueprint in new[] { "Goblin", "Goat" })
        {
            var (g, o, _) = One(blueprint, 30, night: true);
            Thing(g, "Bed", 31, 0);
            Assert.False(Until(g, 100, () => o.HasEffect<AsleepEffect>()));
        }
    }

    [Fact]
    public void 走到一半存檔接得回來()
    {
        var (g, o, brain) = One("Villager", night: true);
        var bed = Thing(g, "Bed", 25, 5);
        Assert.True(Until(g, 150, () => brain.Errand == "Bed"));
        var back = ConditionTests.Reload(g);
        var again = back.Zone.AllObjects().Single(x => x.Blueprint == "Villager");
        Assert.Equal(("Bed", bed.X, bed.Y), (again.GetPart<Brain>()!.Errand, again.GetPart<Brain>()!.ErrandX, again.GetPart<Brain>()!.ErrandY));
        Assert.True(back.Zone.AllObjects().Single(x => x.HasPart<Bed>()).GetPart<Bed>()!.LastIdleUsed > 0);
        Assert.True(Until(back, 60, () => again.HasEffect<AsleepEffect>()));
    }
}
