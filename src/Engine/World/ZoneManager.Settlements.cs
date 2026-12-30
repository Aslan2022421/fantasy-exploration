namespace FantasyExploration.Engine;

// 一區屬於哪個聚落、是房子、市集還是郊外（大小與排法在 Settlements）
public sealed partial class ZoneManager
{
    // AnyName 是泛稱，不知道是哪一種時用
    public const string AnyName = "聚落", MarketName = "市集";

    // 這一區所在的聚落是哪一種，連郊外；不在聚落裡是泛稱
    public string KindName(int wx, int wy) => SettlementAt(wx, wy)?.KindName ?? AnyName;

    // 說話時怎麼叫那個聚落：村莊說「村子」，其他照種類說
    public string SpokenKind(int wx, int wy) => SettlementAt(wx, wy) is { Kind: SettlementKind.Village } ? "村子" : KindName(wx, wy);

    // 蓋要地、要塞用自己的亂數
    private const int StrongholdSalt = 46;

    // 村莊數量照 Qud：地表約 28 個，上下浮動兩成；一塊地形最多一個，在正中央那一區。
    // 開局的村莊在世界挑好的那一格（Homeland）；其他的挑適合住人的地方（SettlementSites），不放在水裡與走不到的地方
    // R23：廢墟、蘑菇林、古城、水晶地不放聚落（總數不變）
    private static readonly string[] NoVillages = { "WorldRuins", "WorldFungalForest", "WorldAncientCity", "WorldCrystalLand" };

    private Strongholds PlaceVillages()
    {
        var rng = new Random(ZoneSeed(0, 0, 0, 2));
        var count = (int)Math.Round(28 * rng.Next(80, 121) / 100.0);
        bool Allowed((int x, int y) c) => !NoVillages.Contains(terrains.Value.At(c.x, c.y)) && terrains.Value.CanReach(c.x, c.y);
        var homes = SettlementSites.Pick(terrains.Value, count, Allowed, rng).Select(CenterOf).ToList();
        return new Strongholds(terrains.Value, Nations, homes, new Roads(ZoneSeed(0, 0, 0, 20), TerrainAt, homes), Allowed, new Random(ZoneSeed(0, 0, 0, StrongholdSalt)));
    }

    // 世界地圖那一格正中央的那一區
    internal static (int x, int y) CenterOf((int x, int y) cell) => (cell.x * ZonesPerCell + 1, cell.y * ZonesPerCell + 1);

    public bool IsVillage(int wx, int wy) => (villages ??= Villages.ToHashSet()).Contains((wx, wy));

    // 地下只有中心那一區照聚落的種類叫
    public string PlaceName(int wx, int wy, int z = Zone.SurfaceZ) => IsVillage(wx, wy) ? KindName(wx, wy)
        : z == Zone.SurfaceZ && MarketHome(wx, wy) != null ? MarketName
        : z == Zone.SurfaceZ && HasHouses(wx, wy) ? KindName(wx, wy)
        : RuinLevel(wx, wy, z)?.Name ?? (z == Zone.SurfaceZ && SettlementAt(wx, wy) != null ? $"{KindName(wx, wy)}郊外" : GameObjectFactory.NameOf(TerrainAt(wx, wy)));

    // 第一次問到才算
    private Settlements? settlements;

    // 這一區在哪個聚落的範圍裡（連郊外）；不在是 null
    public Settlement? SettlementAt(int wx, int wy)
    {
        if (!Exists(wx, wy, Zone.SurfaceZ)) return null;
        var home = (x: wx / ZonesPerCell * ZonesPerCell + 1, y: wy / ZonesPerCell * ZonesPerCell + 1);
        if (!IsVillage(home.x, home.y)) return null;
        return (settlements ??= new Settlements(this)).Of(home);
    }

    // 有建築的區是哪個聚落的（給中心那一區）；郊外與野外是 null
    public (int x, int y)? HomeOf(int wx, int wy) =>
        SettlementAt(wx, wy) is { } s && s.Zones.Contains((wx, wy)) ? s.Home : null;

    // 這一區是哪個聚落的市集；不是市集是 null（R21：大的聚落可能有 1～2 區市集）
    public (int x, int y)? MarketHome(int wx, int wy) =>
        SettlementAt(wx, wy) is { } s && s.Markets.Contains((wx, wy)) ? s.Home : null;

    // 有房子的區：中心，以及大聚落多出來的
    public bool HasHouses(int wx, int wy) => HomeOf(wx, wy) != null && MarketHome(wx, wy) == null;

    // 同一個聚落裡，隔壁哪幾邊也有建築；路從這幾邊接過去
    public Roads.Sides StreetsAt(int wx, int wy) => HomeOf(wx, wy) is not { } home ? Roads.Sides.None
        : Roads.Ways.Where(w => HomeOf(wx + w.DX, wy + w.DY) == home).Aggregate(Roads.Sides.None, (s, w) => s | w.Side);
}
