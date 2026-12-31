using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S1 等待：等回合、休息到回滿、休息到天亮、敵人擋住開始、中斷與進度
public class WaitTests
{
    public WaitTests() => TestData.Load();

    // 清掉冒險者以外的生物，時間不浮動
    private static GameState Quiet(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    [Fact]
    public void 等二十回合_一次一回合_做完寫結束()
    {
        var g = Quiet();
        Assert.True(g.StartWait(20));
        for (var i = 0; i < 19; i++) Assert.True(g.TickAuto());
        Assert.Contains("剩 1 回合", g.AutoProgress);
        Assert.False(g.TickAuto());
        Assert.False(g.AutoRunning);
        Assert.Equal(20, g.TurnsSurvived);
        Assert.Equal("你結束等待。", g.Log[^1]);
    }

    [Fact]
    public void 看得到敵人就不讓開始等待_寫看到誰()
    {
        var g = Quiet();
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 2, g.Player.Y);
        Assert.True(g.Visible[wolf.X, wolf.Y]);
        Assert.False(g.StartWait(20));
        Assert.False(g.AutoRunning);
        Assert.Equal(0, g.Actions.Segments);
        Assert.Contains(g.Log, l => l.Contains("狼") && l.Contains("不能開始等待"));
    }

    [Fact]
    public void 中斷之後不再跑_寫停下與原因()
    {
        var g = Quiet();
        g.StartWait(20);
        Assert.True(g.TickAuto());
        g.InterruptAuto("你按了鍵");
        Assert.False(g.AutoRunning);
        Assert.Equal("你停下等待，因為你按了鍵。", g.Log[^1]);
        var seg = g.Actions.Segments;
        Assert.False(g.TickAuto());
        Assert.Equal(seg, g.Actions.Segments);
    }

    [Fact]
    public void 休息到回滿_滿了就停()
    {
        var g = Quiet();
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        hp.Penalty = 5;
        Assert.True(g.StartRest());
        Assert.Contains("休息中", g.AutoProgress);
        var steps = 0;
        while (g.TickAuto() && steps++ < 2000) { }
        Assert.False(g.AutoRunning);
        Assert.Equal(0, hp.Penalty);
        Assert.True(g.TurnsSurvived > 0);
        Assert.Equal("你結束休息。", g.Log[^1]);
    }

    [Fact]
    public void 本來就滿或是沒有自然回血_寫一句並不花時間()
    {
        var g = Quiet();
        Assert.False(g.StartRest());
        Assert.Equal("你的生命是滿的。", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 3;
        g.Player.RemovePart(g.Player.GetPart<NaturalHealing>()!);
        Assert.False(g.StartRest());
        Assert.Equal("你不會自然回復生命。", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 休息到天亮_白天不休息_晚上等到天亮()
    {
        var g = Quiet();
        Assert.True(g.Now.IsDay);
        Assert.False(g.StartRestToDay());
        Assert.Equal("現在是白天。", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
        // 把時間移到晚上 19 點（第 950 回合）：離隔天 5 點還有 500 回合
        g.Actions.Segments = (long)(950 - Calendar.StartTurnOfDay) * ActionManager.SegmentsPerTurn;
        Assert.False(g.Now.IsDay);
        Assert.True(g.StartRestToDay());
        var steps = 0;
        while (g.TickAuto() && steps++ < 2000) { }
        Assert.False(g.AutoRunning);
        Assert.True(g.Now.IsDay);
        Assert.Equal("你結束休息。", g.Log[^1]);
    }
}
