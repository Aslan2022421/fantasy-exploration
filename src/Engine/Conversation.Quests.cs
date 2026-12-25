namespace FantasyExploration.Engine;

// 村長託付的事：開口、答應、拒絕、做到一半、做完
public sealed partial class Conversation
{
    private TalkOption Errand()
    {
        if (game.CurrentQuest is not { } q) return Topic("you.help", Offer);
        if (q.Ready) return Finish($"you.done.{WordOf(q)}", q, () => Line($"done.{WordOf(q)}"));
        return Topic("you.progress", () => Say(q.Kind switch
        {
            QuestKind.Fetch => Line("progress.fetch", ("thing", q.TargetName)),
            QuestKind.Site => Line("progress.site", ("place", q.TargetName)) + WayTo(q),
            _ => q.Progress == 0 ? Line("progress.slay.none", ("foe", q.TargetName)) : Line("progress.slay.some", ("count", q.Progress.ToString())),
        }));
    }

    // 台詞編號後面的字：slay、fetch、site
    private static string WordOf(Quest q) => q.Kind.ToString().ToLowerInvariant();

    // 說完就挑報酬
    private TalkOption Finish(string you, Quest q, Func<string> answer) =>
        new(You(you, ("foe", q.TargetName), ("place", q.TargetName)), TalkAct.Reward, () => (Finishing, Text) = (q, answer()));

    private void Offer()
    {
        var q = game.OfferQuest();
        var last = game.Quests.LastOrDefault(o => o.TurnedIn && o.GiverZone == game.Zone.Id);
        var ask = q.Kind switch
        {
            QuestKind.Slay => Line("quest.slay", ("place", q.Place), ("foe", q.TargetName), ("count", q.Need.ToString())),
            QuestKind.Site => Line($"quest.site.{q.Story}", ("place", q.TargetName)) + WayTo(q),
            _ => Line("quest.fetch", ("thing", q.TargetName), ("place", q.Place)),
        };
        Consider(q, (last == null ? "" : Line("quest.again", ("thing", last.TargetName))) + ask, asked: false);
    }

    private void Consider(Quest q, string text, bool asked)
    {
        var rows = new List<TalkOption>
        {
            // 已經知道在哪的地方不用再去找，直接講（Qud 的「sequence break choice」）
            game.KnowsAlready(q) ? Finish("you.site.known", q, () =>
            {
                game.TellSite(q);
                me.Refused = 0;
                return Line("site.known");
            })
            : Topic("you.accept", () => Say(Accept(q))),
            Topic("you.refuse", () => Say(Line(me.Refused++ == 0 ? "refuse" : "refuse.again"))),
        };
        var (you, answer) = q.Kind switch { QuestKind.Slay => ("you.harm", "harm"), QuestKind.Site => ("you.site.why", "site.why"), _ => ("you.matter", $"matter.{q.TargetName}") };
        if (!asked) rows.Insert(0, Topic(you, () => Consider(q, Line(answer), asked: true)));
        (Text, Options) = (text, rows);
    }

    private string Accept(Quest q)
    {
        var mark = q.Route is { } route && !game.Knows(route.Mark) ? Line("site.marked", ("mark", MarkName(route.Mark))) : "";
        game.AcceptQuest(q);
        me.Refused = 0;
        // 要對付的怪物難度在「難」以上就擔心你（照 Difficulty）；找地點的看那裡住著誰
        var foe = q.Kind switch { QuestKind.Slay => q.Target, QuestKind.Site => game.OwnerOf(Site.Parse(q.SiteId)), _ => "Goblin" };
        return Line(foe == "" || Difficulty.Value(game.Player, GameObjectFactory.Template(foe)!) < 5 ? "accept.able" : "accept.weak") + mark;
    }

    // ---- 找地點：怎麼走 ----

    // 據點跟村莊同名的很多，說清楚是哪一邊那個
    private string MarkName(Site mark) => (mark.WX, mark.WY) == (game.Zone.WX, game.Zone.WY) ? Line("site.home")
        : mark.Kind == Site.Ruin ? game.SiteName(mark) : Line("site.that", ("way", Way(mark.WX, mark.WY)), ("place", game.SiteName(mark)));

    private string WayTo(Quest q)
    {
        var (r, target) = (q.Route!, Site.Parse(q.SiteId));
        var (mark, dir) = (("mark", MarkName(r.Mark)), ("dir", r.Dir));
        return r.Kind switch
        {
            WayKind.Road or WayKind.River => Line("site.path", mark, dir, ("path", r.Kind == WayKind.Road ? "路" : "河")),
            WayKind.Direction => Line("site.direction", mark, dir, ("time", TimeFor(game.TravelTurns((r.Mark.WX, r.Mark.WY), (target.WX, target.WY))))),
            WayKind.Beside => Line("site.beside", mark),
            _ => Line("site.within", mark),
        };
    }

    // 走這麼久，村民怎麼說
    private string TimeFor(int turns) => Line((turns / (double)Calendar.TurnsPerDay) switch { <= 0.5 => "time.half", <= 1 => "time.day", _ => "time.days" });

    // 挑好報酬回來
    public void Rewarded()
    {
        Finishing = null;
        Say(Line("rewarded"));
    }
}
