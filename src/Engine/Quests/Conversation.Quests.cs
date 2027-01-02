namespace FantasyExploration.Engine;

// 有人託的事（誰託什麼在 GameState.Givers）：開口、答應、拒絕、做到一半、做完。每一種說哪幾句在 Kinds
public sealed partial class Conversation
{
    // 選了 Reward 時要領哪一個任務的報酬；採東西的要交幾份
    public Quest? Finishing { get; private set; }
    public int Handing { get; private set; }

    // 接著讓冒險者挑報酬
    internal void Finish(Quest q, string text, int count = 0) 
    {
        (Finishing, Handing) = (q, count);
        Show(text, Options);
    }

    // 挑好報酬回來
    public void Rewarded()
    {
        Finishing = null;
        Say(Line("rewarded"));
    }

    // 跟任務有關的話題，排在最前面
    internal void AddMatters(List<TalkOption> rows)
    {
        if (game.DeliveryFor(who) is { } parcel) rows.Add(HandOver(parcel));
        game.CheckQuestItems();
        var mine = game.MattersOf(who);
        foreach (var q in mine)
        {
            rows.Add(Errand(q));
            if (game.CanGiveUp(q)) rows.Add(GiveUp(q));
        }
        // 沒有事的人不列；首領沒有事也可以問
        var offer = game.OfferOf(who);
        if (offer != null || IsElder && mine.Count == 0) rows.Add(Topic(offer?.Type.Opening ?? "you.help", () => Offer(offer)));
        if (game.NotYetFrom(who) is { } brewing) rows.Add(Topic(brewing.Type.Opening, () => Say(Line("salve.wait"))));
        if (!IsElder && game.Quests.FirstOrDefault(q => !q.TurnedIn && !mine.Contains(q) && q.GiverZone == who.Zone?.Id && game.GiverOf(q) != null) is { } other)
            rows.Add(Topic("you.promised", () => Say(Line("promised", ("giver", other.Giver))), ("giver", other.Giver)));
        if (game.InSettlement) rows.Add(Topic("you.need", WhoNeeds));
    }

    // 是他自己託的；不是就是替不在了的人出面。沒有記是誰託的，算首領自己的
    private bool IsOwn(Quest q) => q.GiverId == 0 || q.GiverId == who.Id;

    private TalkOption Errand(Quest q)
    {
        if (q.Ready) return q.Type.Report(this, q);
        if (!IsOwn(q)) return Topic("you.progress.for", () => Say(Line("progress.for", ("giver", q.Giver))), ("giver", q.Giver));
        return Topic("you.progress", () => Say(q.Type.Progress(this, q)));
    }

    // 做完了：說完就挑報酬
    internal TalkOption Report(Quest q) => Finishes($"you.done.{q.Word}", q, () => IsOwn(q) ? Line(q.Type.Done(this, q)) : Line("done.for", ("giver", q.Giver)));

    private TalkOption Finishes(string you, Quest q, Func<string> answer) =>
        new(You(you, ("foe", q.TargetName), ("place", q.TargetName)), TalkAct.Reward, () => Finish(q, answer(), Handing));

    // 同一件事，不同身分的人說法不一樣：編號後面加身分的那一句有寫就用，沒有就用共同的
    internal string Suited(string id)
    {
        var roles = IsElder ? new[] { "elder" } : IsMerchant ? new[] { Trade, GameState.IsMaker(who) ? "maker" : "trader", "trader", "folk" } : new[] { "folk" };
        return roles.Select(r => $"{id}.{r}").FirstOrDefault(Speech.Has) ?? id;
    }

    // 有誰需要幫忙：講名字、在哪一邊、大概什麼事。自己的不算
    private void WhoNeeds()
    {
        var others = game.OffersHere.Where(q => q.GiverId != who.Id && game.GiverOf(q) != null).ToList();
        Say(others.Count == 0 ? Line("need.none") : string.Concat(others.Select((q, i) => Line(i == 0 ? "need" : "need.also",
            ("name", q.Giver), ("dir", DirTo(game.GiverOf(q)!)), ("about", Line($"need.{q.Word}", ("thing", q.TargetName), ("foe", q.TargetName), ("place", q.TargetName)))))));
    }

    // 從說話的人看過去；在同一個聚落的別一區也講得出方向
    internal string DirTo(GameObject o) => GameState.Compass(
        (o.Zone!.WX - who.Zone!.WX) * Zone.Width + o.X - who.X, (o.Zone.WY - who.Zone.WY) * Zone.Height + o.Y - who.Y);

    // 要去的那個聚落，說話時怎麼叫
    internal string ThereOf(Quest q)
    {
        var at = q.Target.Split('.');
        return game.World.TownName(int.Parse(at[0]), int.Parse(at[1]));
    }

    // 要送去的那個聚落在哪一邊
    internal string WayOf(Quest q)
    {
        var at = q.Target.Split('.');
        return Way(int.Parse(at[0]), int.Parse(at[1]));
    }

    // 交給收件人，或代收的人；當場挑報酬。只給錢的直接收下
    private TalkOption HandOver(Quest q)
    {
        var mine = who.Id == q.ReceiverId;
        var with = new[] { ("thing", game.HeldFor(q)!.Name), ("name", q.Receiver) };
        var you = You(mine ? "you.deliver" : "you.deliver.other", with);
        if (q.Type.OnlyPay(game, q) != null) return new(you, TalkAct.Say, () =>
        {
            game.TurnInQuest(q);
            Say(Line(mine ? q.Type.Receive(this, q) : $"receive.{q.Word}.other", with));
        });
        return new(you, TalkAct.Reward, () => Finish(q, Line(mine ? q.Type.Receive(this, q) : "receive.other", with), Handing));
    }

    // 狼、哥布林與找地點的照舊不能說不做（GameState.CanGiveUp）
    private TalkOption GiveUp(Quest q) => Topic(IsOwn(q) ? "you.giveup" : "you.giveup.for", () => Show(Line("giveup.sure"), new List<TalkOption>
    {
        Topic("you.giveup.yes", () =>
        {
            game.GiveUp(q);
            Say(Line("giveup"));
        }),
        Topic("you.giveup.no", () => Say(Line("giveup.no"))),
    }), ("giver", q.Giver));

    // ---- 託 ----

    private void Offer(Quest? offer)
    {
        if (offer is not { } q) { Say(Line("quest.none")); return; }
        // 接續的自己會提上一件
        if (game.IsSequel(q)) { Consider(q, q.Type.Ask(this, q), asked: false); return; }
        // 慕名來託：先提你幫別人做的那一件
        if (game.QuestBefore(q) is { } known)
        {
            Consider(q, Line("fame", ("name", GameState.ThankedBy(known, q.GiverZone).Name), ("did", known.Type.Favor(known))) + q.Type.Ask(this, q), asked: false);
            return;
        }
        // 只提他自己上次託的，或收過你送來的
        var before = game.Quests.Where(o => o.TurnedIn && (o.GiverZone == q.GiverZone && IsOwn(o) || GameState.ThankedBy(o, q.GiverZone).Id == who.Id)).ToList();
        var last = before.LastOrDefault(o => o.Done);
        // 上一件託你送的逾期了，先說那一件
        var late = before.LastOrDefault() is { Outcome: Quest.Overdue } missed ? missed : null;
        Consider(q, (late != null ? Line("quest.late", ("thing", late.TargetName)) : last == null ? "" : Line("quest.again", ("thing", last.TargetName))) + q.Type.Ask(this, q), asked: false);
    }

    private void Consider(Quest q, string text, bool asked)
    {
        var rows = new List<TalkOption>
        {
            // 已經知道在哪的地方不用再去找，直接講（Qud 的「sequence break choice」）
            game.KnowsAlready(q) ? Finishes("you.site.known", q, () =>
            {
                game.TellSite(q);
                me.Agreed();
                return Line("site.known");
            })
            : Topic("you.accept", () => Say(Accept(q))),
            Topic("you.refuse", () => Say(Line(Refuse(q) ? "refuse" : "refuse.again"))),
        };
        if (!asked)
        {
            var (you, answer) = q.Type.Why(this, q);
            rows.Insert(0, Topic(you, () => Consider(q, answer, asked: true)));
        }
        Show(text, rows);
    }

    // 還會不會再問；接續的拒絕一次就算了
    private bool Refuse(Quest q)
    {
        if (q.Before == 0) return me.Refuse();
        game.Decline(q);
        return false;
    }

    private string Accept(Quest q)
    {
        var mark = q.Route is { } route && !game.Knows(route.Mark) ? Line("site.marked", ("mark", MarkName(route.Mark))) : "";
        game.AcceptQuest(q);
        me.Agreed();
        return q.Type.Thanks(this, q) + mark;
    }

    // ---- 找地點：怎麼走 ----

    // 據點跟村莊同名的很多，說清楚是哪一邊那個
    private string MarkName(Site mark) => (mark.WX, mark.WY) == (game.Zone.WX, game.Zone.WY) ? Line("site.home")
        : mark.Kind == Site.Ruin ? game.SiteName(mark) : Line("site.that", ("way", Way(mark.WX, mark.WY)), ("place", game.SiteName(mark)));

    internal string WayTo(Quest q)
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
}
