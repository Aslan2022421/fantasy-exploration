using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V6 訊息的顏色與傷害數字：照 Qud 的 Combat、Physics、ColorCoding；存檔、舊存檔
public class LogColorTests
{
    public LogColorTests() => TestData.Load();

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

    private static List<(string Line, string Colors)> Lines(GameState g) => g.Log.Select((l, i) => (l, g.ColorsOf(i))).ToList();

    [Fact]
    public void 標記一層包一層_拆出文字與每個字的顏色()
    {
        Assert.Equal(("甲乙丙丁", "gWgy"), LogColor.Parse("{{g|甲{{W|乙}}丙}}丁"));
        Assert.Equal(("沒有標記", "yyyy"), LogColor.Parse("沒有標記"));
    }

    [Fact]
    public void 打鬥_各種結果的顏色()
    {
        var g = Quiet();
        var wolf = Beside(g, "Wolf");
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 5000;
        // 這裡只看打鬥那幾行，不要流血的訊息
        wolf.RemovePart(wolf.GetPart<BleedingOnHit>()!);
        for (var i = 0; i < 100; i++) g.AttackObject(wolf);
        var seen = new HashSet<string>();
        foreach (var (line, colors) in Lines(g))
        {
            var mine = line.StartsWith("你");
            if (!mine && !line.StartsWith("狼")) continue;
            var hurt = line.Contains("點傷害") && !line.Contains(" 0 點");
            Assert.Equal(mine ? hurt ? 'g' : 'r' : hurt ? 'R' : 'y', colors[0]);
            seen.Add($"{mine}{hurt}");
            // 穿透次數另外上色
            if (hurt)
            {
                var at = line.IndexOf("穿透 ", StringComparison.Ordinal);
                Assert.Equal(LogColor.OfPenetrations(line[at + 3] - '0'), colors[at]);
            }
        }
        Assert.Equal(4, seen.Count);
        // 沒打中時，後面的命中率是灰的
        var miss = Lines(g).First(l => l.Line.StartsWith("你") && l.Line.Contains("中狼。["));
        Assert.Equal('y', miss.Colors[^1]);
    }

    [Fact]
    public void 對誰好對誰壞_照身分與有沒有盯著冒險者()
    {
        var g = Quiet();
        var wolf = Beside(g, "Wolf");
        var brain = wolf.GetPart<Brain>()!;
        Assert.Equal(('G', 'R'), (g.ColorFor(g.Player, null), g.ColorFor(null, g.Player)));
        brain.Locked = false;
        Assert.Equal(('r', 'g'), (g.ColorFor(wolf, null), g.ColorFor(null, wolf)));
        brain.Locked = true;
        Assert.Equal(('R', 'G'), (g.ColorFor(wolf, null), g.ColorFor(null, wolf)));
        var villager = GameObjectFactory.Create("Villager");
        villager.GetPart<Brain>()!.Faction = "Village:1.1";
        Assert.Equal(('y', 'y'), (g.ColorFor(villager, null), g.ColorFor(null, villager)));
        g.Reputations["Village:1.1"] = 300;
        Assert.Equal(('g', 'r'), (g.ColorFor(villager, null), g.ColorFor(null, villager)));
        Assert.Equal('y', g.ColorFor(GameObjectFactory.Create("Goat"), null));
    }

    [Fact]
    public void 死亡_經驗只有數字_狀態開始與結束()
    {
        var g = Quiet();
        var wolf = Beside(g, "Wolf");
        wolf.GetPart<Brain>()!.Locked = true;
        Damage.Deal(wolf, 500, g.Player);
        Assert.Contains(("狼死了。", "GGGG"), Lines(g));
        var xp = Lines(g).First(l => l.Line.Contains("點經驗"));
        Assert.Equal(string.Concat(xp.Line.Select(c => char.IsDigit(c) ? 'C' : 'y')), xp.Colors);
        g.Player.ApplyEffect(new StunEffect { Duration = 3 });
        Assert.Equal(("你昏迷了！", "RRRRR"), Lines(g).Last());
        g.Player.RemoveEffects(_ => true);
        Assert.Equal('G', Lines(g).Last().Colors[0]);
    }

    [Fact]
    public void 沒有顏色的訊息夾在中間_不會錯位()
    {
        var g = Quiet();
        g.Log.Clear();
        g.Log.Add("一");
        g.AddLine("{{g|二}}");
        g.Log.Add("三");
        g.AddLine("{{R|四}}");
        g.Log.Add("五");
        Assert.Equal(new[] { "y", "g", "y", "R", "y" }, Lines(g).Select(l => l.Colors));
    }

    [Fact]
    public void 顏色存檔讀檔_超過保留行數也對得上_舊存檔都是灰的()
    {
        var g = Quiet();
        for (var i = 0; i < SaveGame.LogKept + 30; i++) g.AddLine($"第 {{{{{(i % 2 == 0 ? 'g' : 'R')}|{i}}}}} 行");
        var path = Path.Combine(Path.GetTempPath(), $"fe-color-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            Assert.Equal(Lines(g).TakeLast(SaveGame.LogKept), Lines(SaveGame.Load(path)!));
            var json = File.ReadAllText(path);
            var from = json.IndexOf("\"LogColors\"", StringComparison.Ordinal);
            var to = json.IndexOf("\"Quests\"", StringComparison.Ordinal);
            File.WriteAllText(path, json.Remove(from, to - from).Replace($"\"FormatVersion\":{SaveGame.FormatVersion}", "\"FormatVersion\":20"));
            Assert.All(Lines(SaveGame.Load(path)!), l => Assert.All(l.Colors, c => Assert.Equal('y', c)));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 傷害數字_每一下各記一個_只記看得到的生物()
    {
        var g = Quiet();
        var wolf = Beside(g, "Wolf");
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 100;
        Damage.Deal(wolf, 5, g.Player);
        Damage.Deal(wolf, 7, g.Player);
        Assert.Equal(new[] { new HurtMark(wolf, wolf.X, wolf.Y, 5, 100), new HurtMark(wolf, wolf.X, wolf.Y, 7, 100) }, g.Hurts);
        g.Hurts.Clear();
        var hidden = GameObjectFactory.Create("Goat");
        var spot = (from hx in Enumerable.Range(0, Zone.Width) from hy in Enumerable.Range(0, Zone.Height)
            where !g.Visible[hx, hy] && g.Zone.CanEnter(hidden, hx, hy) select (hx, hy)).First();
        g.Zone.Add(hidden, spot.hx, spot.hy);
        Damage.Deal(hidden, 3);
        Assert.Empty(g.Hurts);
    }
}
