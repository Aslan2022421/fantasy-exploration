namespace FantasyExploration.Engine;

// 一區屬於哪個聚落、是房子、市集還是郊外（大小與排法在 Settlements）
public sealed partial class ZoneManager
{
    public const string VillageName = "村莊", MarketName = "市集", OutskirtsName = "村莊郊外";

    // 村莊數量照 Qud：地表約 28 個，上下浮動兩成；一塊地形最多一個，在正中央那一區。
    // 自訂：開局的村莊在世界挑好的那一格（Homeland）；其他的不管地形平均撒，不放在海裡與走不到的地方
    // R23：廢墟、蘑菇林、古城、水晶地不放聚落（總數不變，抽到這些地形就重抽）
    private static readonly string[] NoVillages = { "WorldRuins", "WorldFungalForest", "WorldAncientCity", "WorldCrystalLand" };

    private List<(int x, int y)> PlaceVillages()
    {
        var rng = new Random(ZoneSeed(0, 0, 0, 2));
        var cells = new List<(int x, int y)> { terrains.Value.Home };
        var count = (int)Math.Round(28 * rng.Next(80, 121) / 100.0);
        while (cells.Count <= count)
        {
            var cell = (x: rng.Next(MapWidth), y: rng.Next(MapHeight));
            if (cells.Contains(cell)) continue;
            var land = terrains.Value.At(cell.x, cell.y);
            if (NoVillages.Contains(land) || TerrainFeatures.IsSea(land) || !terrains.Value.CanReach(cell.x, cell.y)) continue;
            cells.Add(cell);
        }
        return cells.Select(c => (c.x * ZonesPerCell + 1, c.y * ZonesPerCell + 1)).ToList();
    }

    public bool IsVillage(int wx, int wy) => villages.Contains((wx, wy));

    // 地下只有聚落中心那一區叫村莊
    public string PlaceName(int wx, int wy, int z = Zone.SurfaceZ) => IsVillage(wx, wy) ? VillageName
        : z == Zone.SurfaceZ && MarketHome(wx, wy) != null ? MarketName
        : z == Zone.SurfaceZ && HasHouses(wx, wy) ? VillageName
        : RuinLevel(wx, wy, z)?.Name ?? (z == Zone.SurfaceZ && SettlementAt(wx, wy) != null ? OutskirtsName : GameObjectFactory.NameOf(TerrainAt(wx, wy)));

    // 舊存檔裡維持野外、不蓋聚落的區（「x.y」）：已經生成過、有據點或遺跡、或是村子的洞口。跟著存檔走
    public HashSet<string> OldWilds { get; } = new();

    // 舊存檔裡市集占好幾區時就生成過的市集，照舊是市集；跟著存檔走
    public HashSet<string> OldMarkets { get; } = new();

    // 舊存檔的據點只避開開局村那一格，不避開其他聚落的郊外；整批據點由種子決定，要照當時的規則算才會一樣。跟著存檔走
    public bool OldLairSpots { get; internal set; }

    // 第一次問到才算；OldWilds、OldMarkets 改了之後要重算
    private Settlements? settlements;
    internal void ForgetSettlements() => settlements = null;

    // 這一區在哪個聚落的範圍裡（連郊外）；不在是 null。第 41 版以前的世界（Plain）都是小的
    public Settlement? SettlementAt(int wx, int wy)
    {
        if (!Exists(wx, wy, Zone.SurfaceZ)) return null;
        var home = (x: wx / ZonesPerCell * ZonesPerCell + 1, y: wy / ZonesPerCell * ZonesPerCell + 1);
        if (!IsVillage(home.x, home.y)) return null;
        return Plain ? Settlement.Small(home) : (settlements ??= new Settlements(this, p => OldWilds.Contains($"{p.x}.{p.y}") || OldMarkets.Contains($"{p.x}.{p.y}"))).Of(home);
    }

    // 有建築的區是哪個聚落的（給中心那一區）；郊外與野外是 null
    public (int x, int y)? HomeOf(int wx, int wy) =>
        SettlementAt(wx, wy) is { } s && (s.Zones.Contains((wx, wy)) || OldMarkets.Contains($"{wx}.{wy}")) ? s.Home : null;

    // 這一區是哪個聚落的市集；不是市集是 null（R21：大的聚落可能有 1～2 區市集）
    public (int x, int y)? MarketHome(int wx, int wy) =>
        SettlementAt(wx, wy) is { } s && (s.Markets.Contains((wx, wy)) || OldMarkets.Contains($"{wx}.{wy}")) ? s.Home : null;

    // 有房子的區：中心，以及大聚落多出來的
    public bool HasHouses(int wx, int wy) => HomeOf(wx, wy) != null && MarketHome(wx, wy) == null;

    // 同一個聚落裡，隔壁哪幾邊也有建築；路從這幾邊接過去
    public Roads.Sides StreetsAt(int wx, int wy) => HomeOf(wx, wy) is not { } home ? Roads.Sides.None
        : Roads.Ways.Where(w => HomeOf(wx + w.DX, wy + w.DY) == home).Aggregate(Roads.Sides.None, (s, w) => s | w.Side);
}
