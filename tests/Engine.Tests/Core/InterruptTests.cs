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
        // 右邊 20 格清出來，看得遠
        for (var x = 1; x <= 20; x++)
            for (var y = -1; y <= 1; y++)
                foreach (var o in g.Zone.ObjectsAt(g.Player.X + x, g.Player.Y + y).Where(o => !o.HasTag("Floor")).ToList()) g.Zone.Remove(o);
        TestData.Look(g);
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
        // 被咬到流血也會停下，原因就不一樣了
        wolf.RemovePart(wolf.GetPart<BleedingOnHit>()!);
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

    // 第 After 次輪到自己時動不了一次
    private sealed class Stunned : Part, IHandle<BeginTakeActionEvent>
    {
        public int After { get; set; }
        public bool HandleEvent(BeginTakeActionEvent e) => After-- != 0;
    }

    [Fact]
    public void 不能行動_停下寫原因()
    {
        var g = Quiet();
        g.Player.AddPart(new Stunned { After = 1 });
        Assert.True(g.StartWait(5));
        Assert.True(g.TickAuto());
        Assert.False(g.TickAuto());
        Assert.Equal("你停下等待，因為你不能行動。", g.Log[^1]);
        // 等 2 回合，加上動不了的 1 回合
        Assert.Equal(3, g.TurnsSurvived);
    }

    [Fact]
    public void 自動休息跟一回合一回合等_回血一樣快()
    {
        var (auto, manual) = (Quiet(), Quiet());
        foreach (var g in new[] { auto, manual })
        {
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100;
            g.Player.GetStat(Stats.Hitpoints)!.Penalty = 90;
        }
        Assert.True(auto.StartRest());
        for (var i = 0; i < 60; i++) { auto.TickAuto(); manual.Wait(); }
        Assert.Equal(60, auto.TurnsSurvived);
        Assert.Equal(manual.Player.Stat(Stats.Hitpoints), auto.Player.Stat(Stats.Hitpoints));
    }

    [Fact]
    public void 看得到敵人不讓開始走路與探索()
    {
        var g = Quiet();
        Beside(g, "Wolf");
        g.Wait();
        var before = g.Actions.Segments;
        Assert.False(g.StartWalkCenter());
        Assert.False(g.StartWalkEdge(1, 0));
        Assert.False(g.StartExplore());
        Assert.Equal(before, g.Actions.Segments);
        Assert.Contains("看到狼，不能開始走過去。", g.Log);
    }

    [Fact]
    public void 點遠處_看得到敵人只走一步_沒有敵人照舊自動走()
    {
        var g = Quiet();
        var (x, y) = (g.Player.X, g.Player.Y);
        Assert.True(g.WalkOrStep(x + 8, y));
        Assert.True(g.AutoRunning);
        Assert.Equal((x, y), (g.Player.X, g.Player.Y));

        g = Quiet();
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, x + 10, y);
        wolf.ApplyEffect(new ParalyzedEffect { Duration = 50 });
        g.Log.Clear();
        Assert.False(g.WalkOrStep(x + 8, y));
        Assert.False(g.AutoRunning);
        Assert.Equal((x + 1, y), (g.Player.X, g.Player.Y));
        Assert.DoesNotContain(g.Log, l => l.Contains("不能開始"));
        // 每點一次走一步
        g.WalkOrStep(x + 8, y);
        Assert.Equal((x + 2, y), (g.Player.X, g.Player.Y));
    }

    // 使用者定：近戰的 15 格內才停，有弓有箭的 80 格；等待照舊看得到就不行
    [Theory]
    [InlineData(18, false, false)]
    [InlineData(14, false, true)]
    [InlineData(18, true, true)]
    public void 走路只為了警戒範圍內的敵人停(int far, bool bow, bool stops)
    {
        var g = Quiet();
        var goblin = GameObjectFactory.Create("Goblin");
        goblin.GetPart<Inventory>()!.Objects.Clear();
        g.Zone.Add(goblin, g.Player.X + far, g.Player.Y);
        goblin.ApplyEffect(new ParalyzedEffect { Duration = 50 });
        if (bow)
        {
            goblin.GetPart<Inventory>()!.Objects.Add(GameObjectFactory.Create("ShortBow"));
            goblin.GetPart<Inventory>()!.Objects.Add(TestData.Arrows(5));
        }
        Assert.Contains(goblin, g.VisibleFoes);
        Assert.Equal(stops, g.AlarmingFoes.Contains(goblin));
        Assert.False(g.StartWait(5));
        Assert.Equal(!stops, g.WalkOrStep(g.Player.X + 8, g.Player.Y));
        if (stops) return;
        // 走到 15 格內就停
        while (g.TickAuto()) { }
        Assert.Equal(15, goblin.X - g.Player.X);
        Assert.Contains("你停下走路，因為看到哥布林。", g.Log);
    }

    [Fact]
    public void 有敵人時點走不到的地方_寫原因不花時間()
    {
        var g = Quiet();
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 10, g.Player.Y);
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) })
        {
            foreach (var o in g.Zone.ObjectsAt(g.Player.X + dx, g.Player.Y + dy).ToList()) g.Zone.Remove(o);
            g.Zone.Add(GameObjectFactory.Create("HouseWall"), g.Player.X + dx, g.Player.Y + dy);
        }
        var before = g.Actions.Segments;
        g.WalkOrStep(g.Player.X + 5, g.Player.Y);
        Assert.Equal("沒有路可以走過去。", g.Log[^1]);
        Assert.Equal(before, g.Actions.Segments);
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
        wolf.Tags.Remove("Role");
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
