namespace FantasyExploration.Engine;

public sealed record SeenPrice(string Town, string Goods, long Ticks, double Buy, double Sell);

public sealed partial class GameState
{
    public Dictionary<string, SeenPrice> SeenPrices { get; internal set; } = new();

    // 只抄下交易清單裡上次看得到的貨。開日誌不重算遠方的價格。
    public void RememberPrices(GameObject trader)
    {
        if (trader.IsCompanion || TradingTown is not { } town || trader.GetPart<Inventory>() is not { } bag) return;
        var (x, y) = town.Home;
        string place = World.TownName(x, y);
        foreach (var item in bag.Objects.Concat(Bag.Objects.Where(CanSell)).Where(o => o.HasTag(EverydayTag)).DistinctBy(o => o.Blueprint))
            SeenPrices[$"{x},{y}/{item.Blueprint}"] = new(place, item.BaseName, Now.Ticks, BuyPrice(item, trader), SellPrice(item, trader));
    }
}
