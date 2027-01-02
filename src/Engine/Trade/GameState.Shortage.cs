namespace FantasyExploration.Engine;

public sealed partial class GameState
{
    public const double ShortageLimit = 135;
    public Dictionary<string, double> DeliveredGoods { get; internal set; } = new();

    private double Peak(GameObject item)
    {
        if (!item.HasTag(EverydayTag) || TradingTown is not { } town || TroubleHere is not { } c || IsSolved(c)) return 0;
        return c.But.Id switch
        {
            "road" when FreightTurns(town.Home, item.Blueprint) > 0 => .3,
            "nodig" when item.Category == "礦石" => .3,
            "dry" when item.Blueprint is "Wheat" or "ReedRoot" or "Banana" or "Mango" or "Papaya" or "ColdBerry" => .8,
            "empty" when item.Blueprint is "Wheat" or "Flour" => 1.6,
            _ => 0
        };
    }

    // 每一成一級，分成等重的幾段。先賣後買沿同一條價錢往回走。
    public static double Premium(double peak, double supplied)
    {
        int levels = (int)Math.Round(peak * 10);
        return (levels - Math.Floor(Math.Clamp(supplied, 0, ShortageLimit) * levels / ShortageLimit + 1e-9)) / 10;
    }

    public double Surcharge(GameObject item, double offset = 0) =>
        Peak(item) is > 0 and var peak ? Premium(peak, DeliveredGoods.GetValueOrDefault(MarketKey(item.Blueprint)) + offset) : 0;

    private void Supply(GameObject item, double change)
    {
        if (Peak(item) <= 0) return;
        string key = MarketKey(item.Blueprint);
        DeliveredGoods[key] = Math.Clamp(DeliveredGoods.GetValueOrDefault(key) + change, 0, ShortageLimit);
    }

    public string? ShortageNews()
    {
        if (TroubleHere is not { } trouble || IsSolved(trouble)) return null;
        foreach (var id in new[] { "Wheat", "Flour", "ReedRoot", "Banana", "Mango", "Papaya", "ColdBerry", "FishMeat",
            "Wood", "Flax", "Yarrow", "Aloe", "Mint", "Lemongrass", "LabradorTea", "Coal", "CopperOre", "TinOre", "IronOre", "SilverOre" })
        {
            var item = GameObjectFactory.Template(id)!;
            if (Surcharge(item) > Markdown(Received(id), MarketLimit)) return item.BaseName;
        }
        return null;
    }

    internal void SkipScarceStock(GameObject shop)
    {
        if (shop.GetPart<Inventory>() is not { } bag || TroubleHere == null) return;
        bag.Objects.RemoveAll(o => o.HasTag(Restocker.StockTag) && !o.HasTag(Restocker.LocalTag)
            && !o.IsImportant && Surcharge(o) > 0);
    }
}
