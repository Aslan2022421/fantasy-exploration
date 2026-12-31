using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// U8 無聊：等 1～10 回合、閒晃、亂走；看到冒險者或被打立刻回神
public class IdleTests
{
    public IdleTests() => TestData.Load();

    private static (GameState g, GameObject o, Brain brain) Bored(string blueprint, int dx, params string[] tags)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var o = ConditionTests.Put(g, blueprint, dx, 0, hostile: false);
        foreach (var t in tags) o.Tags[t] = "";
        return (g, o, o.GetPart<Brain>()!);
    }

    [Fact]
    public void 沒事就等一到十回合_不會亂動()
    {
        var (g, goat, brain) = Bored("Goat", 20);
        var starts = new List<int>();
        var last = 0;
        for (var i = 0; i < 3000; i++)
        {
            g.Wait();
            // 剩 0 的下一次才重新想，剛想好的比上一次大或是從 0 開始
            if (last == 0) starts.Add(brain.WaitTurns + 1);
            last = brain.WaitTurns;
        }
        Assert.Equal((60, 12), (goat.X, goat.Y));
        Assert.Equal((1, 10), (starts.Min(), starts.Max()));
        Assert.InRange(starts.Average(), 5.1, 5.9);
    }

    [Theory]
    [InlineData(false, 0.07, 0.13)]
    [InlineData(true, 1.0, 1.0)]
    public void 閒晃一成_不安分的每次都閒晃(bool restless, double min, double max)
    {
        var (g, goat, brain) = Bored("Goat", 20, restless ? new[] { "Restless" } : Array.Empty<string>());
        brain.Wanders = true;
        var wandered = 0;
        const int times = 1200;
        for (var i = 0; i < times; i++)
        {
            (brain.WanderX, brain.WanderY, brain.WaitTurns) = (-1, -1, 0);
            g.Wait();
            if (brain.WanderX >= 0) wandered++;
        }
        Assert.InRange(wandered / (double)times, min, max);
    }

    [Fact]
    public void 亂走型兩成_一次走五步_不走回出生點()
    {
        var (g, goat, brain) = Bored("Goat", 20, "Wanderer");
        int strolled = 0, tries = 0;
        for (var i = 0; i < 1500; i++)
        {
            brain.WaitTurns = 0;
            g.Zone.TryMove(goat, 60, 12);
            g.Wait();
            tries++;
            if (brain.StrollSteps == 0) continue;
            strolled++;
            Assert.Equal(4, brain.StrollSteps);
            for (var step = 3; step >= 0; step--)
            {
                var at = (goat.X, goat.Y);
                g.Wait();
                Assert.Equal(step, brain.StrollSteps);
                Assert.NotEqual(at, (goat.X, goat.Y));
            }
        }
        Assert.InRange(strolled / (double)tries, 0.17, 0.23);
    }

    [Fact]
    public void 離開出生點的先走回去()
    {
        var (g, goat, brain) = Bored("Goat", 20);
        g.Zone.TryMove(goat, 66, 12);
        for (var i = 0; i < 6; i++) g.Wait();
        Assert.Equal((60, 12), (goat.X, goat.Y));
    }

    [Fact]
    public void 等的時候看到冒險者立刻鎖定()
    {
        var (g, wolf, brain) = Bored("Wolf", 4);
        TestData.SetHostile(wolf, true);
        brain.WaitTurns = 10;
        g.Wait();
        Assert.True(brain.Locked);
        Assert.Equal(0, brain.WaitTurns);
        Assert.True(wolf.X < 44);
    }

    [Fact]
    public void 等的時候被打立刻回神()
    {
        var (_, goat, brain) = Bored("Goat", 4);
        brain.WaitTurns = 10;
        Damage.Deal(goat, 1);
        Assert.Equal(0, brain.WaitTurns);
    }

    [Fact]
    public void 等到一半存檔接得回來()
    {
        var (g, _, brain) = Bored("Goat", 20);
        brain.WaitTurns = 7;
        Assert.Equal(7, ConditionTests.Reload(g).Zone.AllObjects().Single(o => o.Blueprint == "Goat").GetPart<Brain>()!.WaitTurns);
    }
}

// U10 成群
public class FlockTests
{
    public FlockTests() => TestData.Load();

    private static GameObject Goat(GameState g, int dx, int dy, string with = "")
    {
        var o = ConditionTests.Put(g, "Goat", dx, dy, hostile: false);
        o.AddPart(new Flocks { FlocksWith = with });
        // 出生點不算，牠跟著群走
        (o.GetPart<Brain>()!.HomeX, o.GetPart<Brain>()!.HomeY) = (-1, -1);
        return o;
    }

    private static int Far(GameObject a, GameObject b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    [Fact]
    public void 八格內看得到就靠過去_不會貼在一起()
    {
        var g = ConditionTests.Field();
        var (a, b) = (Goat(g, 20, 0), Goat(g, 28, 0));
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.InRange(Far(a, b), 1, 4);
        int apart = 0, inRange = 0;
        for (var i = 0; i < 300; i++)
        {
            g.Wait();
            if (Far(a, b) > 8) apart++;
            if (Far(a, b) is >= 2 and <= 4) inRange++;
        }
        Assert.Equal(0, apart);
        Assert.True(inRange > 250, $"{inRange}");
    }

    [Fact]
    public void 超過八格或被擋住就不靠過去()
    {
        var g = ConditionTests.Field();
        var (a, b) = (Goat(g, 20, 0), Goat(g, 29, 0));
        for (var y = 0; y < Zone.Height; y++) g.Zone.Add(GameObjectFactory.Create("Rock"), g.Player.X + 6, y);
        var c = Goat(g, 4, 8);
        var d = Goat(g, 9, 8);
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.Equal(9, Far(a, b));
        Assert.Equal((44, 20, 49, 20), (c.X, c.Y, d.X, d.Y));
    }

    [Fact]
    public void 可以指定跟別的藍圖_有目標時不管群()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var villager = ConditionTests.Put(g, "Villager", 26, 0, hostile: false);
        var goat = Goat(g, 20, 0, with: "Villager");
        var alone = Goat(g, -20, 8);
        for (var i = 0; i < 20; i++) g.Wait();
        Assert.InRange(Far(goat, villager), 2, 3);
        Assert.Equal(20, alone.Y);
        var brain = goat.GetPart<Brain>()!;
        brain.AddOpinion(g.Player, OpinionKind.Attack, g.TurnsSurvived);
        brain.Locked = true;
        // 可能正在等，最多多等 10 回合
        for (var i = 0; i < 16; i++) g.Wait();
        Assert.True(Far(goat, villager) > 6);
    }

    [Fact]
    public void 現有的生物都不成群() =>
        Assert.DoesNotContain(new[] { "Wolf", "Goat", "Goblin", "Villager" }, b => GameObjectFactory.Create(b).HasPart<Flocks>());
}
