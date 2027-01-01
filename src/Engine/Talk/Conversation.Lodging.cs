namespace FantasyExploration.Engine;

// 跟旅店櫃台的人租床（GameState.Lodging）
public sealed partial class Conversation
{
    private void AddLodging(List<TalkOption> rows)
    {
        if (game.RentsBeds(who)) rows.Add(Topic("you.lodge", AskLodging));
    }

    private void AskLodging()
    {
        if (game.PaidForBed(who)) { Say(Line("lodge.paid", ("when", game.SpokenRent(who)))); return; }
        Show(Line("lodge"), new List<TalkOption>
        {
            Topic("you.lodge.yes", () => Say(game.RentBed(who) ? Line("lodge.done", ("when", game.SpokenRent(who))) : Line("lodge.poor"))),
            Topic("you.lodge.no", () => Say(Line("lodge.no"))),
        });
    }
}
