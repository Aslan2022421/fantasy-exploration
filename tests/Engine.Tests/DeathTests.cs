using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S11 死亡（D6-7）：生命到 0 先送 BeforeDieEvent，零件回傳 false 就不死；DeathVerb 與 DeathMessage 標籤
public class DeathTests
{
    public DeathTests() => TestData.Load();

    // 記下收到哪幾個死亡事件；AllowBefore 是 false 時回傳 false 攔下死亡
    private sealed class DeathWatcher : Part, IHandle<BeforeDieEvent>, IHandle<DeathEvent>
    {
        public List<string> Seen { get; } = new();
        public bool AllowBefore { get; set; }

        public bool HandleEvent(BeforeDieEvent e)
        {
            Seen.Add($"before:{e.Killer?.Name}");
            return AllowBefore;
        }

        public bool HandleEvent(DeathEvent e)
        {
            Seen.Add($"death:{e.Killer?.Name}");
            return true;
        }
    }

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static GameObject Wolf(GameState g)
    {
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, 12, 12);
        return wolf;
    }

    [Fact]
    public void 生命到零先送BeforeDieEvent_回傳false就不死_生命留一()
    {
        var g = Field();
        var wolf = Wolf(g);
        var watcher = wolf.AddPart(new DeathWatcher());
        Damage.Deal(wolf, 1000, g.Player);
        Assert.Equal(new[] { "before:你" }, watcher.Seen);
        Assert.False(wolf.IsDead);
        Assert.Equal(1, wolf.GetStat(Stats.Hitpoints)!.Value);
        Assert.Same(g.Zone, wolf.Zone);
        Assert.DoesNotContain(g.Log, l => l.Contains("狼死了"));
    }

    [Fact]
    public void 沒被攔下_BeforeDieEvent之後才送DeathEvent()
    {
        var g = Field();
        var wolf = Wolf(g);
        var watcher = wolf.AddPart(new DeathWatcher { AllowBefore = true });
        Damage.Deal(wolf, 1000, g.Player);
        Assert.Equal(new[] { "before:你", "death:你" }, watcher.Seen);
        Assert.True(wolf.IsDead);
        Assert.Null(wolf.Zone);
        Assert.Contains("狼死了。", g.Log);
    }

    [Fact]
    public void 第一次攔下_第二次放行就死()
    {
        var g = Field();
        var wolf = Wolf(g);
        var watcher = wolf.AddPart(new DeathWatcher());
        Damage.Deal(wolf, 1000, g.Player);
        Assert.False(wolf.IsDead);
        watcher.AllowBefore = true;
        Damage.Deal(wolf, 1, g.Player);
        Assert.True(wolf.IsDead);
        Assert.Equal(new[] { "before:你", "before:你", "death:你" }, watcher.Seen);
    }

    [Fact]
    public void 死亡動詞標籤換掉死了()
    {
        var g = Field();
        var wolf = Wolf(g);
        wolf.Tags["DeathVerb"] = "化為灰燼";
        Damage.Deal(wolf, 1000, g.Player);
        Assert.Contains("狼化為灰燼。", g.Log);
        Assert.DoesNotContain("狼死了。", g.Log);
    }

    [Fact]
    public void 死亡整句標籤換掉整句()
    {
        var g = Field();
        var wolf = Wolf(g);
        wolf.Tags["DeathMessage"] = "{0}慘叫一聲倒下。";
        Damage.Deal(wolf, 1000, g.Player);
        Assert.Contains("狼慘叫一聲倒下。", g.Log);
        Assert.DoesNotContain("狼死了。", g.Log);
    }

    [Fact]
    public void 沒有標籤的照舊_生物死了_非生物被打壞了()
    {
        var g = Field();
        var wolf = Wolf(g);
        Damage.Deal(wolf, 1000, g.Player);
        Assert.Contains("狼死了。", g.Log);
        var club = GameObjectFactory.Create("Club");
        g.Zone.Add(club, 12, 12);
        Damage.Deal(club, 1000, g.Player);
        Assert.Contains("棍棒被打壞了。", g.Log);
    }

    [Fact]
    public void 放棄角色_存檔刪掉_另存一份供查閱()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"fe-abandon-{Guid.NewGuid():N}");
        try
        {
            var path = Path.Combine(dir, "save.json");
            var g = new GameState(5) { SavePath = path };
            SaveGame.Save(g, path);
            g.Abandon();
            Assert.False(File.Exists(path));
            Assert.Single(Directory.GetFiles(Path.Combine(dir, "deaths")));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
