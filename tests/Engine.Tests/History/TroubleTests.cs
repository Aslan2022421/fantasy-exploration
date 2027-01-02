using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村子眼前的麻煩：解決前不說原因、解決後改口、歷史多一段、每種原因都有句子、存檔
public class TroubleTests
{
    public TroubleTests() => TestData.Load();

    private static string You(string id, params (string, string)[] with) => Speech.Say(id, null, with);
    // 知道這件麻煩的村民
    private static List<GameObject> Folk(GameState g) => g.Zone.Creatures.Where(o => o.Blueprint == "Villager" && new Conversation(g, o).Options.Any(t => t.Label == You("you.trouble"))).ToList();

    private static Conversation Ask(GameState g, GameObject who)
    {
        var c = new Conversation(g, who);
        c.Options.Single(o => o.Label == You("you.trouble")).Do();
        Assert.DoesNotMatch(@"[{}]", c.Text);
        return c;
    }

    private static Lair SiteOf(GameState g, NationCard c) => g.World.Lairs.At(c.Site!.Value.x, c.Site.Value.y)!;

    // 開局村的麻煩是怪物造成的那一局
    private static GameState Troubled(int skip = 0)
    {
        var seed = Enumerable.Range(0, 200).Where(s => new ZoneManager(s) is var zm && zm.Cards.At(zm.Villages[0].x, zm.Villages[0].y) is { Foe: not "", Site: not null }).ElementAt(skip);
        return new GameState(seed);
    }

    private static void Clear(GameState g, Lair lair)
    {
        for (var z = Zone.SurfaceZ; z <= lair.Bottom; z++) g.World.GetZone(lair.WX, lair.WY, z);
        foreach (var o in g.World.Zones.Values.SelectMany(z => z.Creatures.Where(o => o.Tags.GetValueOrDefault(LairBuilder.Tag) == lair.Id)).ToList()) Damage.Deal(o, 10000, g.Player);
    }

    // 詞庫裡每一種原因配得上的每一種麻煩
    [Fact]
    public void 每種原因都寫得出歷史_各不相同_跟怪物有關的都有自己的句子()
    {
        var zm = new ZoneManager(1);
        var sample = zm.Cards.Nations.First(c => c.Neighbor != null);
        CardOption But(string id) => WorldCards.Options.Single(o => o.Slot == "but" && o.Id == id);
        // 跟怪物無關的原因只有一句通用的
        string Plain(string but, string foe) => NationHistory.Solved(sample with { Cause = WorldCards.Options.Single(o => o.Id == "canal"), Foe = foe, But = But(but) }, 1003, "村子").Text;
        var texts = new List<string>();
        foreach (var cause in WorldCards.Options.Where(o => o.Slot == "cause"))
            foreach (var but in cause.Buts)
                foreach (var foe in cause.Foes.DefaultIfEmpty("Goblin"))
                {
                    var fact = NationHistory.Solved(sample with { Cause = cause, But = But(but), Foe = foe }, 1003, "村子");
                    Assert.StartsWith("1003 年，有個冒險者清掉了", fact.Text);
                    Assert.EndsWith("。", fact.Text);
                    Assert.DoesNotMatch("[他她{}]", fact.Text);
                    Assert.Contains(GameObjectFactory.NameOf(foe), fact.Text);
                    if (cause.Foes.Count == 0) continue;
                    Assert.NotEqual(Plain(but, foe), fact.Text);
                    texts.Add(fact.Text);
                }
        Assert.Equal(texts.Count, texts.Distinct().Count());
    }

    [Fact]
    public void 每種麻煩解決前後都有三種說法_不洩漏原因()
    {
        foreach (var but in WorldCards.Options.Where(o => o.Slot == "but"))
            foreach (var when in new[] { "now", "after" })
            {
                var lines = Speech.Raw($"{when}.{but.Id}").ToList();
                Assert.Equal(3, lines.Distinct().Count());
                // 只有大白天跑過來的那種，村民看得到是什麼怪物
                if (but.Id != "bold") Assert.All(lines, l => Assert.DoesNotContain("{foe}", l));
            }
    }

    [Fact]
    public void 清掉之後村民改口_歷史多一段記進日誌_存讀檔後還在()
    {
        var g = Troubled();
        var c = g.TroubleHere!;
        // 只問知道這件麻煩的人（每個村民只知道兩件事）
        var folk = g.Zone.Creatures.Where(o => o.HasPart<Talker>() && new Conversation(g, o).Options.Any(t => t.Label == You("you.trouble"))).ToList();
        var before = folk.Select(o => Ask(g, o)).ToList();
        Assert.InRange(before.Select(t => t.Text).Distinct().Count(), 2, 3);
        Assert.All(before, t => Assert.Contains(t.Options, o => o.Label == You("you.guess")));
        Assert.False(g.IsSolved(c));
        Assert.DoesNotContain(g.KnownHistory, h => h.Facts.Any(f => f.Id == NationHistory.SolvedId(c)));
        g.NewJournalEntries();

        Clear(g, SiteOf(g, c));
        Assert.True(g.IsSolved(c) && g.SolvedByMe(c));
        var fact = g.KnownHistory.Single(h => h.Group == c.Nation.Name).Facts.Single(f => f.Id == NationHistory.SolvedId(c));
        Assert.Equal(g.Now.Year, fact.Year);
        Assert.Single(g.NewJournalEntries(), l => l == $"你在日誌的「史事」記下{c.Nation.Name}的一段往事。");
        var after = folk.Select(o => Ask(g, o)).ToList();
        Assert.InRange(after.Select(t => t.Text).Distinct().Count(), 2, 3);
        Assert.Empty(after.Select(t => t.Text).Intersect(before.Select(t => t.Text)));
        var mine = after[0].Options.Single(o => o.Label == You("you.solved", ("foe", GameObjectFactory.NameOf(c.Foe))));
        mine.Do();
        Assert.Contains(after[0].Text, Speech.Raw("solved"));

        var path = Path.Combine(Path.GetTempPath(), $"fe-trouble-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.True(back.IsSolved(back.TroubleHere!));
            Assert.Contains(back.KnownHistory, h => h.Facts.Contains(fact));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 危險的地方另外問_附近沒有據點也答得出來_原因跟怪物無關的解決不了()
    {
        var seen = 0;
        for (var seed = 1; seed <= 30 && seen < 2; seed++)
        {
            if (new ZoneManager(seed).Cards.Nations.All(n => n.Foe != "" || n.Village == null)) continue;
            var g = new GameState(seed);
            var c = g.World.Cards.Nations.First(n => n.Foe == "" && n.Village != null);
            g.GoTo(c.Village!.Value.x, c.Village.Value.y);
            seen++;
            Assert.Same(c, g.TroubleHere);
            Assert.False(g.IsSolved(c));
            var talk = Ask(g, Folk(g)[0]);
            string news = g.ShortageNews() is { } goods ? You("shortage", ("goods", goods)) : "";
            Assert.Contains(talk.Text, Speech.Raw($"now.{c.But.Id}").Select(line => line + news));
            talk.Options.Single(o => o.Label == You("you.danger")).Do();
            Assert.NotEqual(Speech.Raw("trouble.none").Single(), talk.Text);
        }
        Assert.Equal(2, seen);
    }

    // 不是冒險者清掉的：村民一樣改口，但是不記成冒險者做的
    [Fact]
    public void 別的東西打死的_村民改口_歷史不寫()
    {
        var g = Troubled(1);
        var (c, lair) = (g.TroubleHere!, SiteOf(g, g.TroubleHere!));
        for (var z = Zone.SurfaceZ; z <= lair.Bottom; z++) g.World.GetZone(lair.WX, lair.WY, z);
        foreach (var o in g.World.Zones.Values.SelectMany(z => z.Creatures.Where(o => o.Tags.GetValueOrDefault(LairBuilder.Tag) == lair.Id)).ToList()) Damage.Deal(o, 10000);
        Assert.True(g.IsSolved(c));
        Assert.False(g.SolvedByMe(c));
        Assert.Empty(g.SolvedFacts);
        Assert.DoesNotContain(Ask(g, Folk(g)[0]).Options, o => o.Label.StartsWith("那些"));
    }
}
