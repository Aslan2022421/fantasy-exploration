namespace FantasyExploration.Engine;

// 選了之後畫面要做什麼：接著說、開交易、挑報酬、離開
public enum TalkAct { Say, Trade, Reward, Leave }

// 冒險者可以說的一句
public sealed record TalkOption(string Label, TalkAct Act, Action Do);

// 跟一個人的一場對話。流程照 DF：打招呼報名字，一問一答，答案裡提到的事可以追問，換話題，道別。
// 台詞在 data/dialogue；這裡決定說哪一句、代入什麼，不碰畫面。只講遊戲裡真有的事
public sealed partial class Conversation
{
    private readonly GameState game;
    private readonly GameObject who;
    private readonly Person me;

    // 標題照 v0.1：「比約恩（矮人村民）」
    public string Title { get; }
    public string Text { get; private set; } = "";
    public IReadOnlyList<TalkOption> Options { get; private set; } = Array.Empty<TalkOption>();

    // 選了 Reward 時要領哪一個任務的報酬
    public Quest? Finishing { get; private set; }

    private bool IsElder => who.GetPart<Talker>() is { QuestGiver: true };
    private bool IsMerchant => who.IsTrader;
    // 開店的是哪一種：商人、鐵匠、藥師各有自己的幾句話，寫在台詞編號後面
    private string Trade => who.Blueprint switch { "MarketApothecary" => "apothecary", "Blacksmith" => "smith", "Apothecary" => "apothecary", "Butcher" => "butcher", "Tanner" => "tanner", "Carpenter" => "carpenter", _ => "merchant" };
    // 吃的另外有一句是哪裡來的
    private string Goods => who.Blueprint switch { "MarketFruit" => "goods.fruit", "MarketFish" => "goods.fish", _ => Trade == "merchant" ? "goods" : $"goods.{Trade}" };
    private bool AtMarket => who.GetPart<Brain>()?.Faction == Market.Faction;
    private bool IsNight => !game.Now.IsDay;

    public Conversation(GameState game, GameObject who)
    {
        (this.game, this.who, me) = (game, who, Person.Of(who));
        Title = $"{me.Name}（{(who.GetPart<Companion>() is { OldName.Length: > 0 } mate ? mate.OldName : who.Name)}）";
        Say(Greeting());
        me.Met = true;
    }

    // ---- 說話 ----

    private string Line(string id, params (string Key, string Value)[] with) => Speech.Say(id, me, with);
    private static string You(string id, params (string Key, string Value)[] with) => Speech.Say(id, null, with);

    // 說完回到全部的話題
    private void Say(string text) => (Text, Options) = (text, Topics());

    // 說完可以追問；問過的那一句拿掉，追問完或換話題回到全部的話題
    private void Say(string text, List<(string Label, Func<string> Answer)> more)
    {
        if (more.Count == 0) { Say(text); return; }
        var rows = more.Select(m => new TalkOption(m.Label, TalkAct.Say, () => Say(m.Answer(), more.Where(o => o.Label != m.Label).ToList()))).ToList();
        rows.Add(Topic("you.change", () => Say(Line("change"))));
        rows.Add(Leave());
        (Text, Options) = (text, rows);
    }

    private static TalkOption Topic(string you, Action then, params (string Key, string Value)[] with) => new(You(you, with), TalkAct.Say, then);

    // 道別的那一句寫在 Text，畫面記進訊息紀錄再關掉
    private TalkOption Leave() => new(You("you.leave"), TalkAct.Leave, () => Text =
        IsNight ? Line("leave.night")
        : game.NearbyLair() is { } lair && !game.IsCleared(lair) && me.Temper != Temper.Cool ? Line("leave.lair", ("dir", Dir(lair.WX, lair.WY)))
        : Line("leave"));

    // ---- 全部的話題 ----

    private List<TalkOption> Topics()
    {
        if (who.IsCompanion) return CompanionTopics();
        var rows = new List<TalkOption>();
        AddJoin(rows);
        if (IsElder) rows.Add(Errand());
        else if (game.CurrentQuest != null && Elder is { } elder) rows.Add(Topic("you.promised", () => Say(Line("promised", ("elder", elder))), ("elder", elder)));
        if (game.IsLost) rows.Add(Topic("you.lost", () =>
        {
            game.AskWhereIAm();
            Say(Line(game.World.IsVillage(game.Zone.WX, game.Zone.WY) ? "lost" : "lost.wild", ("nation", Here.Name)));
        }));
        if (game.CanTrade(who, out _)) rows.Add(new TalkOption(You("you.trade"), TalkAct.Trade, () => { }));
        if (IsMerchant) rows.Add(Topic("you.goods", () => Say(Line(Goods))));
        rows.Add(Topic("you.trouble", Trouble));
        rows.Add(Topic("you.news", News));
        rows.Add(Topic("you.howareyou", HowAreYou));
        rows.Add(Topic("you.from", From));
        rows.Add(Topic("you.village", OtherVillage));
        rows.Add(Topic("you.ruin", OldPlace));
        rows.Add(Leave());
        return rows;
    }

    // ---- 地方與人 ----

    private Nation Here => game.World.NationAt(game.Zone.WX, game.Zone.WY);
    private string Dir(int wx, int wy) => GameState.Compass(wx - game.Zone.WX, wy - game.Zone.WY);
    private string Way(int wx, int wy) => (wx, wy) == (game.Zone.WX, game.Zone.WY) ? "附近" : Dir(wx, wy) + "邊";
    private GameObject? ElderHere => game.Zone.Creatures.FirstOrDefault(o => !o.IsDead && o.GetPart<Talker>() is { QuestGiver: true });
    private string? Elder => ElderHere is { } e ? Person.Of(e).Name : null;

    private string Greeting()
    {
        if (who.IsCompanion) return CompanionGreeting();
        var special = who.Stat(Stats.Hitpoints) > 0 && game.Player.WoundLevel is "重傷" or "瀕死" ? "greet.hurt"
            : IsNight ? "greet.night"
            : GameState.ReputationLevel(game.ReputationWith(who.GetPart<Brain>()?.Faction ?? "")) switch { > 0 => "greet.liked", < 0 => "greet.disliked", _ => "" };
        var name = ("name", me.Name);
        if (me.Met) return special != "" ? Line(special) : Line("greet.again");
        return special != "" ? Line(special) + Line("greet.name", name) : Line(IsElder ? "greet.first.elder" : IsMerchant ? $"greet.first.{Trade}" : "greet.first", name);
    }

    // ---- 各個話題 ----

    private void Trouble()
    {
        if (game.NearbyLair() is not { } lair) { Say(Line("trouble.none")); return; }
        var (way, foe) = (("way", Way(lair.WX, lair.WY)), ("foe", GameObjectFactory.NameOf(lair.Owner)));
        if (game.IsCleared(lair))
        {
            var mine = new List<(string, Func<string>)>();
            if (game.ClearedByMe(lair)) mine.Add((You("you.cleared"), () => Line("cleared.thanks")));
            Say(Line("trouble.cleared", way), mine);
            return;
        }
        Say(Line(lair.Solitary ? "trouble.alone" : $"trouble.{lair.Strength}", way, foe) + Line("trouble.tail"), new()
        {
            (You("you.where"), () =>
            {
                game.HearOf(lair);
                return Line(Math.Max(Math.Abs(lair.WX - game.Zone.WX), Math.Abs(lair.WY - game.Zone.WY)) <= NearZones ? $"where.near{(AtMarket ? ".market" : "")}" : $"where.far{(AtMarket ? ".market" : "")}", ("dir", Dir(lair.WX, lair.WY)));
            }),
            (You("you.handled"), () => Line("handled") + (!IsElder && game.CurrentQuest == null && Elder is { } elder ? Line("handled.elder", ("elder", elder)) : "")),
        });
    }

    // 幾區以內算「走一下就到」（據點最遠只講到 4 區）
    private const int NearZones = 2;

    private void News()
    {
        var news = game.NewsFor(me);
        if (news.Count == 0) { Say(Line("news.none")); return; }
        var lines = news.Select(n => Line($"news.{n.Deed.Kind}.{n.How}", ("way", Way(n.Deed.WX, n.Deed.WY)), ("foe", n.Deed.Foe), ("place", n.Deed.Place), ("thing", n.Deed.Thing), ("elder", Elder ?? "村長"))).ToList();
        // 幫村長做的事本來就是衝著你說的，不接感想，也不用自己承認
        if (news.All(n => n.Deed.Kind is DeedKind.Slay or DeedKind.Fetch)) { Say(string.Join("\n", lines)); return; }
        Say(string.Join("\n", lines) + Line("news.tail"), new() { (You("you.me"), () => Line("me")) });
    }

    private void HowAreYou()
    {
        if (IsMerchant || IsElder) { Say(Line(IsMerchant ? $"how.{Trade}" : "how.elder")); return; }
        var lair = game.NearbyLair() is { } near && !game.IsCleared(near) ? near : null;
        // 市集沒有井也沒有自己的屋子，那兩句換掉
        var can = AtMarket ? new List<string> { "how.market" } : new List<string> { "how.walk", "how.dust" };
        if (!AtMarket && game.Zone.Creatures.Any(o => o.Blueprint == "Goat")) can.Add("how.goat");
        if (lair != null) can.Add("how.lair");
        // 每問一次換一句
        var pick = can[(me.Voice + me.Chats++) % can.Count];
        if (pick != "how.walk") { Say(lair == null ? Line(pick) : Line(pick, ("way", Way(lair.WX, lair.WY)))); return; }
        (Text, Options) = (Line(pick), new List<TalkOption> { Topic("you.far", () => Say(Line("how.far"))), Topic("you.fine", () => Say(Line("how.fine"))), Leave() });
    }

    private void From()
    {
        var species = who.GetPart<Species>();
        var nation = ("nation", Here.Name);
        var text = IsMerchant && Trade == "merchant" || AtMarket ? Line("from.merchant", nation)
            : species is { Race2.Length: > 0 } ? Line("from.mixed", nation, ("a", Races.Get(species.Race).Name), ("b", Races.Get(species.Race2).Name))
            : Line("from", nation);
        var more = new List<(string, Func<string>)>();
        if (!IsElder && ElderHere is { } elder) more.Add((You("you.elder"), () => Line("elder", ("elder", Person.Of(elder).Name), ("dir", GameState.Compass(elder.X - who.X, elder.Y - who.Y)))));
        if (game.World.History is { } history) more.Add((You("you.nationpast", nation), () =>
        {
            // 村長講建國，其他人講後來的那件大事
            var fact = history.Of[Here.Id][IsElder ? NationHistory.FoundedFact : NationHistory.PastFact];
            game.Learn(fact);
            return Line(IsElder ? "past.elder" : "past", ("text", fact.Text));
        }));
        Say(text, more);
    }

    private void OtherVillage()
    {
        if (game.HearOfVillage() is not { } v) { Say(Line("village.none")); return; }
        var days = game.TravelTurns(v.x, v.y) / (double)Calendar.TurnsPerDay;
        Say(Line("village", ("dir", Dir(v.x, v.y)), ("time", Line(days <= 0.5 ? "time.half" : days <= 1 ? "time.day" : "time.days"))), new()
        {
            (You("you.nation", ("nation", Here.Name)), () =>
            {
                var there = game.World.NationAt(v.x, v.y);
                return there.Id == Here.Id ? Line("nation.same", ("nation", there.Name)) : Line("nation.other", ("other", there.Name));
            }),
        });
    }

    private void OldPlace()
    {
        if (game.HearOfRuin() is not { } heard) { Say(Line("ruin.none")); return; }
        Say(Line("ruin", ("dir", Dir(heard.Ruin.WX, heard.Ruin.WY)), ("place", heard.Ruin.Name)), new()
        {
            (You("you.past"), () =>
            {
                game.Learn(heard.Fact);
                return Line(IsElder ? "past.elder" : "past", ("text", heard.Fact.Text));
            }),
            (You("you.inside"), () => Line("inside")),
        });
    }

    // ---- 村長託付的事 ----

    private TalkOption Errand()
    {
        if (game.CurrentQuest is not { } q) return Topic("you.help", Offer);
        var kind = q.Kind == QuestKind.Slay ? "slay" : "fetch";
        if (q.Ready) return new TalkOption(You($"you.done.{kind}", ("foe", q.TargetName)), TalkAct.Reward, () => (Finishing, Text) = (q, Line($"done.{kind}")));
        return Topic("you.progress", () => Say(q.Kind == QuestKind.Fetch ? Line("progress.fetch", ("thing", q.TargetName))
            : q.Progress == 0 ? Line("progress.slay.none", ("foe", q.TargetName)) : Line("progress.slay.some", ("count", q.Progress.ToString()))));
    }

    private void Offer()
    {
        var q = game.OfferQuest();
        var last = game.Quests.LastOrDefault(o => o.TurnedIn && o.GiverZone == game.Zone.Id);
        var ask = (last == null ? "" : Line("quest.again", ("thing", last.TargetName)))
            + (q.Kind == QuestKind.Slay ? Line("quest.slay", ("place", q.Place), ("foe", q.TargetName), ("count", q.Need.ToString())) : Line("quest.fetch", ("thing", q.TargetName), ("place", q.Place)));
        Consider(q, ask, asked: false);
    }

    private void Consider(Quest q, string text, bool asked)
    {
        var rows = new List<TalkOption>
        {
            Topic("you.accept", () =>
            {
                game.AcceptQuest(q);
                me.Refused = 0;
                // 難度在「難」以上就擔心你（照 Difficulty）
                var foe = GameObjectFactory.Template(q.Kind == QuestKind.Slay ? q.Target : "Goblin")!;
                Say(Line(Difficulty.Value(game.Player, foe) < 5 ? "accept.able" : "accept.weak"));
            }),
            Topic("you.refuse", () => Say(Line(me.Refused++ == 0 ? "refuse" : "refuse.again"))),
        };
        if (!asked) rows.Insert(0, q.Kind == QuestKind.Slay
            ? Topic("you.harm", () => Consider(q, Line("harm"), asked: true))
            : Topic("you.matter", () => Consider(q, Line($"matter.{q.TargetName}"), asked: true)));
        (Text, Options) = (text, rows);
    }

    // 挑好報酬回來
    public void Rewarded()
    {
        Finishing = null;
        Say(Line("rewarded"));
    }
}
