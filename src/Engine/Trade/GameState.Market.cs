namespace FantasyExploration.Engine;

public sealed partial class GameState
{
    public RecentAmounts SoldGoods { get; internal set; } = new();
    public const int MarketRecovery = 6000;
    public int MarketLimit => TradingTown?.Size switch { SettlementSize.Large => 200, SettlementSize.Medium => 120, _ => 60 };
    private string MarketKey(string item) => $"{TradingTown!.Home.x},{TradingTown.Home.y}/{item}";
    public double Received(string item) => TradingTown == null ? 0 : SoldGoods.At(MarketKey(item), TurnsSurvived, MarketRecovery);

    public static double Markdown(double received, int limit) =>
        Math.Max(0, Math.Floor((received - limit) * 4 / limit + 1e-9)) * 0.1;

    private double Remaining(string id)
    {
        double used = Received(id);
        return Math.Max(0, MarketLimit - used);
    }

    private void RecordMarket(IEnumerable<(GameObject Item, int Count)> buy, IEnumerable<(GameObject Item, int Count)> sell)
    {
        if (TradingTown == null) return;
        foreach (var p in sell.Concat(buy.Select(p => (Item: p.Item, Count: -p.Count))))
            if (p.Item.HasTag(EverydayTag))
            {
                double change = PoundsEach(p.Item) * p.Count;
                SoldGoods.Change(MarketKey(p.Item.Blueprint), TurnsSurvived, MarketRecovery, change);
                Supply(p.Item, change);
            }
    }

    // 當地貨由本業的店備齊，先扣整個聚落店家已有的份數。每輪補貨只補一次。
    public Dictionary<string, long> StockedAt { get; internal set; } = new();
    public void PrepareStock(GameObject trader)
    {
        if (trader.IsCompanion || TradingTown is not { } town || trader.GetPart<Inventory>() is not { } bag) return;
        SkipScarceStock(trader);
        var (x, y) = town.Home;
        var product = VillageTrades.ProductHere(World, x, y);
        var goods = new List<string>();
        if (product != null && trader.Blueprint == VillageTrades.SellerOf(World, x, y, product)) goods.Add(product);
        if (trader.Blueprint == "Miller") goods.Add("Flour");
        if (trader.Blueprint == "Carpenter") goods.Add("Wood");
        if (trader.Blueprint == "Blacksmith") goods.AddRange(["Coal", "CopperOre", "IronOre", "TinOre", "SilverOre"]);
        if (trader.Blueprint == "Apothecary") goods.AddRange(["Yarrow", "Aloe", "Mint", "Lemongrass", "LabradorTea"]);
        if (trader.Blueprint == "Merchant") goods.AddRange(["Wheat", "Flour", "FishMeat", "ReedRoot", "Banana", "BoarMeat", "Wood"]);
        foreach (var id in goods.Distinct())
        {
            if (!Produces(town.Home, id)) continue;
            string key = MarketKey(id);
            if (StockedAt.TryGetValue(key, out long at) && TurnsSurvived - at < MarketRecovery) continue;
            var item = GameObjectFactory.Create(id);
            if (Surcharge(item) > 0 || !item.HasTag(EverydayTag) || PoundsEach(item) <= 0 || item.GetPart<Stacker>() is not { } pile) continue;
            int present = World.Zones.Values.Where(z => World.SettlementAt(z.WX, z.WY)?.Home == town.Home)
                .SelectMany(z => z.Creatures).Where(o => !o.IsCompanion && (o.IsTrader || o.HasPart<Restocker>() || o == trader))
                .SelectMany(o => o.GetPart<Inventory>()?.Objects ?? Enumerable.Empty<GameObject>())
                .Where(o => o.Blueprint == id).Sum(o => o.Count);
            StockedAt[key] = TurnsSurvived;
            int lack = (int)(MarketLimit / PoundsEach(item)) - present;
            if (lack <= 0) continue;
            pile.Count = lack;
            item.Tags[Restocker.StockTag] = "1";
            bag.Add(item);
        }
    }
}
