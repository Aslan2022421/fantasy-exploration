using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S7 中斷後繼續：記得被打斷的自動走路、探索、休息，等待選單可以接著做
public class AutoResumeTests
{
    public AutoResumeTests() => TestData.Load();

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Seen[x, y] = true;
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static int Run(GameState g, int steps = 500)
    {
        var n = 0;
        while (g.TickAuto() && n++ < steps) { }
        return n;
    }

    [Fact]
    public void 被打斷的自動走路可以接著走()
    {
        var g = Field();
        Assert.False(g.CanResume);
        Assert.True(g.StartWalkTo(20, 12));
        Assert.True(g.TickAuto());
        g.InterruptAuto("你按了鍵");
        Assert.True(g.CanResume);
        Assert.Contains("繼續走到", g.ResumeText);
        Assert.True(g.ResumePaused());
        Assert.Equal(AutoKind.Walk, g.AutoKind);
        Run(g);
        Assert.Equal((20, 12), (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 被目標打斷的自動走路可以接著走到旁邊使用()
    {
        var g = Field();
        var chest = GameObjectFactory.Create("Chest");
        g.Zone.Add(chest, 20, 12);
        Assert.True(g.StartWalkTo(20, 12, chest));
        Assert.True(g.TickAuto());
        g.InterruptAuto("看到狼");
        Assert.True(g.CanResume);
        Assert.True(g.ResumePaused());
        Run(g);
        Assert.Same(chest, g.TakeAutoUseTarget());
    }

    [Fact]
    public void 被打斷的自動探索可以接著探索()
    {
        var g = Field();
        Assert.True(g.StartExplore());
        g.InterruptAuto("你按了鍵");
        Assert.True(g.CanResume);
        Assert.True(g.ResumePaused());
        Assert.Equal(AutoKind.Explore, g.AutoKind);
        Run(g);
        Assert.Equal("這裡沒有可以探索的地方了。", g.Log[^1]);
    }

    [Fact]
    public void 被打斷的休息可以接著休息()
    {
        var g = Field();
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        hp.Penalty = 5;
        Assert.True(g.StartRest());
        Assert.True(g.TickAuto());
        g.InterruptAuto("你按了鍵");
        Assert.Equal("繼續休息", g.ResumeText);
        Assert.True(g.ResumePaused());
        Assert.Equal(AutoKind.Rest, g.AutoKind);
        Run(g);
        Assert.Equal(0, hp.Penalty);
    }

    [Fact]
    public void 被打斷的休息到天亮可以接著休息()
    {
        var g = Field();
        g.Actions.Segments = (long)(950 - Calendar.StartTurnOfDay) * ActionManager.SegmentsPerTurn;
        Assert.True(g.StartRestToDay());
        Assert.True(g.TickAuto());
        g.InterruptAuto("你按了鍵");
        Assert.True(g.ResumePaused());
        Assert.Equal(AutoKind.RestToDay, g.AutoKind);
        Run(g);
        Assert.True(g.Now.IsDay);
    }

    [Fact]
    public void 開始別的自動動作以後就不再繼續剛才的事_等待不算可以繼續的()
    {
        var g = Field();
        g.StartWalkTo(20, 12);
        g.InterruptAuto("你按了鍵");
        Assert.True(g.CanResume);
        g.StartWait(1);
        Assert.False(g.CanResume);
        g.TickAuto();
        g.StartWait(5);
        g.InterruptAuto("你按了鍵");
        Assert.False(g.CanResume);
        Assert.False(g.ResumePaused());
    }
}
