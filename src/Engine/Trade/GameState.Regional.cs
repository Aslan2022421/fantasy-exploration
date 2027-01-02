namespace FantasyExploration.Engine;

public sealed partial class GameState
{
    private readonly Dictionary<((int x, int y) home, string item), int?> routes = new();

    public Settlement? TradingTown => World.SettlementAt(Zone.WX, Zone.WY);

    public bool Produces((int x, int y) home, string id)
    {
        var (x, y) = home;
        return id switch
        {
            "FishMeat" or "RoastFishMeat" or "PickledFish" => VillageTrades.Watered(World, x, y),
            "Flour" or "Biscuit" => WorkHouses.For(World, x, y).Contains("Mill"),
            "BronzeIngot" or "IronIngot" or "SteelIngot" => VillageTrades.LivelihoodOf(World, x, y) == VillageTrades.Mining
                && WorkHouses.For(World, x, y).Contains("SmelterHouse"),
            "Mango" or "Papaya" or "DriedBanana" => VillageTrades.LivelihoodOf(World, x, y) == "種水果",
            "GameMeat" or "RoastGameMeat" or "GameJerky" => VillageTrades.LivelihoodOf(World, x, y) == "打獵",
            "BoarJerky" or "RoastBoarMeat" => VillageTrades.LivelihoodOf(World, x, y) == "養豬",
            _ when GameObjectFactory.Template(id)?.Category == "礦石" => World.OriginalOre(x, y, id),
            _ => VillageTrades.ProductHere(World, x, y) == id
        };
    }

    public int? FreightTurns((int x, int y) home, string id)
    {
        if (routes.TryGetValue((home, id), out var known)) return known;
        int? best = null;
        foreach (var p in World.Villages)
            if (Produces(p, id))
            {
                int turns = TravelTurns(p, home);
                if (best == null || turns < best) best = turns;
                if (best == 0) break;
            }
        if (best == null && GameObjectFactory.Template(id)?.Category == "礦石")
        {
            const int size = ZoneManager.ZonesPerCell;
            var places = from x in Enumerable.Range(0, ZoneManager.MapWidth)
                         from y in Enumerable.Range(0, ZoneManager.MapHeight)
                         let dist = Math.Max(Math.Abs(home.x / size - x), Math.Abs(home.y / size - y))
                         orderby dist
                         select (x: x * size + 1, y: y * size + 1, dist);
            foreach (var p in places)
            {
                if (best != null && p.dist * 300 >= best) break;
                if (!World.OriginalOre(p.x, p.y, id)) continue;
                int turns = TravelTurns((p.x, p.y), home);
                if (best == null || turns < best) best = turns;
            }
        }
        return routes[(home, id)] = best;
    }

    public static double PoundsEach(GameObject item) => item.GetPart<Physics>()?.Pounds(1) ?? 0;

    public static double RegionalPrice(double basis, double pounds, int turns, double adjustment = 0) =>
        Math.Max(basis * TradeBaseFactor, basis * (1 + adjustment + (turns > 0 ? 0.1 : 0)) + pounds * 0.02 * turns / 300);

    private double GoodsPrice(GameObject item, bool buying, double offset = 0)
    {
        int turns = TradingTown is { } s ? FreightTurns(s.Home, item.Blueprint) ?? 0 : 0;
        double used = Math.Max(0, Received(item.Blueprint) + offset - (buying ? PoundsEach(item) : 0));
        return RegionalPrice(item.ValueEach, PoundsEach(item), turns, Surcharge(item, offset - (buying ? PoundsEach(item) : 0)) - Markdown(used, MarketLimit));
    }

    public string PriceReason(GameObject item, bool buying)
    {
        var turns = TradingTown is { } s ? FreightTurns(s.Home, item.Blueprint) : null;
        string where = turns switch { null => "無運費", 0 => "當地貨", _ => "外地來的，含運費與一成雜費" };
        double price = GoodsPrice(item, buying);
        if (Surcharge(item, buying ? -PoundsEach(item) : 0) > 0) where += "，缺貨";
        if (item.ValueEach <= 0) return item.BaseName;
        if (Markdown(Received(item.Blueprint) - (buying ? PoundsEach(item) : 0), MarketLimit) > 0) where += "，賣多跌價";
        return $"{item.BaseName}　{price:0.##} 枚　{where}　{Compared(price / item.ValueEach - 1)}　還收 {Remaining(item.Blueprint):0.##} 磅";
    }

    // 比原價貴或便宜幾成；差不到半成的不寫數字
    public static string Compared(double change)
    {
        if (Math.Abs(change) < 1e-6) return "照原價";
        var tenths = Math.Round(Math.Abs(change) * 10);
        return $"比原價{(change > 0 ? "貴" : "便宜")}{(tenths < 1 ? "一點" : $" {tenths} 成")}";
    }

    public double TradeTotal(IEnumerable<(GameObject Item, int Count)> list, GameObject? trader, bool buying)
    {
        if (trader?.IsCompanion == true) return 0;
        double total = 0;
        var offset = new Dictionary<string, double>();
        foreach (var (item, count) in list)
        {
            if (!item.HasTag(EverydayTag))
            {
                total += (buying ? BuyPrice(item, trader) : SellPrice(item, trader)) * count;
                continue;
            }
            double start = offset.GetValueOrDefault(item.Blueprint);
            double step = PoundsEach(item) * (buying ? -1 : 1);
            int turns = TradingTown is { } town ? FreightTurns(town.Home, item.Blueprint) ?? 0 : 0;
            double received = Received(item.Blueprint), peak = Peak(item);
            double supplied = peak > 0 ? DeliveredGoods.GetValueOrDefault(MarketKey(item.Blueprint)) : 0;
            int limit = MarketLimit;
            bool inTown = TradingTown != null;
            double basis = item.ValueEach;
            for (int i = 0; i < count; i++)
            {
                double shift = start + (buying ? i + 1 : i) * step;
                double change = Premium(peak, supplied + shift) - (!inTown ? 0 : Markdown(received + shift, limit));
                total += RegionalPrice(basis, Math.Abs(step), turns, change);
            }
            offset[item.Blueprint] = start + count * step;
        }
        return total;
    }
}
