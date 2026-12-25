namespace FantasyExploration.Engine;

// 請人入隊，以及跟同伴說話（規格見 design/companions.md，台詞在 data/dialogue/Companions.xml）
public sealed partial class Conversation
{
    private bool Hurt => who.WoundLevel is "受傷" or "重傷" or "瀕死";

    private string CompanionGreeting() => Line(Hurt ? "mate.hurt" : "mate.greet");

    // 請他一起走；選項上寫要花多少聲望
    private void AddJoin(List<TalkOption> rows)
    {
        if (!game.CanAskToJoin(who)) return;
        rows.Add(Topic("you.join", () => Say(Line(game.AskToJoin(who) switch
        {
            JoinAnswer.Yes => "join.yes",
            JoinAnswer.Full => "join.full",
            _ => "join.no",
        })), ("cost", game.JoinCost(who).ToString())));
    }

    // 同伴的話題：現在怎麼樣、對手上委託的看法（第三之書的「聽取意見」）
    private List<TalkOption> CompanionTopics()
    {
        var rows = new List<TalkOption> { Topic("you.mate.how", () => Say(Line(Hurt ? "mate.hurt" : "mate.fine"))) };
        if (game.Quests.LastOrDefault(q => !q.TurnedIn) is { } q)
            rows.Add(Topic("you.mate.quest", () => Say(Line($"mate.quest.{q.Kind.ToString().ToLowerInvariant()}", ("foe", q.TargetName), ("place", q.TargetName))), ("title", q.Title)));
        rows.Add(new(You("you.leave"), TalkAct.Leave, () => Text = Line("mate.bye")));
        return rows;
    }
}
