using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W5 日光與光線：亮圈隨時刻變大變小、只在地表、暗處的生物不會洩漏
public class DaylightTests
{
    public DaylightTests() => TestData.Load();

    // 把時刻調到一天的第幾回合，過一回合讓畫面更新
    internal static void SetTurnOfDay(GameState g, int turn)
    {
        g.Actions.Segments = ((turn - 1 - Calendar.StartTurnOfDay + Calendar.TurnsPerDay) % Calendar.TurnsPerDay) * ActionManager.SegmentsPerTurn;
        g.Wait();
        Assert.Equal(turn, g.Now.TurnOfDay);
    }

    [Theory]
    [InlineData(249, 0)] // 4:59 以前
    [InlineData(250, 0)] // 5:00
    [InlineData(251, 1)]
    [InlineData(317, 67)] // 6:20
    [InlineData(331, 81)] // 整區全亮
    [InlineData(912, 662)]
    [InlineData(913, 80)] // 18:15
    [InlineData(980, 13)] // 19:36
    [InlineData(993, 0)]
    [InlineData(1100, 0)]
    public void 亮圈大小(int turn, int radius) => Assert.Equal(radius, new Calendar(turn).DaylightRadius);

    [Theory]
    [InlineData(325, 0)]
    [InlineData(999, 6)]
    [InlineData(1000, 7)]
    [InlineData(324, 9)]
    public void 日夜圖的段(int turn, int phase) => Assert.Equal(phase, new Calendar(turn).ClockPhase);

    [Fact]
    public void 白天整區看得到_清晨只看得到亮圈裡_半夜有月光()
    {
        var g = ConditionTests.Field();
        SetTurnOfDay(g, 600);
        Assert.True(g.Visible[40, 12] && g.Visible[1, 12] && g.Visible[78, 12]);
        SetTurnOfDay(g, 265);
        Assert.True(g.Visible[55, 12]);
        Assert.False(g.Visible[56, 12]);
        SetTurnOfDay(g, 1100);
        Assert.True(g.Visible[40 + Lighting.MoonRadius, 12]);
        Assert.False(g.Visible[41 + Lighting.MoonRadius, 12]);
    }

    [Fact]
    public void 地下沒有日光也沒有月光_身邊三格記成看過()
    {
        var g = ConditionTests.Field();
        SetTurnOfDay(g, 600);
        var (x, y) = g.World.StairsDownPosition(g.Zone.WX, g.Zone.WY, Zone.SurfaceZ);
        if (g.StairsHere == null)
        {
            foreach (var o in g.Zone.ObjectsAt(x, y).Where(o => o.GetPart<Physics>()?.Solid == true).ToList()) g.Zone.Remove(o);
            if (!g.Zone.ObjectsAt(x, y).Any(o => o.HasPart<StairsDown>())) g.Zone.Add(GameObjectFactory.Create("StairsDown"), x, y);
            g.Zone.TryMove(g.Player, x, y);
        }
        Assert.True(g.Climb(down: true));
        var seen = 0;
        for (var i = 0; i < Zone.Width; i++)
            for (var j = 0; j < Zone.Height; j++)
                if (g.Visible[i, j]) { seen++; Assert.True(Math.Max(Math.Abs(i - g.Player.X), Math.Abs(j - g.Player.Y)) <= 1); }
        Assert.InRange(seen, 1, 9);
        // 洞裡可能四面都是岩壁：清開附近再看
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.GetPart<Physics>()?.Solid == true && Math.Max(Math.Abs(o.X - g.Player.X), Math.Abs(o.Y - g.Player.Y)) <= 5).ToList()) g.Zone.Remove(o);
        TestData.Look(g);
        var felt = Geography.Cells.Where(p => p.x < Zone.Width && p.y < Zone.Height && g.Seen[p.x, p.y] && !g.Visible[p.x, p.y]).ToList();
        Assert.NotEmpty(felt);
        Assert.All(felt, p => Assert.True((p.x - g.Player.X) * (p.x - g.Player.X) + (p.y - g.Player.Y) * (p.y - g.Player.Y) <= Lighting.FeelRadius * Lighting.FeelRadius));
    }

    [Fact]
    public void 世界地圖不受光線影響()
    {
        var g = ConditionTests.Field();
        SetTurnOfDay(g, 1100);
        Assert.True(g.EnterWorldMap());
        Assert.True(g.Visible[0, 0] && g.Visible[79, 24]);
    }

    [Fact]
    public void 暗處的敵人看得到你_你看不到牠_哪裡都不洩漏()
    {
        var g = ConditionTests.Field();
        SetTurnOfDay(g, 600);
        var wolf = ConditionTests.Put(g, "Wolf", 12, 0);
        // 站著不動：看得到牠是不是盯上你就好
        wolf.ApplyEffect(new StuckEffect { Duration = 9999 });
        g.SetTarget(wolf);
        Assert.Same(wolf, g.DefaultAimTarget);
        wolf.GetPart<Brain>()!.ForgetTargets();
        SetTurnOfDay(g, 1100);
        for (var i = 0; i < 60 && !wolf.GetPart<Brain>()!.Locked; i++) g.Wait();
        Assert.True(wolf.GetPart<Brain>()!.Locked);
        Assert.False(g.Visible[wolf.X, wolf.Y]);
        Assert.True(g.Seen[wolf.X, wolf.Y]);
        Assert.Empty(g.VisibleFoes);
        Assert.Null(g.NearestVisibleFoe);
        Assert.Null(g.DefaultAimTarget);
        Assert.Null(g.Aim(wolf.X, wolf.Y).Target);
        Assert.Equal(MiniMapKind.Ground, MiniMapCell.Of(g, wolf.X, wolf.Y));
    }
}
