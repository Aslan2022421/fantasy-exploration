using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// U6 逃跑、低血量撤退、保持距離
public class RetreatTests
{
    public RetreatTests() => TestData.Load();

    private static int Far(GameState g, GameObject o) => Math.Max(Math.Abs(o.X - g.Player.X), Math.Abs(o.Y - g.Player.Y));

    private static (GameState g, GameObject goblin) Fight(int dx = 1)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var goblin = ConditionTests.Put(g, "Goblin", dx, 0);
        goblin.GetPart<Brain>()!.Locked = true;
        var hp = goblin.GetStat(Stats.Hitpoints)!;
        (hp.BaseValue, hp.Penalty) = (100, 0);
        return (g, goblin);
    }

    [Fact]
    public void 逃跑每步離得更遠_時間到就停_逃的時候不打人()
    {
        var (g, goblin) = Fight();
        goblin.ApplyEffect(new FleeingEffect { Duration = 5, Source = g.Player });
        for (var i = 1; i <= 5; i++)
        {
            g.Wait();
            Assert.Equal(1 + i, Far(g, goblin));
        }
        Assert.DoesNotContain(g.Log, l => l.StartsWith("哥布林"));
        g.Wait();
        g.Wait();
        Assert.Equal(4, Far(g, goblin));
    }

    [Fact]
    public void 沒有路可以逃就縮在原地_不會往對方走()
    {
        var (g, goblin) = Fight();
        g.Zone.TryMove(g.Player, 1, 1);
        g.Zone.TryMove(goblin, 0, 0);
        goblin.ApplyEffect(new FleeingEffect { Duration = 5, Source = g.Player });
        for (var i = 0; i < 4; i++) g.Wait();
        Assert.Equal((0, 0), (goblin.X, goblin.Y));
        Assert.DoesNotContain(g.Log, l => l.StartsWith("哥布林"));
    }

    [Fact]
    public void 對方到別區_逃跑就停()
    {
        var (g, goblin) = Fight(5);
        goblin.ApplyEffect(new FleeingEffect { Duration = 50, Source = g.Player });
        g.GoTo(g.Zone.WX + 1, g.Zone.WY);
        g.Wait();
        g.Wait();
        Assert.False(goblin.HasEffect<FleeingEffect>());
    }

    [Fact]
    public void 生命低於門檻就放下目標撤退_到了休息_敵人靠近再換地方()
    {
        var (g, goblin) = Fight();
        goblin.RemovePart(goblin.GetPart<NaturalHealing>()!);
        var self = goblin.AddPart(new SelfPreservation());
        goblin.GetStat(Stats.Hitpoints)!.Penalty = 64;
        g.Wait();
        Assert.Equal(0, self.RetreatTurns);
        g.Log.Clear();
        goblin.GetStat(Stats.Hitpoints)!.Penalty = 65;
        g.Wait();
        Assert.InRange(self.RetreatTurns, 29, 49);
        Assert.False(goblin.GetPart<Brain>()!.Locked);
        for (var i = 0; i < 25; i++) g.Wait();
        Assert.True(Far(g, goblin) >= 8, $"只離 {Far(g, goblin)} 格");
        Assert.DoesNotContain(g.Log, l => l.StartsWith("哥布林"));
        // 追到旁邊，牠再換地方（牠在角落，要從冒險者身邊繞過去）
        var at = (goblin.X, goblin.Y);
        g.Zone.TryMove(g.Player, Math.Clamp(goblin.X - 2, 0, 79), goblin.Y);
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.NotEqual(at, (goblin.X, goblin.Y));
        Assert.True(Far(g, goblin) >= 8, $"只離 {Far(g, goblin)} 格");
    }

    [Fact]
    public void 撤退的狀態跟著存檔()
    {
        var (g, goblin) = Fight();
        goblin.AddPart(new SelfPreservation { Threshold = 60 }).RetreatTurns = 12;
        goblin.AddPart(new KeepDistance());
        var back = ConditionTests.Reload(g).Zone.AllObjects().Single(o => o.Blueprint == "Goblin");
        Assert.Equal((60, 12), (back.GetPart<SelfPreservation>()!.Threshold, back.GetPart<SelfPreservation>()!.RetreatTurns));
        Assert.True(back.HasPart<KeepDistance>());
    }

    [Fact]
    public void 保持距離的生命過半時不靠近_受了傷才打過來_相鄰照樣打()
    {
        var (g, goblin) = Fight(4);
        goblin.AddPart(new KeepDistance());
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.True(Far(g, goblin) >= 13);
        goblin.GetStat(Stats.Hitpoints)!.Penalty = 60;
        goblin.RemovePart(goblin.GetPart<NaturalHealing>()!);
        for (var i = 0; i < 20; i++) g.Wait();
        Assert.Equal(1, Far(g, goblin));
        goblin.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g.Log.Clear();
        g.Wait();
        Assert.Contains(g.Log, l => l.StartsWith("哥布林"));
    }

    [Theory]
    [InlineData("Wolf")]
    [InlineData("Goat")]
    [InlineData("Goblin")]
    public void 現有的生物都沒有這些習性(string blueprint)
    {
        var o = GameObjectFactory.Create(blueprint);
        Assert.False(o.HasPart<SelfPreservation>() || o.HasPart<KeepDistance>());
    }
}
