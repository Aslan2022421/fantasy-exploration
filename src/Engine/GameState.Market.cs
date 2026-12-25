namespace FantasyExploration.Engine;

// 冒險者跟市集：知不知道、世界地圖上的標記
public sealed partial class GameState
{
    // 日誌與世界地圖標記用的代號
    private const string MarketKind = "Market";

    // 去過九區裡的任何一區就知道；還不知道的，走路經過會發現，機率跟村莊一樣（WorldStep）
    public bool KnowsMarket => World.Market is { } market && market.Zones.Any(z => VisitedZone(z.x, z.y));

    private IEnumerable<KnownPlace> MarketPlace()
    {
        if (!KnowsMarket) yield break;
        var (x, y) = World.Market!.Landing;
        yield return new KnownPlace(PlaceId(MarketKind, x, y), Market.Name, Market.Name, x, y, Been: true, IsMarked(MarketKind, x, y));
    }

    // 知道了（而且日誌裡沒有取消標記）就把那一格換成有說明的市集，不然是原本的地形
    private void MarkMarket(Zone map)
    {
        if (World.Market is not { } market) return;
        var (x, y) = market.Cell;
        var wanted = MarketPlace().Any(p => p.Marked) ? Market.MapBlueprint : World.TerrainAt(market.Landing.x, market.Landing.y);
        var old = map.ObjectsAt(x, y).First(o => o.HasPart<TerrainTravel>());
        if (old.Blueprint == wanted) return;
        map.Remove(old);
        map.Add(GameObjectFactory.Create(wanted), x, y);
    }
}
