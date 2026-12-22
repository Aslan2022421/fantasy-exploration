using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S2 中斷：看到敵人、受傷、不能行動時停，寫停下與原因；難度與忽略選項
public class InterruptTests
{
    public InterruptTests() => TestData.Load();

    private static GameState Quiet(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    // 冒險者旁邊（看得見）放一隻生物
    private static GameObject Beside(GameState g, string blueprint)
    {
        var (dx, dy) = TestData.FreeDir(g);
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return o;
    }

    [Fact]
    public void 等中出現敵人_停下寫原因_記下那一格()
    {
        var g = Quiet();
        Assert.True(g.StartWait(20));
        var wolf = Beside(g, "Wolf");
        wolf.GetPart<Brain>()!.Locked = false;
        Assert.False(g.TickAuto());
        Assert.False(g.AutoRunning);
        Assert.Equal((wolf.X, wolf.Y), g.InterruptCell);
        Assert.Contains(g.Log, l => l == "你停下等待，因為看到狼。");
        Assert.True(g.Visible[wolf.X, wolf.Y]);
    }

    [Fact]
    public void 等待中受傷_停下寫原因()
    {
        var g = Quiet();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100;
        Assert.True(g.StartWait(20));
        Damage.Deal(g.Player, 5, null);
        Assert.False(g.TickAuto());
        Assert.Equal("你停下等待，因為你受傷了。", g.Log[^1]);
        Assert.Null(g.InterruptCell);
    }

    private sealed class Stunned : Part, IHandle<BeginTakeActionEvent>
    {
        public bool HandleEvent(BeginTakeActionEvent e) => false;
    }

    [Fact]
    public void 不能行動_停下寫原因()
    {
        var g = Quiet();
        g.Player.AddPart(new Stunned());
        Assert.True(g.StartWait(5));
        Assert.False(g.TickAuto());
        Assert.Equal("你停下等待，因為你不能行動。", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 距離很遠的敵人照選項忽略_休息時不忽略()
    {
        var g = Quiet();
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 20, g.Player.Y);
        Assert.True(g.Visible[wolf.X, wolf.Y]);
        g.Options.IgnoreBeyondDistance = 10;
        Assert.True(g.StartWait(3));
        Assert.True(g.TickAuto());
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 3;
        Assert.False(g.StartRest());
        Assert.Contains(g.Log, l => l.Contains("狼") && l.Contains("不能開始休息"));
    }

    [Fact]
    public void 比門檻弱的敵人照選項忽略_強的不忽略()
    {
        var g = Quiet();
        var wolf = Beside(g, "Wolf");
        wolf.RemovePart(wolf.GetPart<MeleeWeapon>()!);
        wolf.GetStat(Stats.Level)!.BaseValue = 1;
        // 狼 1 級減冒險者 1 級是 0；門檻 1 表示 0 以下忽略
        g.Options.IgnoreBelowDifficulty = 1;
        Assert.True(g.StartWait(2));
        Assert.True(g.TickAuto());
        g.Options.IgnoreBelowDifficulty = 0;
        Assert.False(g.StartWait(2));
    }

    [Theory]
    [InlineData("Minion", -5)]
    [InlineData("Skirmisher", -3)]
    [InlineData("Leader", 3)]
    [InlineData("Summoner", 4)]
    [InlineData("Hero", 5)]
    public void 難度照Role標籤加減(string role, int expected)
    {
        var me = GameObjectFactory.Create("Adventurer");
        var other = GameObjectFactory.Create("Goblin");
        other.GetStat(Stats.Level)!.BaseValue = me.Stat(Stats.Level, 1);
        other.Tags["Role"] = role;
        Assert.Equal(expected, Difficulty.Value(me, other));
    }

    [Theory]
    [InlineData(15, "不可能")]
    [InlineData(10, "非常難")]
    [InlineData(5, "難")]
    [InlineData(4, "普通")]
    [InlineData(-5, "普通")]
    [InlineData(-10, "容易")]
    [InlineData(-11, "不值一提")]
    public void 難度文字的分界(int value, string text) => Assert.Equal(text, Difficulty.Text(value));
}
