using System.Text.RegularExpressions;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村民的名字、國名、對話與傳聞（Person、Nation.Name、Conversation、Speech、GameState.Deeds）
public class ConversationTests
{
    public ConversationTests() => TestData.Load();

    private static List<GameObject> Folk(GameState g) => g.Zone.Creatures.Where(o => o.HasPart<Talker>()).ToList();
    private static GameObject Elder(GameState g) => Folk(g).Single(o => o.GetPart<Talker>()!.QuestGiver);
    private static GameObject Plain(GameState g) => Folk(g).First(o => o.Blueprint == "Villager");
    private static string You(string id, params (string, string)[] with) => Speech.Say(id, null, with);

    // 知道這件事的人（每個村民只知道兩件）
    private static GameObject Knows(GameState g, string id) => Folk(g).First(o => Has(new Conversation(g, o), You(id)));

    private static bool Has(Conversation c, string label) => c.Options.Any(o => o.Label == label);

    private static Conversation Choose(Conversation c, string label)
    {
        c.Options.Single(o => o.Label == label).Do();
        Assert.DoesNotMatch(@"[{}]", c.Text);
        Assert.NotEqual("", c.Text);
        return c;
    }

    private static GameState With(Func<GameState, bool> ok) => Enumerable.Range(0, 200).Select(s => new GameState(s)).First(ok);

    // ---- 名字 ----

    [Fact]
    public void 同村的人不同名_名字是自己那一族的_村長熱心_同一個種子每次一樣()
    {
        for (var seed = 0; seed < 8; seed++)
        {
            var g = new GameState(seed);
            var folk = Folk(g);
            Assert.Equal(folk.Count, folk.Select(o => o.GetPart<Person>()!.Name).Distinct().Count());
            foreach (var o in folk)
            {
                var (person, species) = (o.GetPart<Person>()!, o.GetPart<Species>()!);
                Assert.Contains(person.Name, Names.People(species.Race).Concat(species.Race2 == "" ? Array.Empty<string>() : Names.People(species.Race2)));
            }
            Assert.Equal(Temper.Warm, Elder(g).GetPart<Person>()!.Temper);
            Assert.Equal(folk.Select(o => o.GetPart<Person>()!.Name), Folk(new GameState(seed)).Select(o => o.GetPart<Person>()!.Name));
        }
    }

    [Fact]
    public void 國名不重複_照首都那一族()
    {
        for (var seed = 1; seed <= 60; seed++)
        {
            var n = new ZoneManager(seed).Nations;
            Assert.Equal(Nations.Count, n.All.Select(a => a.Name).Distinct().Count());
            foreach (var a in n.All) Assert.Contains(a.Name, Names.Nations(n.RaceAt(a.Capital.x, a.Capital.y).Id));
        }
    }

    // ---- 台詞 ----

    [Fact]
    public void 台詞不分男女_照脾氣的三種都有()
    {
        foreach (var id in Speech.Ids)
        {
            var lines = Speech.Raw(id).ToList();
            Assert.All(lines, l => Assert.DoesNotMatch("[他她]", l));
            if (id.EndsWith(".tail") || id is "handled" or "promised" or "me" or "cleared.thanks" or "guess" or "solved") Assert.Equal(3, lines.Count);
        }
    }

    [Fact]
    public void 初次見面報名字_同村的人開場不一樣_再見面不再報()
    {
        var g = new GameState(3);
        var plain = Folk(g).Where(o => o.Blueprint == "Villager").Take(3).ToList();
        Assert.All(plain, o => Assert.EndsWith("村民", o.Name));
        var first = plain.Select(o => new Conversation(g, o)).ToList();
        for (var i = 0; i < plain.Count; i++)
        {
            Assert.Contains(plain[i].GetPart<Person>()!.Name, first[i].Text);
            Assert.Equal(plain[i].GetPart<Person>()!.Name, first[i].Title);
            // 說過話以後到處都寫名字
            Assert.Equal(first[i].Title, plain[i].Name);
        }
        Assert.Equal(3, first.Zip(plain, (c, o) => c.Text.Replace(o.GetPart<Person>()!.Name, "")).Distinct().Count());
        Assert.DoesNotContain(plain[0].GetPart<Person>()!.Name, new Conversation(g, plain[0]).Text);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 每一個人的每一條話題都說得完_沒有漏代入的字()
    {
        for (var seed = 0; seed < 6; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.Take(4))
            {
                g.GoTo(v.x, v.y);
                foreach (var o in Folk(g)) Walk(new Conversation(g, o), g, o, 3);
            }
        }

        static void Walk(Conversation c, GameState g, GameObject who, int depth)
        {
            Assert.DoesNotMatch(@"[{}]", c.Text);
            Assert.NotEmpty(c.Options);
            Assert.Equal(c.Options.Count, c.Options.Select(o => o.Label).Distinct().Count());
            Assert.All(c.Options, o => Assert.DoesNotMatch(@"[{}]", o.Label));
            if (depth == 0) return;
            // 接任務會改變世界，這裡不接；一條走完重開一場走下一條
            foreach (var option in c.Options.Where(o => o.Act == TalkAct.Say && o.Label != You("you.accept")).ToList())
            {
                option.Do();
                Assert.NotEqual("", c.Text);
                Assert.DoesNotMatch(@"[{}]", c.Text);
                foreach (var next in c.Options.Where(o => o.Act == TalkAct.Say && o.Label != You("you.accept")).ToList())
                {
                    next.Do();
                    Assert.DoesNotMatch(@"[{}]", c.Text);
                }
            }
        }
    }

    // ---- 誰聊得到什麼 ----

    [Fact]
    [Trait("Speed", "Slow")]
    public void 每個人聊的不一樣_答不出來的不列_整村問得到每一件()
    {
        var ids = new[] { "trouble", "howareyou", "village", "news", "ruin" };
        for (var seed = 0; seed < 12; seed++)
        {
            var g = new GameState(seed);
            List<string> Of(GameObject o) => ids.Where(id => Has(new Conversation(g, o), You($"you.{id}"))).ToList();
            var plain = Folk(g).Where(o => o.Blueprint == "Villager").ToList();
            Assert.All(plain, o => Assert.InRange(Of(o).Count, 1, 2));
            Assert.True(plain.Select(o => string.Join(",", Of(o))).Distinct().Count() > 1);
            Assert.All(Folk(g), o => Assert.Equal(Of(o), Of(o)));
            // 剛開局沒有人做過什麼事，沒有消息可講
            Assert.All(Folk(g), o => Assert.DoesNotContain("news", Of(o)));
            var all = Folk(g).SelectMany(Of).ToHashSet();
            Assert.Equal(g.TroubleHere != null || g.NearbyLair() != null, all.Contains("trouble"));
            Assert.Equal(g.NearestRuin != null, all.Contains("ruin"));
            Assert.Contains("village", all);
        }
    }

    // ---- 麻煩 ----

    [Fact]
    [Trait("Speed", "Slow")]
    public void 問麻煩講得出最近的據點_問在哪裡才標上地圖_沒有就不列()
    {
        int told = 0, calm = 0;
        for (var seed = 0; seed < 6; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.Take(8))
            {
                g.GoTo(v.x, v.y);
                var troubled = g.TroubleHere != null;
                if (!troubled && g.NearbyLair() == null)
                {
                    calm++;
                    Assert.DoesNotContain(Folk(g), o => Has(new Conversation(g, o), You("you.trouble")));
                    continue;
                }
                var c = Choose(new Conversation(g, Knows(g, "you.trouble")), You("you.trouble"));
                if (troubled) Choose(c, You("you.danger"));
                if (g.NearbyLair() is not { } lair)
                {
                    Assert.Equal(Speech.Raw("danger.none").Single(), c.Text);
                    continue;
                }
                told++;
                Assert.Contains(GameObjectFactory.NameOf(lair.Owner), c.Text);
                Assert.Contains(GameState.Compass(lair.WX - v.x, lair.WY - v.y) + "邊", c.Text);
                Assert.DoesNotContain(lair.Id, g.KnownLairs);
                Choose(c, You("you.where"));
                Assert.Contains(lair.Id, g.KnownLairs);
                Assert.False(Has(c, You("you.where")));
                Assert.True(Has(c, You("you.handled")));
                Choose(c, You("you.change"));
                Assert.True(Has(c, You("you.trouble")));
            }
        }
        Assert.True(told > 0 && calm > 0);
    }

    // ---- 任務 ----

    [Fact]
    public void 有人託事_追問_拒絕兩次不同_答應後別人也知道_做完挑報酬_下次提到上次()
    {
        static bool Wolves(Quest o) => o is { Kind: QuestKind.Slay, Target: "Wolf", Need: 2 };
        var g = With(x => x.OfferQuest(Wolves) != null);
        var giver = g.GiverOf(g.OfferQuest(Wolves)!)!;
        var name = giver.GetPart<Person>()!.Name;
        var c = Choose(new Conversation(g, giver), You("you.help"));
        Assert.Contains("跑進來", c.Text);
        Choose(c, You("you.harm"));
        Assert.False(Has(c, You("you.harm")));
        var no = Choose(c, You("you.refuse")).Text;
        Assert.NotEqual(no, Choose(Choose(c, You("you.help")), You("you.refuse")).Text);
        Assert.Null(g.CurrentQuest);
        Choose(Choose(c, You("you.help")), You("you.accept"));
        var q = g.CurrentQuest!;
        Assert.True(Has(c, You("you.progress")));
        Assert.True(Has(new Conversation(g, Folk(g).First(o => o.Blueprint == "Villager" && o != giver)), You("you.promised", ("giver", name))));
        var before = Choose(c, You("you.progress")).Text;
        q.Progress = 1;
        Assert.NotEqual(before, Choose(new Conversation(g, giver), You("you.progress")).Text);
        q.Progress = q.Need;
        c = new Conversation(g, giver);
        var done = c.Options.First();
        Assert.Equal(TalkAct.Reward, done.Act);
        done.Do();
        Assert.Same(q, c.Finishing);
        g.TurnInQuest(c.Finishing!);
        c.Rewarded();
        // 同一個人再有事時記得上次
        var next = g.OffersHere[0];
        (next.GiverId, next.Giver, next.Before) = (q.GiverId, q.Giver, 0);
        Assert.Contains("上次" + q.TargetName, Choose(new Conversation(g, giver), You("you.help")).Text);
    }

    [Fact]
    public void 找東西的任務問得出為什麼重要()
    {
        var g = With(x => x.OfferQuest(o => o.Kind == QuestKind.Fetch) != null);
        var q = g.OfferQuest(o => o.Kind == QuestKind.Fetch)!;
        var c = Choose(new Conversation(g, g.GiverOf(q)!), You("you.help"));
        Assert.Contains(q.TargetName, c.Text);
        Assert.Equal(Speech.Raw($"matter.{q.TargetName}").Single(), Choose(c, You("you.matter")).Text);
    }

    // ---- 說笑、稱讚（G1） ----

    [Fact]
    public void 見過面才有說笑與稱讚_照脾氣回話_不影響好感()
    {
        var g = new GameState(3);
        var o = Plain(g);
        var me = o.GetPart<Person>()!;
        Assert.False(me.Met);
        var first = new Conversation(g, o);
        Assert.True(me.Met);
        Assert.False(Has(first, You("you.joke")));
        Assert.False(Has(first, You("you.compliment")));
        var faction = o.GetPart<Brain>()!.Faction;
        var before = g.ReputationWith(faction);
        var jokes = new HashSet<string>();
        var compliments = new HashSet<string>();
        foreach (var t in Enum.GetValues<Temper>())
        {
            me.Temper = t;
            var second = new Conversation(g, o);
            Assert.True(Has(second, You("you.joke")));
            Assert.True(Has(second, You("you.compliment")));
            jokes.Add(Choose(second, You("you.joke")).Text);
            compliments.Add(Choose(new Conversation(g, o), You("you.compliment")).Text);
        }
        Assert.Equal(Speech.Raw("joke").ToHashSet(), jokes);
        Assert.Equal(Speech.Raw("compliment").ToHashSet(), compliments);
        Assert.Equal(before, g.ReputationWith(faction));
    }

    // ---- 問路、遺跡 ----

    [Fact]
    public void 問別的村子_再問是不是同一國()
    {
        var g = new GameState(3);
        var c = Choose(new Conversation(g, Knows(g, "you.village")), You("you.village"));
        var v = g.KnownVillages.Single().Split('.').Select(int.Parse).ToArray();
        Assert.Contains($"往{GameState.Compass(v[0] - g.Zone.WX, v[1] - g.Zone.WY)}走", c.Text);
        var (here, there) = (g.World.NationAt(g.Zone.WX, g.Zone.WY), g.World.NationAt(v[0], v[1]));
        Choose(c, You("you.nation", ("nation", here.Name)));
        Assert.Contains(there.Name, c.Text);
        Assert.Equal(here.Id == there.Id, c.Text.StartsWith("是啊"));
    }

    [Fact]
    public void 遺跡先說在哪_追問才講往事並記進日誌()
    {
        var g = new GameState(2);
        var c = Choose(new Conversation(g, Knows(g, "you.ruin")), You("you.ruin"));
        var ruin = g.World.Ruins.All.Single(r => g.KnownRuins.Contains(r.Id));
        Assert.Contains(ruin.Name, c.Text);
        Assert.Empty(g.KnownFacts);
        Choose(c, You("you.past"));
        Assert.Contains(ruin.Facts.Single(f => g.KnownFacts.Contains(f.Id)).Told, c.Text);
        Assert.DoesNotMatch(@"\d+ 年，", c.Text);
    }

    // ---- 傳聞 ----

    private static Deed Did(GameState g, int away, int turn = 0) => new() { Kind = DeedKind.Lair, WX = g.Zone.WX + away, WY = g.Zone.WY, Turn = turn, Foe = "狗頭人" };

    [Fact]
    public void 傳聞照走路的速度傳_太遠傳不到_一次最多兩件_新的在前()
    {
        var g = new GameState(4);
        var me = Plain(g).GetPart<Person>()!;
        Assert.DoesNotContain(Folk(g), o => Has(new Conversation(g, o), You("you.news")));
        g.Deeds.Add(Did(g, 3, (int)g.Actions.Turns));
        Assert.Empty(g.NewsFor(me));
        g.Actions.Segments += 3L * GameState.NewsTurnsPerZone * ActionManager.SegmentsPerTurn;
        Assert.Single(g.NewsFor(me));
        g.Deeds.Add(Did(g, GameState.NewsZones + 1, -100000));
        Assert.Single(g.NewsFor(me));
        g.Deeds.Add(Did(g, 1, -100000));
        g.Deeds.Add(Did(g, 2, -100000));
        var news = g.NewsFor(me);
        Assert.Equal(new[] { g.Deeds[3], g.Deeds[2] }, news.Select(n => n.Deed));
        Assert.Equal("seen", news[1].How);
        Assert.Equal(news, g.NewsFor(me));
    }

    [Fact]
    public void 聽來的約兩成說錯_承認是自己照脾氣反應()
    {
        var g = new GameState(4);
        var o = Plain(g);
        var me = o.GetPart<Person>()!;
        g.Deeds.Add(Did(g, 4, -100000));
        var wrong = 0;
        for (var i = 0; i < 1000; i++)
        {
            me.Voice = i;
            if (g.NewsFor(me).Single().How == "wrong") wrong++;
        }
        Assert.InRange(wrong, 140, 260);
        // 讓他剛好是聽得到消息的那一個
        me.Voice = 3;
        var said = new HashSet<string>();
        foreach (var t in Enum.GetValues<Temper>())
        {
            me.Temper = t;
            said.Add(Choose(Choose(new Conversation(g, o), You("you.news")), You("you.me")).Text);
        }
        Assert.Equal(3, said.Count);
    }

    [Fact]
    public void 清掉據點與打倒大傢伙記成一件事_做完任務也是_遺物只記一次()
    {
        var g = new GameState(1);
        var lair = g.World.Lairs.All.First(l => !l.Solitary);
        for (var z = Zone.SurfaceZ; z <= lair.Bottom; z++) g.World.GetZone(lair.WX, lair.WY, z);
        var theirs = g.World.Zones.Values.SelectMany(z => z.Creatures.Where(o => o.Tags.GetValueOrDefault(LairBuilder.Tag) == lair.Id)).ToList();
        foreach (var o in theirs.Skip(1)) Damage.Deal(o, 10000, g.Player);
        Assert.Empty(g.Deeds);
        Damage.Deal(theirs[0], 10000, g.Player);
        var deed = Assert.Single(g.Deeds);
        Assert.Equal((DeedKind.Lair, lair.WX, lair.WY, GameObjectFactory.NameOf(lair.Owner)), (deed.Kind, deed.WX, deed.WY, deed.Foe));
        Assert.True(g.ClearedByMe(lair));

        void Take(GameObject item)
        {
            g.Zone.Drop(item, g.Player.X, g.Player.Y);
            g.PickUp(item);
        }
        var ruin = g.World.Ruins.All.First();
        Take(Relics.Create(ruin, new Random(1)));
        Take(Relics.Create(ruin, new Random(1)));
        Assert.Equal(ruin.RelicName, Assert.Single(g.Deeds, d => d.Kind == DeedKind.Relic).Thing);

        var q = TestData.AnyQuest(g);
        g.AcceptQuest(q);
        q.Progress = q.Need;
        g.TurnInQuest(q);
        Assert.Contains(g.Deeds, d => d.Kind.ToString() == q.Kind.ToString());
    }

    // ---- 道別、存檔 ----

    [Fact]
    public void 混血的人說得出兩族_晚上與重傷的招呼不一樣()
    {
        var g = new GameState(5);
        var o = Plain(g);
        var s = o.GetPart<Species>()!;
        (s.Race, s.Race2) = ("Elf", "Human");
        Assert.Contains("精靈", Choose(new Conversation(g, o), You("you.from")).Text);
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = g.Player.GetStat(Stats.Hitpoints)!.BaseValue - 2;
        Assert.StartsWith(Speech.Raw("greet.hurt").Single(), new Conversation(g, o).Text);
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g.Actions.Segments += 800L * ActionManager.SegmentsPerTurn;
        Assert.False(g.Now.IsDay);
        var night = new Conversation(g, o);
        Assert.Equal(Speech.Raw("greet.night").Single(), night.Text);
        Assert.Equal(TalkAct.Leave, night.Options[^1].Act);
        night.Options[^1].Do();
        Assert.Equal(Speech.Raw("leave.night").Single(), night.Text);
    }

    [Fact]
    public void 存檔讀回來_名字脾氣見過沒有與做過的事都在()
    {
        var g = new GameState(6);
        _ = new Conversation(g, Plain(g));
        g.Deeds.Add(Did(g, 2, 5));
        var path = Path.Combine(Path.GetTempPath(), $"fe-talk-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            string Sheet(GameObject o) => o.GetPart<Person>() is { } p ? $"{p.Name} {p.Temper} {p.Voice} {p.Met} {p.Chats} {p.Refused}" : "";
            Assert.Equal(Folk(g).Select(Sheet), Folk(back).Select(Sheet));
            Assert.Equal((DeedKind.Lair, g.Zone.WX + 2, 5, "狗頭人"), back.Deeds.Select(d => (d.Kind, d.WX, d.Turn, d.Foe)).Single());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 沒有名字的人說話時當場取一個()
    {
        var g = new GameState(1);
        var o = ConditionTests.Put(g, "Villager", 1, 0, hostile: false);
        Assert.False(o.HasPart<Person>());
        Assert.Equal("村民", o.Name);
        var talk = new Conversation(g, o);
        Assert.Equal(o.GetPart<Person>()!.Name, talk.Title);
        Assert.Equal(talk.Title, o.Name);
    }
}
