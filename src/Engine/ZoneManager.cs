namespace FantasyExploration.Engine;

// 管世界上所有的區（照 Qud 的 ZoneManager）：區用到才生成，生成用的種子由世界種子和區的編號決定，
// 所以同一個世界、同一區不管什麼時候生成都一樣；生成過的區留著（存檔時一起存），回去時原樣還在。
// 大小照 Qud：世界地圖 80×25 格，一格是 3×3 區；第 10 層是地表，11～49 是地下
public sealed class ZoneManager
{
    public const int MapWidth = Zone.Width, MapHeight = Zone.Height, ZonesPerCell = 3;
    public const int WorldWidth = MapWidth * ZonesPerCell, WorldHeight = MapHeight * ZonesPerCell;
    public const int MaxZ = 49;

    // 世界地圖整張都看得到，不管光線
    public const int WorldMapSight = 200;

    // 地表每一區有往下的樓梯的機率（Qud 的 StandardSurfaceGlobals）；村莊一定有（自訂，村長的任務要下去）
    public const int SurfaceStairsPercent = 5;

    private readonly Dictionary<string, Zone> zones = new();
    private readonly Lazy<CaveMaze> caves;
    private readonly HashSet<(int x, int y)> villages;
    private readonly Lazy<Terrains> terrains;
    private readonly Lazy<Roads> roads;

    // 世界的路網
    public Roads Roads => roads.Value;

    // 世界上的據點，與河流源頭的那一區
    private readonly Lazy<Lairs> lairs;
    public Lairs Lairs => lairs.Value;

    // 舊存檔裡沒有的據點（那裡早就去過了），跟著存檔走
    public HashSet<string> LostLairs { get; } = new();
    internal void LoseLair(Lair lair)
    {
        _ = Ruins;
        LostLairs.Add(lair.Id);
        Lairs.Remove(lair);
    }

    // 世界上的遺跡。避開據點，所以要在據點因為舊存檔拿掉之前排好（LoseLair）
    private readonly Lazy<Ruins> ruins;
    public Ruins Ruins => ruins.Value;

    // 舊存檔裡沒有的遺跡，跟著存檔走
    public HashSet<string> LostRuins { get; } = new();
    internal void LoseRuin(Ruin ruin)
    {
        LostRuins.Add(ruin.Id);
        Ruins.Remove(ruin);
    }

    // 遺跡在這一層的階級（照 Qud 的 ZoneTierOverride）：整座都是那一階，不管多深。不是遺跡是 null
    public Ruin? RuinLevel(int wx, int wy, int z) => z >= Zone.SurfaceZ && z <= Zone.SurfaceZ + Ruins.MostBelow && Ruins.At(wx, wy) is { } ruin && z <= ruin.Bottom ? ruin : null;

    public IEnumerable<(int x, int y)> RiverSources => terrains.Value.RiverSources.Select(c => (c.x * ZonesPerCell + 1, c.y * ZonesPerCell + 1));

    // 某一區的地形（藍圖名）
    public string TerrainAt(int wx, int wy) => terrains.Value.At(wx / ZonesPerCell, wy / ZonesPerCell);
    public int SurfaceTierAt(int wx, int wy) => Terrains.Number(TerrainAt(wx, wy), "Tier");

    public int WorldSeed { get; }
    public IReadOnlyDictionary<string, Zone> Zones => zones;

    // 有村莊的區，開局的那個在第一個
    public IReadOnlyList<(int x, int y)> Villages { get; }

    // 剛到坑洞那一格、還沒往下掉的東西（GameState.SettleFalls）
    internal Queue<GameObject> Falling { get; } = new();

    // 現在玩的這一局（GameState 建好時設定），零件要寫訊息、給經驗時用
    public GameState? Game { get; internal set; }

    public ZoneManager(int worldSeed)
    {
        WorldSeed = worldSeed;
        caves = new(() => new CaveMaze(WorldWidth, WorldHeight, MaxZ - Zone.SurfaceZ, ZoneSeed(0, 0, 0, 3)));
        terrains = new(() => new Terrains(ZoneSeed(0, 0, 0, 10)));
        Villages = PlaceVillages();
        villages = Villages.ToHashSet();
        roads = new(() => new Roads(ZoneSeed(0, 0, 0, 20), TerrainAt, Villages));
        lairs = new(() => new Lairs(this, ZoneSeed(0, 0, 0, 24)));
        ruins = new(() => new Ruins(this, ZoneSeed(0, 0, 0, 25)));
    }

    // 第 z 層是第幾階（照 Qud 的 Zone.NewTier）：第 16 層以下是 2＋（層數−16）÷5，最高 8；
    // 以上照地表的地形
    public static int TierAt(int z, int surface = 1) => z < 16 ? surface : Math.Min(8, 2 + (z - 16) / 5);

    public static string MakeId(int wx, int wy, int z) => $"{wx}.{wy}.{z}";

    public static bool Exists(int wx, int wy, int z) =>
        wx >= 0 && wy >= 0 && wx < WorldWidth && wy < WorldHeight && z >= Zone.SurfaceZ && z <= MaxZ;

    public Zone GetZone(int wx, int wy, int z)
    {
        if (!Exists(wx, wy, z)) throw new ArgumentOutOfRangeException(nameof(z), $"世界外的區 {MakeId(wx, wy, z)}");
        if (zones.TryGetValue(MakeId(wx, wy, z), out var zone)) return zone;
        var rng = new Random(ZoneSeed(wx, wy, z, 0));
        zone = z == Zone.SurfaceZ ? ZoneBuilder.Surface(this, wx, wy, rng) : ZoneBuilder.Cave(this, wx, wy, z, rng);
        zone.TierOverride = RuinLevel(wx, wy, z)?.Tier;
        Provisions.Place(this, zone);
        Restore(zone);
        return zone;
    }

    // 世界地圖：也是一區，一格是一塊 3×3 區的地形（照 Qud 的 JoppaWorld 區）
    public Zone WorldMap
    {
        get
        {
            if (zones.TryGetValue(MakeId(-1, -1, Zone.WorldMapZ), out var map)) return map;
            map = new Zone { WX = -1, WY = -1, Z = Zone.WorldMapZ, Name = "世界地圖", SightRadius = WorldMapSight };
            DrawTerrain(map);
            Restore(map);
            return map;
        }
    }

    // 鋪上每一格的地形；已經有的先拿掉（舊存檔只有草原）
    internal void DrawTerrain(Zone map)
    {
        foreach (var o in map.AllObjects().Where(o => o.HasPart<TerrainTravel>()).ToList()) map.Remove(o);
        for (var x = 0; x < MapWidth; x++)
            for (var y = 0; y < MapHeight; y++)
            {
                map.Add(GameObjectFactory.Create(terrains.Value.At(x, y)), x, y);
                map.Seen[x, y] = true;
            }
    }

    // 村莊數量照 Qud：地表約 28 個，上下浮動兩成；一塊地形最多一個，在正中央那一區。
    // 自訂：開局的村莊在世界正中央；其他的不管地形平均撒
    private List<(int x, int y)> PlaceVillages()
    {
        var rng = new Random(ZoneSeed(0, 0, 0, 2));
        var cells = new List<(int x, int y)> { (MapWidth / 2, MapHeight / 2) };
        var count = (int)Math.Round(28 * rng.Next(80, 121) / 100.0);
        while (cells.Count <= count)
        {
            var cell = (rng.Next(MapWidth), rng.Next(MapHeight));
            if (!cells.Contains(cell)) cells.Add(cell);
        }
        return cells.Select(c => (c.x * ZonesPerCell + 1, c.y * ZonesPerCell + 1)).ToList();
    }

    public bool IsVillage(int wx, int wy) => villages.Contains((wx, wy));

    public string PlaceName(int wx, int wy, int z = Zone.SurfaceZ) => IsVillage(wx, wy) ? "村莊" : RuinLevel(wx, wy, z)?.Name ?? GameObjectFactory.NameOf(TerrainAt(wx, wy));

    // 收進一區（剛生成的，或讀檔放回來的）
    public void Restore(Zone zone)
    {
        zone.World = this;
        zones[zone.Id] = zone;
    }

    // ---- 上下與隔壁怎麼通 ----

    // 據點與遺跡一路通到最底層
    public bool HasStairsDown(int wx, int wy, int z) => Exists(wx, wy, z) && z < MaxZ && (z < Zone.SurfaceZ + Lairs.MostBelow && z < Lairs.At(wx, wy)?.Bottom || z < RuinLevel(wx, wy, z)?.Bottom || (z == Zone.SurfaceZ
        ? IsVillage(wx, wy) || new Random(ZoneSeed(wx, wy, z, 4)).Next(100) < SurfaceStairsPercent
        : CaveExits(wx, wy, z).HasFlag(CaveMaze.Exits.Down)));

    public CaveMaze.Exits CaveExits(int wx, int wy, int z) => caves.Value.At(wx, wy, z - Zone.SurfaceZ - 1);

    // 從第 z 層往下的樓梯在哪一格（下一層往上的樓梯在同一格）
    public (int x, int y) StairsDownPosition(int wx, int wy, int z)
    {
        if (RuinLevel(wx, wy, z) is { } ruin) return RuinBuilder.StairsAt(this, ruin, z);
        var rng = new Random(ZoneSeed(wx, wy, z, 1));
        return (rng.Next(4, Zone.Width - 4), rng.Next(3, Zone.Height - 3));
    }

    // 地下一區所有的出入口：上下樓梯，以及通到隔壁區的洞口（位置由兩區之間的邊界決定，兩邊算出來一樣；範圍照 Qud）
    public List<(int x, int y)> CaveOpenings(int wx, int wy, int z)
    {
        var points = new List<(int x, int y)>();
        if (HasStairsDown(wx, wy, z - 1)) points.Add(StairsDownPosition(wx, wy, z - 1));
        if (HasStairsDown(wx, wy, z)) points.Add(StairsDownPosition(wx, wy, z));
        var exits = CaveExits(wx, wy, z);
        int MouthX(int y) => new Random(ZoneSeed(wx, y, z, 5)).Next(10, 70);
        int MouthY(int x) => new Random(ZoneSeed(x, wy, z, 6)).Next(5, 20);
        if (exits.HasFlag(CaveMaze.Exits.North)) points.Add((MouthX(wy), 0));
        if (exits.HasFlag(CaveMaze.Exits.South)) points.Add((MouthX(wy + 1), Zone.Height - 1));
        if (exits.HasFlag(CaveMaze.Exits.West)) points.Add((0, MouthY(wx)));
        if (exits.HasFlag(CaveMaze.Exits.East)) points.Add((Zone.Width - 1, MouthY(wx + 1)));
        return points;
    }

    // 不能用 HashCode.Combine：它每次開遊戲的結果都不一樣
    public int ZoneSeed(int wx, int wy, int z, int salt) => unchecked(
        WorldSeed * 73856093 ^ wx * 19349663 ^ wy * 83492791 ^ z * 50331653 ^ salt * 1000003);
}
