using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V6 訊息的語氣與傷害數字：有利、不利各兩種，跟冒險者無關的不上色；存檔、舊存檔
public class LogToneTests
{
    public LogToneTests() => TestData.Load();

    private static GameState Quiet(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 5000;
        return g;
    }

    private static GameObject Beside(GameState g, string blueprint)
    {
        var (dx, dy) = TestData.FreeDir(g);
        var o = GameObjectFactory.Create(blueprint);
        o.GetPart<Inventory>()?.Objects.Clear();
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return o;
    }

    private static IEnumerable<(string Line, LogTone Tone)> Lines(GameState g) => g.Log.Select((l, i) => (l, g.ToneOf(i)));

    [Fact]
    public void 打鬥_打中與沒打中各自的語氣()
    {
        var g = Quiet();
        var wolf = Beside(g, "Wolf");
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 5000;
        for (var i = 0; i < 100; i++) g.AttackObject(wolf);
        var lines = Lines(g).ToList();
        Assert.All(lines.Where(l => l.Line.StartsWith("你") && l.Line.Contains("點傷害") && !l.Line.Contains(" 0 點")), l => Assert.Equal(LogTone.Good, l.Tone));
        Assert.All(lines.Where(l => l.Line.StartsWith("你") && (l.Line.Contains("沒") && l.Line.Contains("中狼。") || l.Line.Contains("沒有穿透"))), l => Assert.Equal(LogTone.Missed, l.Tone));
        Assert.All(lines.Where(l => l.Line.StartsWith("狼") && l.Line.Contains("點傷害") && !l.Line.Contains(" 0 點")), l => Assert.Equal(LogTone.Bad, l.Tone));
        Assert.All(lines.Where(l => l.Line.StartsWith("狼") && (l.Line.Contains("中你。") || l.Line.Contains("沒有穿透"))), l => Assert.Equal(LogTone.FoeFailed, l.Tone));
        // 四種都真的出現過
        Assert.Equal(4, lines.Select(l => l.Tone).Where(t => t != LogTone.Normal).Distinct().Count());
    }

    [Fact]
    public void 打倒與經驗是有利_負面效果是不利_好了是有利()
    {
        var g = Quiet();
        var wolf = Beside(g, "Wolf");
        Damage.Deal(wolf, 500, g.Player);
        Assert.Contains(("狼死了。", LogTone.Good), Lines(g));
        Assert.Contains(Lines(g), l => l.Line.Contains("點經驗") && l.Tone == LogTone.Good);
        g.Player.ApplyEffect(new StunEffect { Duration = 3 });
        Assert.Equal(("你昏迷了！", LogTone.Bad), Lines(g).Last());
        g.Player.RemoveEffects(_ => true);
        Assert.Equal(("你清醒過來了。", LogTone.Good), Lines(g).Last());
        // 別人中的不上色
        var goat = Beside(g, "Goat");
        goat.ApplyEffect(new StunEffect { Duration = 3 });
        Assert.Equal(LogTone.Normal, Lines(g).Last().Tone);
    }

    [Fact]
    public void 沒有語氣的訊息夾在中間_不會錯位()
    {
        var g = Quiet();
        g.Log.Clear();
        g.Log.Add("一");
        g.AddLine("二", LogTone.Good);
        g.Log.Add("三");
        g.AddLine("四", LogTone.Bad);
        g.Log.Add("五");
        Assert.Equal(new[] { LogTone.Normal, LogTone.Good, LogTone.Normal, LogTone.Bad, LogTone.Normal }, Lines(g).Select(l => l.Tone));
    }

    [Fact]
    public void 語氣存檔讀檔_超過保留行數也對得上_舊存檔沒有就照原本的()
    {
        var g = Quiet();
        for (var i = 0; i < SaveGame.LogKept + 30; i++) g.AddLine($"第 {i} 行", i % 2 == 0 ? LogTone.Good : LogTone.Bad);
        var path = Path.Combine(Path.GetTempPath(), $"fe-tone-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal(Lines(g).TakeLast(SaveGame.LogKept), Lines(back));
            var json = File.ReadAllText(path);
            var from = json.IndexOf("\"LogTones\"", StringComparison.Ordinal);
            var to = json.IndexOf("\"Quests\"", StringComparison.Ordinal);
            File.WriteAllText(path, json.Remove(from, to - from).Replace($"\"FormatVersion\":{SaveGame.FormatVersion}", "\"FormatVersion\":20"));
            Assert.All(Lines(SaveGame.Load(path)!), l => Assert.Equal(LogTone.Normal, l.Tone));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 傷害數字_只記看得到的生物()
    {
        var g = Quiet();
        var wolf = Beside(g, "Wolf");
        var (x, y) = (wolf.X, wolf.Y);
        Damage.Deal(wolf, 500, g.Player);
        Assert.Equal(new HurtMark(x, y, 500, false), Assert.Single(g.Hurts));
        g.Hurts.Clear();
        Damage.Deal(g.Player, 3);
        Assert.Equal(new HurtMark(g.Player.X, g.Player.Y, 3, true), Assert.Single(g.Hurts));
        g.Hurts.Clear();
        var hidden = GameObjectFactory.Create("Goat");
        var spot = (from hx in Enumerable.Range(0, Zone.Width) from hy in Enumerable.Range(0, Zone.Height)
            where !g.Visible[hx, hy] && g.Zone.CanEnter(hidden, hx, hy) select (hx, hy)).First();
        g.Zone.Add(hidden, spot.hx, spot.hy);
        Damage.Deal(hidden, 3);
        Assert.Empty(g.Hurts);
    }
}
