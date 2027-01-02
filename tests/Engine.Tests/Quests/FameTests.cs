using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 會接續的委託：慕名來託（GameState.LinkFame）。同村另一個人本來就有事，開口先提你做完的那一件
public class FameTests
{
    public FameTests() => TestData.Load();

    private static Conversation Pick(Conversation c, string id, params (string, string)[] with) => ErrandTests.Pick(c, id, with);

    // 做完第一件，不離開聚落
    private static (GameState g, Quest first) Done(QuestKind kind = QuestKind.Letter)
    {
        var (g, q) = ErrandTests.Offered(kind);
        g.AcceptQuest(q);
        Assert.True(g.TestFinishQuest(q));
        return (g, q);
    }

    private static string Opening(GameState g, Quest q, string name, string did) => Speech.Say("fame", Person.Of(g.GiverOf(q)!), ("name", name), ("did", did));

    [Fact]
    public void 三段走到底_開口先提上一件_再接原本的事()
    {
        var (g, before) = Done();
        for (var step = 2; step <= GameState.MostInChain; step++)
        {
            g = ConditionTests.Reload(g);
            var q = g.OffersHere.Single(o => o.Before == before.Id);
            Assert.NotEqual(before.GiverId, q.GiverId);
            Assert.Contains($"上一件是「{before.Title}」", q.Text);
            var talk = Pick(new Conversation(g, g.GiverOf(q)!), "you.help");
            if (step == 2) Assert.StartsWith(Opening(g, q, before.Giver, "送信"), talk.Text);
            else Assert.Contains(before.Giver, talk.Text);
            Assert.DoesNotContain("多虧你了", talk.Text);
            Pick(talk, "you.accept");
            Assert.True(g.TestFinishQuest(q));
            Assert.Equal("fame", g.Deeds.Last(d => d.Who == q.Giver).Tale);
            before = q;
        }
        Assert.DoesNotContain(g.OffersHere, o => o.Before == before.Id);
    }

    // 拒絕的拿掉、換別的事，不再提同一件；讀檔也一樣
    [Fact]
    public void 拒絕就到此為止()
    {
        var (g, first) = Done();
        var q = g.OffersHere.Single(o => o.Before == first.Id);
        var reputation = g.ReputationWith(Factions.OfVillage(g.Zone.WX, g.Zone.WY));
        Pick(Pick(new Conversation(g, g.GiverOf(q)!), "you.help"), "you.refuse");
        Assert.Equal(reputation, g.ReputationWith(Factions.OfVillage(g.Zone.WX, g.Zone.WY)));
        for (var i = 0; i < 2; i++)
        {
            Assert.DoesNotContain(g.OffersHere, o => o.Before == first.Id || o.Word == q.Word);
            Assert.InRange(g.OffersHere.Count, 0, GameState.MostMatters);
            g = ConditionTests.Reload(g);
        }
    }

    // 提的那個人死了、或東西是別人代收的，就不提
    [Theory]
    [InlineData("託的人死了")]
    [InlineData("別人代收")]
    [InlineData("放棄")]
    public void 沒有人可以提的就不接(string how)
    {
        var (g, q) = ErrandTests.Offered(QuestKind.Letter);
        g.AcceptQuest(q);
        if (how == "放棄") g.GiveUp(q);
        else
        {
            var to = ErrandTests.At(q.Target);
            if (how == "別人代收") Damage.Deal(g.World.GetZone(to.x, to.y, Zone.SurfaceZ).Creatures.Single(o => o.Id == q.ReceiverId), 1000);
            else Damage.Deal(g.GiverOf(q)!, 1000);
            Assert.True(g.TestFinishQuest(q));
        }
        Assert.NotEmpty(g.OffersHere);
        Assert.All(g.OffersHere, o => Assert.Equal(0, o.Before));
    }

    // 開口的人還沒接就死了：換別人的事，照樣提得到
    [Fact]
    public void 還沒接以前那個人死了_換下一個人提()
    {
        var (g, first) = Done();
        var q = g.OffersHere.Single(o => o.Before == first.Id);
        Damage.Deal(g.GiverOf(q)!, 1000);
        Assert.DoesNotContain(q, g.OffersHere);
        Assert.Single(g.OffersHere, o => o.Before == first.Id);
    }

    // 收件的聚落也記得：別人開口提收件人，收件人自己講「上次多虧你」，傳聞也講他
    [Fact]
    public void 收件的聚落也記得你來過()
    {
        var (g, first) = Done();
        ErrandTests.Go(g, first.Target);
        var offers = g.OffersHere;
        var other = offers.First(o => o.Before == first.Id);
        Assert.StartsWith(Opening(g, other, first.Receiver, "送信"), Pick(new Conversation(g, g.GiverOf(other)!), "you.help").Text);
        g.Offers.Clear();
        var own = new Quest { Kind = QuestKind.Letter, GiverZone = g.Zone.Id, GiverId = first.ReceiverId, Giver = first.Receiver, Receiver = "某某", TargetName = "送信", Target = first.GiverZone };
        g.Offers.Add(own);
        Assert.StartsWith(Speech.Say("quest.again", null, ("thing", first.TargetName)), Pick(new Conversation(g, g.GiverOf(own)!), "you.help").Text);
        Assert.Equal(0, own.Before);
        GoblinAgainTests.Days(g, 1);
        var news = g.NewsFor(Person.Of(g.Zone.Creatures.First(o => o.Blueprint == "Villager" && o.Id != first.ReceiverId)));
        Assert.Equal("seen", news.Single(n => n.Deed.To == g.Zone.Id).How);
        var teller = g.Zone.Creatures.First(o => o.Id != first.ReceiverId && ErrandTests.Has(new Conversation(g, o), "you.news"));
        Assert.Contains(first.Receiver, Pick(new Conversation(g, teller), "you.news").Text);
    }

    // 每一種做過的事都說得通
    [Theory]
    [InlineData("letter", "送信")]
    [InlineData("goods", "送")]
    [InlineData("parcel", "送")]
    [InlineData("gather", "找")]
    [InlineData("slay", "打倒狼")]
    [InlineData("fetch", "找回")]
    [InlineData("scout", "打倒哥布林")]
    [InlineData("site", "找到")]
    [InlineData("great", "打倒")]
    public void 每一種做過的事怎麼提(string word, string did)
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.Take(8).ToList())
            {
                g.GoTo(v.x, v.y);
                if (!g.TestTakeQuest(word)) continue;
                var q = g.Quests.Last();
                if (!g.TestFinishQuest(q)) continue;
                g.Offers.Clear();
                if (g.OffersHere.FirstOrDefault(o => o.Before == q.Id) is not { } next) continue;
                Assert.Contains($"幫{q.Giver}{did}", Pick(new Conversation(g, g.GiverOf(next)!), "you.help").Text);
                return;
            }
        }
        Assert.Fail($"找不到接在 {word} 後面的");
    }
}
