namespace FantasyExploration.Engine;

// 村長託付的事：開口、答應、拒絕、做到一半、做完
public sealed partial class Conversation
{
    private TalkOption Errand()
    {
        game.CheckQuestItems();
        if (game.CurrentQuest is not { } q) return Topic("you.help", Offer);
        if (q is { Ready: true, Kind: QuestKind.Gather }) return Topic("you.done.gather", () => AskHowMany(q), ("thing", q.TargetName));
        if (q.Ready) return Finish($"you.done.{q.Word}", q, () => Line($"done.{q.Word}"));
        return Topic("you.progress", () => Say(q.Kind switch
        {
            QuestKind.Parcel => Line(game.HeldFor(q) == null ? "progress.parcel.lost" : "progress.parcel", ("thing", q.TargetName), ("name", q.Receiver)),
            QuestKind.Gather => Line(q.Progress == 0 ? "progress.gather.none" : "progress.gather.some", ("thing", q.TargetName)),
            _ when q.IsDelivery => game.HeldFor(q) == null ? Line("progress.lost") : Line("progress.delivery", ("name", q.Receiver), ("way", WayOf(q))),
            QuestKind.Fetch => Line("progress.fetch", ("thing", q.TargetName)),
            QuestKind.Site => Line("progress.site", ("place", q.TargetName)) + WayTo(q),
            _ when IsGreat(q) => Line("progress.great", ("foe", q.TargetName)),
            _ => q.Progress == 0 ? Line("progress.slay.none", ("foe", q.TargetName)) : Line("progress.slay.some", ("count", q.Progress.ToString())),
        }));
    }

    // 打倒有名字的巨獸的任務：Kind 還是 Slay，SiteId 記著牠的據點
    private static bool IsGreat(Quest q) => q.Kind == QuestKind.Slay && q.SiteId.Length > 0;

    private int KillsOf(Quest q) => game.World.Lairs.All.FirstOrDefault(l => l.Id == q.SiteId) is { } lair
        ? GreatBeasts.Find(game.World, lair.Id)?.Kills ?? 0 : 0;

    // ---- 送東西（GameState.Errands） ----

    private string WayOf(Quest q)
    {
        var at = q.Target.Split('.');
        return Way(int.Parse(at[0]), int.Parse(at[1]));
    }

    // 交給收件人，或代收的人；當場挑報酬。信只給路費，直接收下
    private TalkOption HandOver(Quest q)
    {
        var mine = who.Id == q.ReceiverId;
        var with = new[] { ("thing", game.HeldFor(q)!.Name), ("name", q.Receiver) };
        var you = You(mine ? "you.deliver" : "you.deliver.other", with);
        if (q.Kind == QuestKind.Letter) return new(you, TalkAct.Say, () =>
        {
            game.TurnInQuest(q);
            Say(Line(mine ? "receive.letter" : "receive.letter.other", with));
        });
        return new(you, TalkAct.Reward, () => (Finishing, Text) = (q, Line(mine ? $"receive.{q.Word}" : "receive.other", with)));
    }

    // ---- 採藥、採礦（GameState.GatherQuests） ----

    // 交幾份，每一列寫拿多少；要動到標成重要的先問
    private void AskHowMany(Quest q)
    {
        var (plain, all) = (game.GatheredFor(q, important: false), game.GatheredFor(q, important: true));
        var rows = Enumerable.Range(q.Need, Math.Max(0, Math.Min(q.Most, all) - q.Need + 1)).Select(n =>
        {
            var label = $"交 {n} {GameState.UnitOf(q)}：{GameState.GatherPay(q, n)} 枚錢幣、{GameState.GatherXp(n)} 點經驗";
            var hand = new TalkOption(label, TalkAct.Reward, () => (Finishing, Handing, Text) = (q, n, Line("done.gather.all")));
            return n <= plain ? hand : new TalkOption(label + "（有標成重要的）", TalkAct.Say, () =>
                (Text, Options) = ($"裡面有 {n - plain} {GameState.UnitOf(q)}{q.TargetName}標成重要。真的要交出去嗎？", new List<TalkOption> { hand with { Label = "交出去" }, new("換一個數量", TalkAct.Say, () => AskHowMany(q)) }));
        }).ToList();
        rows.Add(Topic("you.gather.later", () => Say(Line("gather.later"))));
        (Text, Options) = (Line("done.gather"), rows);
    }

    // 「五份」「三顆」
    private static string Amount(Quest q, int count) => q.Kind != QuestKind.Gather ? "" : count switch { 3 => "三", 5 => "五", 6 => "六", 10 => "十", _ => count.ToString() } + GameState.UnitOf(q);

    // 狼、哥布林與找地點的照舊不能說不做
    private Quest? CanGiveUp => game.CurrentQuest is { } q && game.CanGiveUp(q) ? q : null;

    private TalkOption GiveUp(Quest q) => Topic("you.giveup", () => (Text, Options) = (Line("giveup.sure"), new List<TalkOption>
    {
        Topic("you.giveup.yes", () =>
        {
            game.GiveUp(q);
            Say(Line("giveup"));
        }),
        Topic("you.giveup.no", () => Say(Line("giveup.no"))),
    }));

    // 說完就挑報酬
    private TalkOption Finish(string you, Quest q, Func<string> answer) =>
        new(You(you, ("foe", q.TargetName), ("place", q.TargetName)), TalkAct.Reward, () => (Finishing, Text) = (q, answer()));

    private void Offer()
    {
        if (game.OfferQuest() is not { } q) { Say(Line("quest.none")); return; }
        var last = game.Quests.LastOrDefault(o => o.Done && o.GiverZone == game.Zone.Id);
        var ask = q.Kind switch
        {
            QuestKind.Slay when IsGreat(q) => Line("quest.great", ("place", q.Place), ("foe", q.TargetName), ("kills", KillsOf(q).ToString())),
            QuestKind.Slay => Line($"quest.{q.Word}", ("place", q.Place), ("foe", q.TargetName), ("count", GameState.CountWord(q.Need))),
            QuestKind.Site => Line($"quest.site.{q.Story}", ("place", q.TargetName)) + WayTo(q),
            QuestKind.Gather => Line("quest.gather", ("thing", q.TargetName), ("place", q.Place)),
            _ when q.IsDelivery => Line($"quest.{q.Word}", ("thing", q.TargetName), ("way", WayOf(q)), ("name", q.Receiver)),
            _ => Line("quest.fetch", ("thing", q.TargetName), ("place", q.Place), ("count", GameState.CountWord(q.Thieves))),
        };
        // 上一件託你送的逾期了，先說那一件
        var late = game.Quests.LastOrDefault(o => o.TurnedIn && o.GiverZone == game.Zone.Id) is { Outcome: Quest.Overdue } missed ? missed : null;
        Consider(q, (late != null ? Line("quest.late", ("thing", late.TargetName)) : last == null ? "" : Line("quest.again", ("thing", last.TargetName))) + ask, asked: false);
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
        var great = IsGreat(q);
        var (you, answer) = great ? ("you.harm.great", "harm.great") : q.Kind switch { QuestKind.Slay => ("you.harm", "harm"), QuestKind.Site => ("you.site.why", "site.why"), QuestKind.Fetch => ("you.matter", $"matter.{q.TargetName}"), _ => ($"you.{q.Word}.why", $"{q.Word}.why") };
        if (!asked) rows.Insert(0, Topic(you, () => Consider(q, Line(answer, ("kills", KillsOf(q).ToString()), ("least", Amount(q, q.Need)), ("most", Amount(q, q.Most))), asked: true)));
        (Text, Options) = (text, rows);
    }

    private string Accept(Quest q)
    {
        var mark = q.Route is { } route && !game.Knows(route.Mark) ? Line("site.marked", ("mark", MarkName(route.Mark))) : "";
        game.AcceptQuest(q);
        me.Refused = 0;
        // 要對付的怪物難度在「難」以上就擔心你（照 Difficulty）；找地點的看那裡住著誰
        var foe = q.Kind switch { QuestKind.Slay => q.Target, QuestKind.Site => game.OwnerOf(Site.Parse(q.SiteId)), QuestKind.Fetch => "Goblin", _ => "" };
        if (q.IsDelivery) return Line("accept.carry");
        return Line(foe == "" || Difficulty.Value(game.Player, GameObjectFactory.Template(foe)!) < Difficulty.Hard ? "accept.able" : "accept.weak") + mark;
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
