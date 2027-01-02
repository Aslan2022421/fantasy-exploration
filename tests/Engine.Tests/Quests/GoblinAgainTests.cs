using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 會接續的委託：巢穴沒清掉，隔 30 天哥布林又來了（GameState.Followups、IntruderQuest.Follow）
public class GoblinAgainTests
{
    public GoblinAgainTests() => TestData.Load();

    private static bool IsTheft(Quest q) => q.Kind == QuestKind.Fetch;
    private static bool IsGoblins(Quest q) => IsTheft(q) || q.Story == Quest.Scouting;

    // 有人託這種事的村子，附近只有這一個哥布林巢穴也沒關係；Offers 已經清掉
    private static (GameState g, Quest q) Offered(bool theft)
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.Where(v => g.World.Lairs.All.Any(l => l.Owner == "Goblin" && Math.Max(Math.Abs(l.WX - v.x), Math.Abs(l.WY - v.y)) <= 4)).ToList())
            {
                g.GoTo(v.x, v.y);
                if (g.OfferQuest(q => IsGoblins(q) && IsTheft(q) == theft) is { } q) return (g, q);
            }
        }
        throw new InvalidOperationException("找不到託這種事的村子");
    }

    internal static void Days(GameState g, int days) => g.Actions.Segments += days * Calendar.TurnsPerDay * (long)ActionManager.SegmentsPerTurn;

    // 接下、做完、別的事都收掉
    internal static void Finish(GameState g, Quest q)
    {
        g.AcceptQuest(q);
        var home = g.Zone;
        Assert.True(g.TestFinishQuest(q));
        Assert.Same(home, g.Zone);
        g.Offers.RemoveAll(o => o.Declined == 0);
    }

    private static Conversation Pick(Conversation c, string id, params (string, string)[] with) => ErrandTests.Pick(c, id, with);

    private static void ClearNests(GameState g)
    {
        foreach (var l in g.World.Lairs.All.Where(l => l.Owner == "Goblin" && Math.Max(Math.Abs(l.WX - g.Zone.WX), Math.Abs(l.WY - g.Zone.WY)) <= 4))
        {
            for (var z = Zone.SurfaceZ; z <= l.Bottom; z++)
            {
                var level = g.World.GetZone(l.WX, l.WY, z);
                foreach (var o in level.Creatures.Where(o => o.Tags.GetValueOrDefault(LairBuilder.Tag) == l.Id).ToList()) level.Remove(o);
            }
            Assert.True(g.IsCleared(l));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 三段走到底_每段都提上一件_再來就是平常的(bool theft)
    {
        var (g, first) = Offered(theft);
        g.AcceptQuest(first);
        Assert.True(g.TestFinishQuest(first));
        g.Offers.Clear();
        var before = first;
        for (var step = 2; step <= GameState.MostInChain; step++)
        {
            Days(g, GameState.IntruderDays - 1);
            Assert.DoesNotContain(g.OffersHere, IsGoblins);
            g.Offers.Clear();
            Days(g, 1);
            var q = g.OffersHere.Single(IsGoblins);
            Assert.Equal((before.Id, theft), (q.Before, IsTheft(q)));
            Assert.Contains($"上一件是「{before.Title}」", q.Text);
            if (theft) Assert.DoesNotContain(q.TargetName, g.Quests.Where(IsTheft).Select(o => o.TargetName));
            // 讀檔後還是同一件
            g = ConditionTests.Reload(g);
            q = g.OffersHere.Single(IsGoblins);
            var talk = Pick(new Conversation(g, g.GiverOf(q)!), "you.help");
            Assert.Matches("又|這次輪到", talk.Text);
            Assert.DoesNotContain("多虧你了", talk.Text);
            if (theft && q.GiverId != before.GiverId) Assert.StartsWith($"上次是{before.Giver}家", talk.Text);
            Pick(talk, "you.again");
            Assert.Contains("邊那個洞", talk.Text);
            Pick(talk, "you.accept");
            Assert.Contains(q, g.Quests);
            g = ConditionTests.Reload(g);
            q = g.Quests.Last();
            Assert.True(g.TestMakeReady(q));
            var (you, done) = theft ? ("you.done.fetch", "done.fetch.again") : ("you.done.scout", "done.scout.again");
            Assert.Equal(Speech.Raw(done).Single(), Pick(new Conversation(g, g.GiverOf(q)!), you, ("foe", q.TargetName)).Text);
            Assert.NotEqual("", g.TurnInQuest(q));
            Assert.Equal("again", g.Deeds.Last().Tale);
            g.Offers.Clear();
            before = q;
        }
        // 第三段之後不再接，再來的是平常抽到的
        Days(g, GameState.IntruderDays);
        Assert.All(g.OffersHere, o => Assert.Equal(0, o.Before));
    }

    [Fact]
    public void 巢穴清掉就不再來_手上那一件照樣回報()
    {
        var (g, first) = Offered(theft: false);
        Finish(g, first);
        Days(g, GameState.IntruderDays);
        var q = g.OffersHere.Single(IsGoblins);
        g.AcceptQuest(q);
        ClearNests(g);
        Assert.True(g.TestMakeReady(q));
        // 洞清掉了，用平常那一句
        Assert.Equal(Speech.Raw("done.scout").Single(), Pick(new Conversation(g, g.GiverOf(q)!), "you.done.scout", ("foe", q.TargetName)).Text);
        g.TurnInQuest(q);
        g.Offers.Clear();
        Days(g, GameState.IntruderDays);
        Assert.DoesNotContain(g.OffersHere, IsGoblins);
    }

    [Fact]
    public void 拒絕就到此為止_不扣聲望_不占名額_讀檔也一樣()
    {
        var (g, first) = Offered(theft: true);
        Finish(g, first);
        Days(g, GameState.IntruderDays);
        var q = g.OffersHere.Single(IsGoblins);
        var reputation = g.ReputationWith(Factions.OfVillage(g.Zone.WX, g.Zone.WY));
        var talk = Pick(Pick(new Conversation(g, g.GiverOf(q)!), "you.help"), "you.refuse");
        Assert.Equal(Speech.Raw("refuse.again").Single(), talk.Text);
        Assert.Equal(reputation, g.ReputationWith(Factions.OfVillage(g.Zone.WX, g.Zone.WY)));
        for (var i = 0; i < 2; i++)
        {
            Assert.DoesNotContain(g.OffersHere, IsGoblins);
            g = ConditionTests.Reload(g);
        }
        // 隔了三十天才有平常的，也不接著上次那一條
        Days(g, GameState.IntruderDays);
        g.Offers.RemoveAll(o => o.Declined == 0);
        Assert.DoesNotContain(g.OffersHere, o => o.Before == first.Id);
    }

    [Theory]
    [InlineData("死了")]
    [InlineData("翻臉")]
    public void 還沒接以前開口的人沒了_就取消(string how)
    {
        var (g, first) = Offered(theft: true);
        Finish(g, first);
        Days(g, GameState.IntruderDays);
        var q = g.OffersHere.Single(IsGoblins);
        if (how == "死了") Damage.Deal(g.GiverOf(q)!, 1000);
        else HostileGiverTests.Anger(g, g.GiverOf(q)!);
        Assert.DoesNotContain(g.OffersHere, IsGoblins);
        Assert.True(q.Declined > 0);
    }

    [Fact]
    public void 首領代收的不接下去()
    {
        var (g, first) = Offered(theft: true);
        g.AcceptQuest(first);
        Damage.Deal(g.GiverOf(first)!, 1000);
        Assert.True(g.TestFinishQuest(first));
        Assert.True(first.StoodIn);
        g.Offers.Clear();
        Days(g, GameState.IntruderDays);
        Assert.All(g.OffersHere, o => Assert.Equal(0, o.Before));
    }

    // 名額滿了就等，空出來就是它；同時最多兩件，不會變第三件
    [Fact]
    public void 名額滿了就等_不會消失()
    {
        var (g, first) = Offered(theft: false);
        g.AcceptQuest(first);
        Assert.True(g.TestFinishQuest(first));
        g.Offers.Clear();
        var others = g.OffersHere;
        Assert.Equal(GameState.MostMatters, others.Count);
        Days(g, GameState.IntruderDays * 2);
        Assert.Equal(others, g.OffersHere);
        g.AcceptQuest(others[0]);
        Assert.Single(g.OffersHere);
        Assert.True(g.TestFinishQuest(others[0]));
        var here = g.OffersHere;
        Assert.Equal(GameState.MostMatters, here.Count);
        Assert.Contains(here, o => o.Before == first.Id && IsGoblins(o));
    }

    [Fact]
    public void 傳聞講又來了一次_別村的也講得出來()
    {
        var (g, first) = Offered(theft: false);
        Finish(g, first);
        Days(g, GameState.IntruderDays);
        Finish(g, g.OffersHere.Single(IsGoblins));
        g.Deeds.RemoveAll(d => d.Tale == "");
        Days(g, 2);
        var teller = g.Zone.Creatures.First(o => o.Blueprint == "Villager" && ErrandTests.Has(new Conversation(g, o), "you.news"));
        var talk = Pick(new Conversation(g, teller), "you.news");
        Assert.StartsWith(Speech.Raw("news.again.seen").Single(), talk.Text);
        // 照舊接感想，也可以說就是我
        Assert.Contains(Speech.Say("news.tail", Person.Of(teller)), talk.Text);
        Assert.True(ErrandTests.Has(talk, "you.me"));
        Assert.Contains("又鬧哥布林了", Speech.Raw("news.again.heard").Single());
    }
}
