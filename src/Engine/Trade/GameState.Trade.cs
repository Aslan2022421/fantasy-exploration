namespace FantasyExploration.Engine;

// 交易（V3；出處 Qud 的 GetTradePerformanceEvent、TradeUI）：價格、差額取整、成交搬東西。
// 交易不花時間；東西移動一律 Split 再 Inventory.Add，清掉主人、Stock、DroppedByPlayer
public sealed partial class GameState
{
    // 價格係數＝0.35＋0.07×（魅力修正＋對方那一派的聲望修正），夾在 0.05～0.95：越高買越便宜、賣越貴
    public const double TradeBaseFactor = 0.35, TradeCharismaStep = 0.07, TradeMinFactor = 0.05, TradeMaxFactor = 0.95;

    public double TradeFactor(GameObject? trader = null) =>
        Math.Clamp(TradeBaseFactor + TradeCharismaStep * (Player.StatMod(Stats.Charisma) + TradeStanding(trader)), TradeMinFactor, TradeMaxFactor);

    // 聲望修正：痛恨 −3、不喜歡 −1、無所謂 0、喜歡 +1、愛戴 +3（Reputation.GetTradePerformance）
    private int TradeStanding(GameObject? trader) => trader?.GetPart<Brain>() is { Faction.Length: > 0 } brain
        ? ReputationLevel(ReputationWith(brain.Faction)) switch { -2 => -3, -1 => -1, 0 => 0, 1 => 1, _ => 3 } : 0;

    // 買一件、賣一件的價格；跟同伴換東西不用錢（TradeUI.ShowTradeScreen）；Currency 的東西兩邊都照原價
    public double BuyPrice(GameObject item, GameObject? trader = null) => trader?.IsCompanion == true ? 0 : item.HasTag("Currency") ? item.ValueEach : item.HasTag(EverydayTag) ? GoodsPrice(item, true) : item.ValueEach / TradeFactor(trader);
    public double SellPrice(GameObject item, GameObject? trader = null) => trader?.IsCompanion == true ? 0 : item.HasTag("Currency") ? item.ValueEach : item.HasTag(EverydayTag) ? GoodsPrice(item, false) : item.ValueEach * UnknownDiscount(item) * TradeFactor(trader);

    // 冒險者自己還不認得的東西賣不到價：完全不認得剩一成，懂一部分剩兩成（Examiner 的 AdjustValueEvent）。商人的貨照原價
    private double UnknownDiscount(GameObject item) => item.GetPart<Examiner>() is not { Understood: false } ? 1 : UnderstandingOf(item.Blueprint) > 0 ? 0.2 : 0.1;

    // 差額取整：先往遠離 0 的方向加 0.0001，絕對值小於 10 往上取整（Math.Ceiling，負的也是），
    // 10 以上四捨五入（MidpointRounding.AwayFromZero）。所以剛好 3 枚會收 4 枚；
    // 包含日常的貨就付錢進位、收錢捨去（使用者定）
    public static int RoundTradeBalance(double diff, bool everyday = false)
    {
        if (everyday) return (int)Math.Ceiling(Math.Round(diff, 9));
        if (diff > 0) diff += 0.0001;
        else if (diff < 0) diff -= 0.0001;
        return Math.Abs(diff) < 10 ? (int)Math.Ceiling(diff) : (int)Math.Round(diff, MidpointRounding.AwayFromZero);
    }

    // 差額：要買的合計 − 要賣的合計，正的是冒險者付
    public int TradeBalance(IEnumerable<(GameObject Item, int Count)> buy, IEnumerable<(GameObject Item, int Count)> sell, GameObject? trader = null) =>
        RoundTradeBalance(TradeTotal(buy, trader, true) - TradeTotal(sell, trader, false),
            buy.Concat(sell).Any(p => p.Item.HasTag(EverydayTag)));

    // 日常的貨（吃的、木材、礦石、草藥、亞麻、金屬錠）：藍圖標籤
    public const string EverydayTag = "Everyday";

    // 誰身上（背包裡）有幾枚錢幣
    public static int CoinsOf(GameObject holder) =>
        (holder.GetPart<Inventory>()?.Objects ?? Enumerable.Empty<GameObject>()).Where(o => o.HasTag("Currency")).Sum(o => o.Count);

    // 能拿來付差額的錢幣：現在有的，扣掉當成東西交出去的，加上當成東西收進來的
    public static int FundsAfter(GameObject holder, IEnumerable<(GameObject Item, int Count)> gives, IEnumerable<(GameObject Item, int Count)> gets)
    {
        static int CoinsIn(IEnumerable<(GameObject Item, int Count)> list) => list.Where(p => p.Item.HasTag("Currency")).Sum(p => p.Count);
        return CoinsOf(holder) - CoinsIn(gives) + CoinsIn(gets);
    }

    // 照這樣買賣，冒險者還差幾枚錢幣；夠付（或不用付）是 0
    public int CoinsShort(IReadOnlyList<(GameObject Item, int Count)> buy, IReadOnlyList<(GameObject Item, int Count)> sell, GameObject? trader = null) =>
        Math.Max(0, TradeBalance(buy, sell, trader) - Math.Max(0, FundsAfter(Player, sell, buy)));

    // 能交易的人（不限商人，照 Qud 的 Conversations.Parts.Trade）：不是正在打鬥（敵對）、能說話（GameState.CanTalk）、在旁邊、沒有 NoTrade 標籤，
    // 身上有東西；東西賣光了還會補貨的也算（AllowTradeWithNoInventoryEvent），同伴身上空空的也可以給他東西。
    // 不能交易的原因寫在 reason；規格沒有寫的幾種情形（不在旁邊、沒有東西、NoTrade）reason 留空，畫面不列選項就好
    public bool CanTrade(GameObject trader, out string reason)
    {
        reason = "";
        if (IsHostile(trader))
        {
            reason = $"{trader.Name}正在打鬥，沒空交易。";
            return false;
        }
        if (!CanTalk(trader, out reason)) return false;
        return Beside(trader) && trader.GetPart<Inventory>() is { } bag && (bag.Objects.Count > 0 || trader.HasPart<Restocker>() || trader.IsCompanion) && !trader.HasTag("NoTrade");
    }

    // 不能賣：任務物品、裝備中的、裡面有東西的箱子（不在背包裡的也不能賣）
    public bool CanSell(GameObject item)
    {
        if (!Bag.Objects.Contains(item)) return false;
        if (item.HasTag("Quest") || item.HasTag("NoSell") || item.Category == "任務物品") return false;
        if (item.GetPart<Inventory>() is { Objects.Count: > 0 }) return false;
        return true;
    }

    // 成交：把選好的東西搬過去、差額用錢幣補，不花時間。
    // acceptShortPayer 是對方錢幣不夠時已經問過、答是照樣成交（只收到他有的）。
    // 冒險者錢幣不夠不成交，寫「你的錢幣不夠，還差 N 枚。」。買到太重照樣成交，再寫一句走不動
    public bool Trade(GameObject trader, IReadOnlyList<(GameObject Item, int Count)> buy, IReadOnlyList<(GameObject Item, int Count)> sell,
        bool acceptShortPayer = false)
    {
        if (PlayerDead || !CanTrade(trader, out _)) return false;
        var traderBag = trader.GetPart<Inventory>()!;
        if (buy.Count == 0 && sell.Count == 0) return false;
        if (buy.Any(p => !traderBag.Objects.Contains(p.Item) || p.Count <= 0 || p.Count > p.Item.Count)) return false;
        if (sell.Any(p => !CanSell(p.Item) || p.Count <= 0 || p.Count > p.Item.Count)) return false;
        var diff = TradeBalance(buy, sell, trader);
        if (CoinsShort(buy, sell, trader) is > 0 and var missing)
        {
            Log.Add($"你的錢幣不夠，還差 {missing} 枚。");
            return false;
        }
        if (diff < 0 && !acceptShortPayer && FundsAfter(trader, buy, sell) < -diff) return false;

        if (!trader.IsCompanion) RecordMarket(buy, sell);
        // 先把東西搬過去（賣的進對方背包、買的進冒險者背包），再補差額的錢幣
        foreach (var (item, count) in sell) MoveItems(item, count, traderBag);
        foreach (var (item, count) in buy) MoveItems(item, count, Bag);
        var paid = 0;
        if (diff > 0) paid = MoveCurrency(diff, Bag, traderBag);
        else if (diff < 0) paid = MoveCurrency(-diff, traderBag, Bag);

        // 訊息紀錄：買了什麼、賣了什麼、付或收幾枚
        var parts = new List<string>();
        var mate = trader.IsCompanion;
        if (buy.Count > 0) parts.Add((mate ? "拿了" : "買了") + ItemList(buy));
        if (sell.Count > 0) parts.Add((mate ? $"給{trader.Name}" : "賣了") + ItemList(sell));
        if (diff > 0) parts.Add($"付了 {paid} 枚錢幣");
        else if (diff < 0) parts.Add($"收了 {paid} 枚錢幣");
        Log.Add("你" + string.Join("，", parts) + "。");
        if (Player.IsOverburdened) Log.Add("你帶的東西太重，走不動了。");
        CheckQuestItems();
        return true;
    }

    // 從原本的背包搬 count 個到 to 的背包；重要是冒險者自己的標記，換了主人就不算了（要在併疊之前拿掉）
    private static void MoveItems(GameObject item, int count, Inventory to)
    {
        var part = item.Split(count);
        if (part == item) item.Holder!.GetPart<Inventory>()!.Objects.Remove(item);
        part.Tags.Remove("Important");
        to.Add(Disown(part));
    }

    // 從 from 搬 amount 枚錢幣給 to，回傳實際搬了幾枚（不夠就是全部）
    internal static int MoveCurrency(int amount, Inventory from, Inventory to)
    {
        var moved = 0;
        foreach (var stack in from.Objects.Where(o => o.HasTag("Currency")).ToList())
        {
            if (moved >= amount) break;
            var take = Math.Min(stack.Count, amount - moved);
            var part = stack.Split(take);
            if (part == stack) from.Objects.Remove(stack);
            to.Add(Disown(part));
            moved += take;
        }
        return moved;
    }

    private static string ItemList(IEnumerable<(GameObject Item, int Count)> list) =>
        string.Join("、", list.Select(p => p.Count > 1 ? $"{p.Item.BaseName} x{p.Count}" : p.Item.BaseName));
}
