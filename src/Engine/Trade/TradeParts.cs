namespace FantasyExploration.Engine;

// 補貨（V2）：商人的貨照 Table 生成表生，每 Interval 回合換一批。
// 冒險者跟商人在同一區而且滿了 Interval 回合時，擲 Chance（過了幾倍的時間就乘幾倍，Qud 的 GenericInventoryRestocker）；中了就清掉還帶著 Stock 的舊貨（標記重要的留著），
// 照表生一批新的並加上 Stock；冒險者賣給他的沒有 Stock，會留著。補貨時寫一行訊息
public sealed class Restocker : Part, IHandle<ObjectCreatedEvent>, IHandle<EndTurnEvent>
{
    public const string StockTag = "Stock";

    // 村裡自己做、送來賣的（GameState.Processing）：一樣是店裡的貨，補貨時不清掉
    public const string LocalTag = "LocalStock";

    public static void TakeLocal(GameObject shop, GameObject goods)
    {
        goods.Tags[StockTag] = goods.Tags[LocalTag] = "1";
        shop.GetPart<Inventory>()!.Add(goods);
    }

    public string Table { get; set; } = "Wares";

    // 除了表上的，每次固定再有一個這種東西（藍圖名；開局村的商人是鎬）
    public string Always { get; set; } = "";
    internal void AlwaysStock(string blueprint) => Always = blueprint;
    public int Interval { get; set; } = 6000;
    public int Chance { get; set; } = 100;
    // 上次補貨的回合；商人生出來時還不知道是第幾回合，等冒險者第一次跟他同一區才開始算
    public int LastTurn { get; set; } = NotYet;
    public const int NotYet = -1;

    // 剛生出來時先上一批貨
    public bool HandleEvent(ObjectCreatedEvent e)
    {
        Stock(e.Rng, e.Tier);
        return true;
    }

    // 每回合（10 段）看一次：冒險者在同一區而且滿了 Interval 回合就補貨
    public bool HandleEvent(EndTurnEvent e)
    {
        // 睡著的不補；旅店老闆睡覺時貨在夜班的手上，這時候補會變成兩份
        if (Parent.Zone?.World?.Game is not { } game || game.Zone != Parent.Zone || Parent.HasEffect<AsleepEffect>()) return true;
        if (LastTurn == NotYet) LastTurn = (int)game.Actions.Turns;
        if (game.Actions.Turns < LastTurn + Interval) return true;
        var chance = Chance * ((int)game.Actions.Turns - LastTurn) / Interval;
        LastTurn = (int)game.Actions.Turns;
        if (chance < 100 && e.Rng.Next(100) >= chance) return true;
        Stock(e.Rng, Parent.Zone.Tier);
        game.SkipScarceStock(Parent);
        // 在同一區就會知道，看不看得到都一樣（Qud 的 PerformStock，AlwaysVisible）
        game.Log.Add($"{Parent.Name}補了新的貨。");
        return true;
    }

    // 清掉舊的 Stock 再照表生一批，新貨都帶 Stock
    public void Stock(Random rng, int tier)
    {
        if (Parent.GetPart<Inventory>() is not { } bag) return;
        bag.Objects.RemoveAll(o => o.HasTag(StockTag) && !o.HasTag(LocalTag) && !o.IsImportant);
        foreach (var o in Populations.Create(Table, tier, rng).Concat(Always.Length > 0 ? new[] { GameObjectFactory.Create(Always, rng) } : Array.Empty<GameObject>()))
        {
            o.Tags[StockTag] = "1";
            bag.Add(o);
        }
    }
}
