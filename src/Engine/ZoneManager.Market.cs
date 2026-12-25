namespace FantasyExploration.Engine;

public sealed partial class ZoneManager
{
    // 世界上的市集，排在村莊、據點、遺跡、路的後面。正在排的時候、第 46 版以前的存檔（NoMarket 跟著存檔走）是 null
    private readonly Lazy<Market?> market;
    private bool placingMarket;
    public Market? Market => NoMarket || placingMarket ? null : market.Value;
    public bool NoMarket { get; init; }

    private Market? PlaceMarket()
    {
        placingMarket = true;
        try { return Market.Place(this, roads.Value); }
        finally { placingMarket = false; }
    }
}
