using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 誰託哪一種事（GameState.Givers）：照 PLAN 的表、最多兩件、不同人不同種、問得到是誰、人死了還能回報
public class GiverTests
{
    public GiverTests() => TestData.Load();

    private static string Say(string id, params (string, string)[] with) => Speech.Say(id, null, with);

    private static Conversation Pick(Conversation c, string id, params (string, string)[] with) => ErrandTests.Pick(c, id, with);

    // 表上這一種可以由誰開口（藍圖名）；has 是這個村子有哪些人
    private static string[] Allowed(GameState g, Quest q, HashSet<string> has)
    {
        string[] Or(string keeper) => new[] { has.Contains(keeper) ? keeper : "Villager" };
        return q.Word switch
        {
            "scout" or "great" => new[] { "VillageElder" },
            "site" => new[] { "VillageElder", "Villager" },
            "parcel" => new[] { "Villager", "Blacksmith", "Carpenter", "Tanner" },
            "goods" => Or(VillageTrades.SellerOf(g.World, g.Zone.WX, g.Zone.WY, q.Item)),
            "gather" => Or(GameState.IsOre(q.Item) ? "Blacksmith" : "Apothecary"),
            _ => new[] { "Villager" },
        };
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 照表由碰到事情的人開口_同時最多兩件_不同人不同種()
    {
        var seen = new Dictionary<string, HashSet<string>>();
        for (var seed = 1; seed <= 3; seed++)
        {
            var g = new GameState(seed);
            g.Player.GetStat(Stats.Level)!.BaseValue = 30;
            foreach (var v in g.World.Villages.ToList())
            {
                g.GoTo(v.x, v.y);
                var has = g.Zone.Creatures.Where(o => o.HasPart<Talker>()).Select(o => o.Blueprint).ToHashSet();
                for (var i = 0; i < 4; i++)
                {
                    var offers = g.OffersHere;
                    Assert.InRange(offers.Count, 1, GameState.MostMatters);
                    Assert.Equal(offers.Count, offers.Select(q => q.GiverId).Distinct().Count());
                    Assert.Equal(offers.Count, offers.Select(q => q.Word is "slay" or "scout" or "fetch" ? "intruder" : q.Word).Distinct().Count());
                    foreach (var q in offers)
                    {
                        var who = g.GiverOf(q)!;
                        Assert.Contains(who.Blueprint, Allowed(g, q, has));
                        Assert.Same(g.Zone, who.Zone);
                        Assert.Equal(q.Giver, Person.Of(who).Name);
                        Assert.Contains(q.Giver, q.Text);
                        // 每一種身分說的話都代得完
                        var c = Pick(new Conversation(g, who), "you.help");
                        Assert.Contains(q.Word switch { "letter" => q.Receiver, "slay" or "scout" => q.Place, _ => q.TargetName }, c.Text);
                        if (!seen.TryGetValue(q.Word, out var kinds)) seen[q.Word] = kinds = new();
                        kinds.Add(who.Blueprint);
                    }
                    g.Quests.Add(new Quest { GiverZone = g.Zone.Id, TurnedIn = true });
                    g.Offers.Clear();
                }
            }
        }
        Assert.Equal(new[] { "fetch", "gather", "goods", "great", "letter", "parcel", "scout", "site", "slay" }, seen.Keys.Order());
        // 有專門的人就找他，沒有就由村民頂替
        Assert.Contains("Apothecary", seen["gather"]);
        Assert.Contains("Blacksmith", seen["gather"]);
        Assert.Contains("Villager", seen["gather"]);
        Assert.Contains("Villager", seen["goods"]);
        Assert.True(seen["goods"].Count > 1);
        Assert.Contains(seen["parcel"], b => b != "Villager");
    }

    // 走得到、白天說得到話
    [Fact]
    public void 託事的人走得到_說得到話()
    {
        var g = new GameState(2);
        g.UseLight = false;
        foreach (var v in g.World.Villages.Take(10).ToList())
        {
            g.GoTo(v.x, v.y);
            for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) g.Zone.Seen[x, y] = true;
            foreach (var who in g.OffersHere.Select(q => g.GiverOf(q)!))
            {
                Assert.True(g.CanTalk(who, out var why), why);
                Assert.True(Math.Max(Math.Abs(who.X - g.Player.X), Math.Abs(who.Y - g.Player.Y)) <= 1 || Pathfinder.FirstStep(g.Zone, g.Player, who.X, who.Y) != null, $"{v} 的 {who.Name}");
            }
        }
    }

    [Fact]
    public void 接下一件_另一件還在_都接了就不再有_讀檔與睡一晚都是同一個人()
    {
        var g = new GameState(1);
        TestData.NeverThirsty(g);
        var offers = g.OffersHere;
        Assert.Equal(2, offers.Count);
        var before = offers.Select(q => (q.Word, q.GiverId, q.Giver, q.Text)).ToList();
        g.Actions.Segments += Calendar.TurnsPerDay * (long)ActionManager.SegmentsPerTurn;
        g.Wait();
        Assert.Equal(before, g.OffersHere.Select(q => (q.Word, q.GiverId, q.Giver, q.Text)));
        var back = ConditionTests.Reload(g);
        Assert.Equal(before, back.OffersHere.Select(q => (q.Word, q.GiverId, q.Giver, q.Text)));

        g.AcceptQuest(g.OffersHere[0]);
        Assert.Equal(before[1].GiverId, Assert.Single(g.OffersHere).GiverId);
        g.AcceptQuest(g.OffersHere[0]);
        Assert.Empty(g.OffersHere);
        Assert.Equal(new[] { 1, 2 }, g.Quests.Select(q => q.Id));
        back = ConditionTests.Reload(g);
        Assert.Empty(back.OffersHere);
        // 各找各的人
        foreach (var q in back.Quests)
        {
            Assert.Equal(q, Assert.Single(back.MattersOf(back.GiverOf(q)!)));
            Assert.True(ErrandTests.Has(new Conversation(back, back.GiverOf(q)!), "you.progress") || q.Ready);
        }
    }

    [Fact]
    public void 問別人講得出誰需要幫忙_在哪一邊_不講自己的()
    {
        var g = new GameState(1);
        var offers = g.OffersHere;
        var givers = offers.Select(q => g.GiverOf(q)!).ToList();
        foreach (var who in g.Zone.Creatures.Where(o => o.HasPart<Talker>()).ToList())
        {
            var text = Pick(new Conversation(g, who), "you.need").Text;
            foreach (var giver in givers)
            {
                var name = Person.Of(giver).Name;
                if (giver == who) { Assert.DoesNotContain(name, text); continue; }
                Assert.Contains(name, text);
                Assert.Contains(GameState.Compass(giver.X - who.X, giver.Y - who.Y) + "邊", text);
            }
            Assert.Equal(givers.Contains(who) || who.Blueprint == "VillageElder", ErrandTests.Has(new Conversation(g, who), "you.help"));
        }
        // 郊外的人也講得出來；野外的不列
        var (hx, hy) = (g.Zone.WX, g.Zone.WY);
        var there = new[] { (0, 1), (1, 0), (0, -1), (-1, 0), (1, 1), (-1, -1) }.Select(d => g.World.GetZone(hx + d.Item1, hy + d.Item2, Zone.SurfaceZ))
            .First(z => g.World.HomeOf(z.WX, z.WY) == null && z.Creatures.Any(o => o.HasPart<Talker>()));
        g.GoTo(there.WX, there.WY);
        var folk = there.Creatures.First(o => o.HasPart<Talker>());
        var outside = Pick(new Conversation(g, folk), "you.need").Text;
        Assert.Contains(offers[0].Giver, outside);
        Assert.Equal(offers, g.OffersHere);
        Assert.Contains(GameState.Compass(hx - there.WX, hy - there.WY) is var dir && dir.Length == 1 ? "邊" : dir, outside);
    }

    [Fact]
    public void 重要地點寫得出誰有事_託了你的也寫()
    {
        var g = new GameState(1);
        var q = g.OffersHere[0];
        var who = g.GiverOf(q)!;
        Assert.Equal("有事找人幫忙", g.MatterText(who));
        g.AcceptQuest(q);
        Assert.Equal($"託了你「{q.Title}」", g.MatterText(who));
        Assert.Equal("", g.MatterText(g.Zone.Creatures.First(o => o.HasPart<Talker>() && g.OffersHere.All(o2 => o2.GiverId != o.Id) && o != who)));
    }

    // 有事要託、或託了你還沒結束的人不能邀入隊；結束了就可以
    [Fact]
    public void 有事的人不能邀入隊()
    {
        var (g, q) = ErrandTests.Offered(QuestKind.Letter);
        var who = g.GiverOf(q)!;
        Assert.False(g.CanAskToJoin(who));
        g.AcceptQuest(q);
        Assert.False(g.CanAskToJoin(who));
        g.GiveUp(q);
        if (g.OfferOf(who) == null) Assert.True(g.CanAskToJoin(who));
        Assert.True(g.CanAskToJoin(g.Zone.Creatures.First(o => o.Blueprint == "Villager" && g.OffersHere.All(p => p.GiverId != o.Id))));
    }

    // 託的人死了：向村長回報、問進度、放棄；村長也不在就誰都行
    [Theory]
    [InlineData(QuestKind.Slay)]
    [InlineData(QuestKind.Gather)]
    [InlineData(QuestKind.Letter)]
    [Trait("Speed", "Slow")]
    public void 託的人不在了_改找村長(QuestKind kind)
    {
        var (g, q) = ErrandTests.Offered(kind, q => q.Word != "scout" && q.SiteId == "");
        var giver = g.GiverOf(q)!;
        g.AcceptQuest(q);
        var elder = ErrandTests.Elder(g);
        Assert.Empty(g.MattersOf(elder));
        Damage.Deal(giver, 1000);
        Assert.True(giver.IsDead);
        g = ConditionTests.Reload(g);
        q = g.Quests.Single();
        elder = ErrandTests.Elder(g);
        Assert.Null(g.GiverOf(q));
        Assert.Same(q, Assert.Single(g.MattersOf(elder)));
        var talk = Pick(new Conversation(g, elder), "you.progress.for", ("giver", q.Giver));
        Assert.Contains(q.Giver, talk.Text);
        Assert.DoesNotContain(g.Zone.Creatures.Where(o => o != elder && o.HasPart<Talker>()), o => g.MattersOf(o).Count > 0);
        if (kind == QuestKind.Slay)
        {
            q.Progress = q.Need;
            talk = Pick(new Conversation(g, elder), "you.done.slay", ("foe", q.TargetName));
            Assert.Equal(Say("done.for", ("giver", q.Giver)), talk.Text);
            Assert.NotEqual("", g.TurnInQuest(q));
        }
        else
        {
            g.Zone.Remove(elder);
            var anyone = g.Zone.Creatures.First(o => o.HasPart<Talker>());
            Assert.Same(q, Assert.Single(g.MattersOf(anyone)));
            Pick(Pick(new Conversation(g, anyone), "you.giveup.for", ("giver", q.Giver)), "you.giveup.yes");
            Assert.Equal(Quest.Dropped, q.Outcome);
        }
    }

    // 還沒接，開口的人就死了：換成別人的事，不會有沒主的
    [Fact]
    public void 開口的人死了_那件事就換掉()
    {
        var g = new GameState(1);
        var first = g.OffersHere[0];
        Damage.Deal(g.GiverOf(first)!, 1000);
        Assert.DoesNotContain(first, g.OffersHere);
        Assert.All(g.OffersHere, q => Assert.NotNull(g.GiverOf(q)));
    }

    // 傳聞講的是託的那個人；他自己不會講
    [Fact]
    public void 同村的傳聞講託的那個人()
    {
        var (g, q) = ErrandTests.Offered(QuestKind.Slay, q => q.Word == "slay");
        var giver = g.GiverOf(q)!;
        g.AcceptQuest(q);
        q.Progress = q.Need;
        g.TurnInQuest(q);
        g.Actions.Segments += 200L * ActionManager.SegmentsPerTurn;
        Assert.Equal(q.Giver, g.Deeds.Last(d => d.Kind == DeedKind.Slay).Who);
        Assert.DoesNotContain(g.NewsFor(Person.Of(giver)), n => n.Deed.Kind == DeedKind.Slay);
        var teller = g.Zone.Creatures.First(o => o != giver && o.Blueprint == "Villager" && ErrandTests.Has(new Conversation(g, o), "you.news"));
        Assert.Contains(q.Giver, Pick(new Conversation(g, teller), "you.news").Text);
    }

    // 第 51 版以前只有村長託的找地點，沒有記是誰：讀進來算村長的；接下的也還是找村長
    [Fact]
    public void 舊存檔的事都算村長託的()
    {
        var (g, q) = ErrandTests.Offered(QuestKind.Site);
        var path = Path.Combine(Path.GetTempPath(), $"fe-givers-{Guid.NewGuid():N}.json");
        try
        {
            GameState Old(bool taken)
            {
                SaveGame.Save(g, path);
                var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                root["FormatVersion"] = 51;
                var offers = root["Offers"]!.AsArray().Where(o => (int)o!["Kind"]! == (int)QuestKind.Site).Take(1).Select(o => o!.DeepClone()).ToArray();
                foreach (var o in offers.Concat(root["Quests"]!.AsArray())) foreach (var name in new[] { "GiverId", "Giver" }) o!.AsObject().Remove(name);
                root.Remove("Offers");
                root["SiteOffers"] = new JsonArray(taken ? Array.Empty<JsonNode>() : offers);
                File.WriteAllText(path, root.ToJsonString());
                return SaveGame.Load(path)!;
            }
            var back = Old(taken: false);
            var again = back.OfferQuest(o => o.Kind == QuestKind.Site)!;
            Assert.Equal(q.SiteId, again.SiteId);
            Assert.Same(ErrandTests.Elder(back), back.GiverOf(again));
            g.AcceptQuest(q);
            back = Old(taken: true);
            Assert.Contains(back.Quests.Single(), back.MattersOf(ErrandTests.Elder(back)));
            Assert.True(ErrandTests.Has(new Conversation(back, ErrandTests.Elder(back)), "you.progress") || back.Quests[0].Ready);
        }
        finally { File.Delete(path); }
    }
}
