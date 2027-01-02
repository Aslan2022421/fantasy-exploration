namespace FantasyExploration.Engine;

// 問麻煩：這個村子眼前的麻煩（WorldCards）解決前後說的不一樣，再來是附近的據點
public sealed partial class Conversation
{
    private void Trouble()
    {
        if (game.TroubleHere is not { } c) { Lair("trouble.none"); return; }
        var foe = ("foe", c.Foe == "" ? "" : GameObjectFactory.NameOf(c.Foe));
        var rows = new List<TalkOption>();
        if (!game.IsSolved(c)) rows.Add(Topic("you.guess", () => Say(Line("guess"))));
        else if (game.SolvedByMe(c)) rows.Add(Topic("you.solved", () => Say(Line("solved")), foe));
        rows.Add(Topic("you.danger", () => Lair("danger.none")));
        rows.Add(Topic("you.change", () => Say(Line("change"))));
        rows.Add(Leave());
        // 沒解決時不說原因，因為村民也不知道
        (Text, Options) = (Line($"{(game.IsSolved(c) ? "after" : "now")}.{c.But.Id}", foe), rows);
        if (game.ShortageNews() is { } goods) Text += Line("shortage", ("goods", goods));
    }

    // 附近最近的據點；沒有就說 none 那一句
    private void Lair(string none)
    {
        if (game.NearbyLair() is not { } lair) { Say(Line(none)); return; }
        var beast = GreatBeasts.Find(game.World, lair.Id);
        var (way, foe) = (("way", Way(lair.WX, lair.WY)), ("foe", beast?.Name ?? GameObjectFactory.NameOf(lair.Owner)));
        if (game.IsCleared(lair))
        {
            var mine = new List<(string, Func<string>)>();
            if (game.ClearedByMe(lair)) mine.Add((You("you.cleared"), () => Line("cleared.thanks")));
            Say(Line("trouble.cleared", way), mine);
            return;
        }
        Say(Line(lair.Solitary ? "trouble.alone" : $"trouble.{lair.Strength}", way, foe)
            + (beast == null ? "" : Line("trouble.beast", ("foe", foe.Item2), ("kills", beast.Kills.ToString())))
            + Line("trouble.tail"), new()
        {
            (You("you.where"), () =>
            {
                game.HearOf(lair);
                return Line(Math.Max(Math.Abs(lair.WX - game.Zone.WX), Math.Abs(lair.WY - game.Zone.WY)) <= NearZones ? $"where.near{(AtMarket ? ".market" : "")}" : $"where.far{(AtMarket ? ".market" : "")}", ("dir", Dir(lair.WX, lair.WY)));
            }),
            (You("you.handled"), () => Line("handled") + (game.OffersHere.FirstOrDefault(q => q.GiverId != who.Id) is { } offer ? Line("handled.other", ("name", offer.Giver)) : "")),
        });
    }

    // 幾區以內算「走一下就到」（據點最遠只講到 4 區）
    private const int NearZones = 2;
}
