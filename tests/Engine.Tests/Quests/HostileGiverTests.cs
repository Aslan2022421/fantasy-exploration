using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 託的人或收件人翻臉了：由首領出面，報酬照拿；首領也翻臉，冒險者能放棄
public class HostileGiverTests
{
    public HostileGiverTests() => TestData.Load();

    internal static void Anger(GameState g, GameObject o)
    {
        o.GetPart<Brain>()!.AddOpinion(g.Player, OpinionKind.Attack, g.TurnsSurvived);
        Assert.True(g.IsHostile(o));
    }

    private static Conversation Pick(Conversation c, string id, params (string, string)[] with) => ErrandTests.Pick(c, id, with);

    [Fact]
    public void 託的人翻臉_首領代收_報酬照拿()
    {
        var (g, q) = ErrandTests.Offered(QuestKind.Slay, q => q.Word == "slay");
        var (giver, elder) = (g.GiverOf(q)!, ErrandTests.Elder(g));
        g.AcceptQuest(q);
        Assert.Empty(g.MattersOf(elder));
        Anger(g, giver);
        Assert.False(g.NobodyToTell(q));
        Assert.Same(q, Assert.Single(g.MattersOf(elder)));
        var talk = Pick(new Conversation(g, elder), "you.progress.for", ("giver", q.Giver));
        Assert.Equal(Speech.Say("progress.for.hostile", null, ("giver", q.Giver)), talk.Text);
        q.Progress = q.Need;
        talk = Pick(new Conversation(g, elder), "you.done.slay", ("foe", q.TargetName));
        Assert.Equal(Speech.Say("done.for.hostile", null, ("giver", q.Giver)), talk.Text);
        Assert.NotEqual("", g.TurnInQuest(q));
        Assert.True(q.Done);
    }

    [Fact]
    public void 首領也翻臉_本來不能放棄的也能放棄()
    {
        var (g, q) = ErrandTests.Offered(QuestKind.Slay, q => q.Word == "slay");
        g.AcceptQuest(q);
        Assert.False(g.CanGiveUp(q));
        Anger(g, g.GiverOf(q)!);
        Assert.False(g.CanGiveUp(q));
        Anger(g, ErrandTests.Elder(g));
        Assert.True(g.NobodyToTell(q));
        Assert.True(g.CanGiveUp(q));
        g.GiveUp(q);
        Assert.Equal(Quest.Dropped, q.Outcome);
    }

    [Theory]
    [InlineData(QuestKind.Letter)]
    [InlineData(QuestKind.Parcel)]
    public void 收件人翻臉_首領轉交(QuestKind kind)
    {
        var (g, q) = ErrandTests.Offered(kind, q => !q.Text.Contains("村長"));
        ErrandTests.Accept(g, q);
        ErrandTests.Go(g, q.Target);
        var (who, elder) = (g.Zone.Creatures.Single(o => o.Id == q.ReceiverId), ErrandTests.Elder(g));
        Assert.Null(g.DeliveryFor(elder));
        Anger(g, who);
        var talk = Pick(new Conversation(g, elder), "you.deliver.other", ("thing", g.HeldFor(q)!.Name), ("name", q.Receiver));
        Assert.Equal(Speech.Say(kind == QuestKind.Letter ? "receive.letter.other.hostile" : "receive.other.hostile", null, ("name", q.Receiver)), talk.Text);
        if (kind == QuestKind.Parcel) Assert.NotEqual("", g.TurnInQuest(q));
        Assert.True(q.Done);
    }

    // 還沒接，開口的人翻臉了：換成別人的事，不占名額
    [Fact]
    public void 還沒接的人翻臉_那件事就換掉()
    {
        var g = new GameState(1);
        var first = g.OffersHere[0];
        Anger(g, g.GiverOf(first)!);
        Assert.DoesNotContain(first, g.OffersHere);
    }

    [Fact]
    public void 手上委託的收件人不能邀入隊_送到了就可以()
    {
        var (g, q) = ErrandTests.Offered(QuestKind.Letter);
        ErrandTests.Accept(g, q);
        ErrandTests.Go(g, q.Target);
        g.Offers.Clear();
        var who = g.Zone.Creatures.Single(o => o.Id == q.ReceiverId);
        Assert.False(g.CanAskToJoin(who));
        g.TurnInQuest(q);
        Assert.Equal(!who.HasPart<Restocker>() && who.GetPart<Talker>() is { QuestGiver: false } && g.OffersHere.All(o => o.GiverId != who.Id), g.CanAskToJoin(who));
    }
}
