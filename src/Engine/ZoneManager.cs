namespace FantasyExploration.Engine;

// 管世界上所有的區（照 Qud 的 ZoneManager）：區用到才生成，生成用的種子由世界種子和區的編號決定，
// 所以同一個世界、同一區不管什麼時候生成都一樣；生成過的區留著（存檔時一起存），回去時原樣還在。
// 世界現在是 WorldWidth×WorldHeight 區的地表，每區底下一層洞穴；走出地圖邊緣到隔壁區
public sealed class ZoneManager
{
    public const int WorldWidth = 9;
    public const int WorldHeight = 9;
    public const int MaxZ = Zone.SurfaceZ + 1;

    private readonly Dictionary<string, Zone> zones = new();

    public int WorldSeed { get; }
    public IReadOnlyDictionary<string, Zone> Zones => zones;

    // 現在玩的這一局（GameState 建好時設定），零件要寫訊息、給經驗時用
    public GameState? Game { get; internal set; }

    public ZoneManager(int worldSeed) => WorldSeed = worldSeed;

    // 第 z 層是第幾階（照 Qud 的 Zone.NewTier）：第 16 層以下是 2＋（層數−16）÷5，最高 8；
    // 以上照地形，草原是 1
    public static int TierAt(int z) => z < 16 ? 1 : Math.Min(8, 2 + (z - 16) / 5);

    public static string MakeId(int wx, int wy, int z) => $"{wx}.{wy}.{z}";

    public static bool Exists(int wx, int wy, int z) =>
        wx >= 0 && wy >= 0 && wx < WorldWidth && wy < WorldHeight && z >= Zone.SurfaceZ && z <= MaxZ;

    public Zone GetZone(int wx, int wy, int z)
    {
        if (!Exists(wx, wy, z)) throw new ArgumentOutOfRangeException(nameof(z), $"世界外的區 {MakeId(wx, wy, z)}");
        var id = MakeId(wx, wy, z);
        if (zones.TryGetValue(id, out var zone)) return zone;
        var rng = new Random(ZoneSeed(wx, wy, z, 0));
        zone = z == Zone.SurfaceZ ? ZoneBuilder.Surface(this, wx, wy, rng) : ZoneBuilder.Cave(this, wx, wy, z, rng);
        Restore(zone);
        return zone;
    }

    // 哪幾區是村莊：世界中央（開局）一定是，其他約十分之一，緊鄰中央的不算
    public bool IsVillage(int wx, int wy)
    {
        int dx = Math.Abs(wx - WorldWidth / 2), dy = Math.Abs(wy - WorldHeight / 2);
        if (dx == 0 && dy == 0) return true;
        return Math.Max(dx, dy) > 1 && new Random(ZoneSeed(wx, wy, 0, 2)).Next(10) == 0;
    }

    public string PlaceName(int wx, int wy) => IsVillage(wx, wy) ? "村莊" : "草原";

    // 收進一區（剛生成的，或讀檔放回來的）
    public void Restore(Zone zone)
    {
        zone.World = this;
        zones[zone.Id] = zone;
    }

    // 從第 z 層往下的樓梯在哪一格（下一層往上的樓梯在同一格）
    public (int x, int y) StairsDownPosition(int wx, int wy, int z)
    {
        var rng = new Random(ZoneSeed(wx, wy, z, 1));
        return (rng.Next(4, Zone.Width - 4), rng.Next(3, Zone.Height - 3));
    }

    // 不能用 HashCode.Combine：它每次開遊戲的結果都不一樣
    public int ZoneSeed(int wx, int wy, int z, int salt) => unchecked(
        WorldSeed * 73856093 ^ wx * 19349663 ^ wy * 83492791 ^ z * 50331653 ^ salt * 1000003);
}
