namespace FantasyExploration.Engine;

// 跟旅店老闆租床（GameState.Lodging）
public sealed partial class Conversation
{
    private void AddLodging(List<TalkOption> rows)
    {
        if (game.RentsBeds(who)) rows.Add(Topic("you.lodge", AskLodging));
    }

    private void AskLodging()
    {
        if (game.PaidForBed(who)) { Say(Line("lodge.paid")); return; }
        Show(Line("lodge"), new List<TalkOption>
        {
            Topic("you.lodge.yes", () => Say(Line(game.RentBed(who) ? "lodge.done" : "lodge.poor"))),
            Topic("you.lodge.no", () => Say(Line("lodge.no"))),
        });
    }
}
