using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// U9 生物投擲：背包裡有投擲武器的會丟
public class EnemyThrowTests
{
    public EnemyThrowTests() => TestData.Load();

    private static (GameState g, GameObject goblin) Fight(int dx, int daggers = 1)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var goblin = ConditionTests.Put(g, "Goblin", dx, 0);
        goblin.GetPart<Brain>()!.Locked = true;
        var bag = goblin.GetPart<Inventory>()!;
        bag.Objects.Clear();
        if (daggers == 0) return (g, goblin);
        var dagger = GameObjectFactory.Create("BronzeDagger");
        dagger.GetPart<Stacker>()!.Count = daggers;
        bag.Add(dagger);
        return (g, goblin);
    }

    private static int OnGround(GameState g) => g.Zone.AllObjects().Where(o => o.Blueprint == "BronzeDagger").Sum(o => o.Count);
    private static int InBag(GameObject o) => o.GetPart<Inventory>()!.Objects.Where(i => i.Blueprint == "BronzeDagger").Sum(i => i.Count);

    [Fact]
    public void 射程內路線沒擋住就丟_一次丟一個_掉在地上()
    {
        var (g, goblin) = Fight(4, daggers: 3);
        g.Wait();
        Assert.Contains(g.Log, l => l.StartsWith("哥布林") && l.Contains("丟") && l.Contains("青銅匕首"));
        Assert.Equal((2, 1), (InBag(goblin), OnGround(g)));
        Assert.Equal(g.Player.X + 4, goblin.X);
    }

    [Fact]
    public void 丟中會受傷_標記是投擲_死因記得是誰()
    {
        var (g, goblin) = Fight(4, daggers: 400);
        g.Player.GetStat(Stats.AV)!.BaseValue = -10;
        for (var i = 0; i < 60; i++)
        {
            g.Zone.TryMove(goblin, g.Player.X + 4, 12);
            g.Wait();
        }
        Assert.Contains(g.Log, l => l.Contains("哥布林用青銅匕首丟中你") && l.Contains("點傷害"));
        Assert.True(g.Player.GetStat(Stats.Hitpoints)!.Penalty > 0);
        Assert.Same(goblin, g.Player.LastDamageAttacker);
        Assert.Equal(400, InBag(goblin) + OnGround(g));
        Assert.DoesNotContain(g.Log, l => l.Contains("你丟出") || l.Contains("你用青銅匕首"));
    }

    [Theory]
    [InlineData("太遠")]
    [InlineData("有牆")]
    [InlineData("有人")]
    [InlineData("相鄰")]
    [InlineData("沒東西")]
    public void 不能丟的時候照舊走近或近戰(string why)
    {
        // 射程最多 4＋力量修正 0＋6＝10
        var (g, goblin) = Fight(why switch { "太遠" => 11, "相鄰" => 1, _ => 4 }, why == "沒東西" ? 0 : 1);
        if (why == "有牆") g.Zone.Add(GameObjectFactory.Create("Rock"), g.Player.X + 2, 12);
        if (why == "有人") ConditionTests.Put(g, "Goat", 2, 0, hostile: false);
        g.Wait();
        Assert.Equal(why == "沒東西" ? 0 : 1, InBag(goblin));
        Assert.DoesNotContain(g.Log, l => l.Contains("丟"));
        if (why != "相鄰") Assert.True(goblin.X < g.Player.X + (why == "太遠" ? 11 : 4));
    }

    [Fact]
    public void 冒險者的投擲不受影響()
    {
        var (g, goblin) = Fight(3, daggers: 0);
        goblin.ApplyEffect(new ParalyzedEffect { Duration = 9000 });
        var dagger = GameObjectFactory.Create("BronzeDagger");
        dagger.GetPart<Stacker>()!.Count = 60;
        g.Bag.Add(dagger);
        g.Equip(dagger, Body.Slots.Single(s => s.Id == Body.ThrownSlot));
        for (var i = 0; i < 40; i++) g.Throw(goblin.X, goblin.Y);
        Assert.Contains(g.Log, l => l.StartsWith("你用青銅匕首丟中哥布林"));
        Assert.Same(goblin, g.Target);
    }
}
