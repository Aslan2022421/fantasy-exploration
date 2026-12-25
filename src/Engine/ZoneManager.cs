namespace FantasyExploration.Engine;

// 管世界上所有的區（照 Qud 的 ZoneManager）：區用到才生成，生成用的種子由世界種子和區的編號決定，
// 所以同一個世界、同一區不管什麼時候生成都一樣；生成過的區留著（存檔時一起存），回去時原樣還在。
// 大小照 Qud：世界地圖 80×25 格，一格是 3×3 區；第 10 層是地表，11～49 是地下
public sealed partial class ZoneManager
{
    public const int MapWidth = Zone.Width, MapHeight = Zone.Height, ZonesPerCell = 3;
    public const int WorldWidth = MapWidth * ZonesPerCell, WorldHeight = MapHeight * ZonesPerCell;
    public const int MaxZ = 49;

    // 世界地圖整張都看得到，不管光線
    public const int WorldMapSight = 200;

    // 地表每一區有往下的樓梯的機率（Qud 的 StandardSurfaceGlobals）。村莊沒有，洞口在村外的另一區（VillageCave）
    public const int SurfaceStairsPercent = 5;

    // 挑村莊洞口用的亂數（跟其他用途分開）
    private const int VillageCaveSalt = 30;

    private readonly Dictionary<string, Zone> zones = new();
    private readonly Lazy<CaveMaze> caves;
    private readonly HashSet<(int x, int y)> villages;
    private readonly Lazy<Terrains> terrains;
    private readonly Lazy<Roads> roads;

    // 世界的路網
    public Roads Roads => roads.Value;

    // 世界上的種族與國家
    private readonly Lazy<Nations> nations;
    public Nations Nations => nations.Value;
    public Nation NationAt(int wx, int wy) => Nations.At(wx / ZonesPerCell, wy / ZonesPerCell);

    // 開局前填好的空格，據點、村莊、歷史、書都照它設置。第 41 版以前的存檔沒有，照原來的樣子（Plain 跟著存檔走）
    private readonly Lazy<WorldCards> cards;
    public WorldCards? Cards => Plain ? null : cards.Value;
    public bool Plain { get; internal set; }

    // 現在各國的歷史；舊存檔的世界沒有
    private readonly Lazy<NationHistory> history;
    public NationHistory? History => Plain ? null : history.Value;

    // 這個世界全部的史事：遺跡、古國、現在的國家
    public IEnumerable<Fact> Facts => Ruins.Facts.Concat(History?.Facts ?? Array.Empty<Fact>());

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

    // 舊存檔裡樓梯還在村子底下的村莊（區的編號「wx.wy」），跟著存檔走。其他村莊的洞口都在村外
    public HashSet<string> OldVillages { get; } = new();

    // 算過的村莊格局（VillagePlan.Of），不用存檔
    internal Dictionary<(int x, int y, bool plain), VillagePlan> VillagePlans { get; } = new();

    // 每個村莊的洞口在哪一區（照 Villages 的順序算，同一個種子每次一樣；問到才開始算，算過就留著）
    private readonly Dictionary<(int x, int y), (int x, int y)> villageCaves = new();
    private int villageCavesDone;
    private bool pickingCaves;

    // 正在試算洞口那一區的樓梯時，把那一區當成有樓梯（生成地表時開路要用）
    private (int x, int y)? forcedStairs;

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
        nations = new(() => new Nations(ZoneSeed(0, 0, 0, 32), terrains.Value.At));
        cards = new(() => new WorldCards(this));
        history = new(() => new NationHistory(this));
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
        // 市集沒有水池，也不長水邊的植物
        var market = z == Zone.SurfaceZ && MarketHome(wx, wy) != null;
        if (!market) Provisions.Place(this, zone);
        if (z == Zone.SurfaceZ && !market && !IsVillage(wx, wy)) PlantBuilder.PlaceBank(zone, TerrainAt(wx, wy), new Random(ZoneSeed(wx, wy, z, PlantBuilder.BankSalt)));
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

    public string PlaceName(int wx, int wy, int z = Zone.SurfaceZ) => IsVillage(wx, wy) ? "村莊" : z == Zone.SurfaceZ && MarketHome(wx, wy) != null ? MarketName : RuinLevel(wx, wy, z)?.Name ?? GameObjectFactory.NameOf(TerrainAt(wx, wy));

    // 收進一區（剛生成的，或讀檔放回來的）
    public void Restore(Zone zone)
    {
        zone.World = this;
        zones[zone.Id] = zone;
        foreach (var c in zone.Creatures) WaterEffect.Sync(c);
    }

    // ---- 上下與隔壁怎麼通 ----

    // 據點與遺跡一路通到最底層。市集沒有往下的樓梯。地表的樓梯：舊存檔的村莊維持在村子底下，其他村莊的洞口在自己那一區，其他區照機率
    public bool HasStairsDown(int wx, int wy, int z) => Exists(wx, wy, z) && z < MaxZ && (z < Zone.SurfaceZ + Lairs.MostBelow && z < Lairs.At(wx, wy)?.Bottom || z < RuinLevel(wx, wy, z)?.Bottom || (z == Zone.SurfaceZ
        ? forcedStairs == (wx, wy) || IsOldVillage(wx, wy) || IsVillageCave(wx, wy)
          || (!IsVillage(wx, wy) && new Random(ZoneSeed(wx, wy, z, 4)).Next(100) < SurfaceStairsPercent && MarketHome(wx, wy) == null)
        : CaveExits(wx, wy, z).HasFlag(CaveMaze.Exits.Down)));

    public bool IsOldVillage(int wx, int wy) => OldVillages.Contains($"{wx}.{wy}");

    // 村莊的洞口在哪一區：相鄰 8 區裡由世界種子挑一區。不是村莊、舊存檔維持原樣的村莊、或世界外是 null
    public (int x, int y)? VillageCave(int wx, int wy)
    {
        EnsureVillageCaves();
        return villageCaves.TryGetValue((wx, wy), out var cave) ? cave : null;
    }

    // 這一區是不是某個村莊的洞口
    public bool IsVillageCave(int wx, int wy)
    {
        EnsureVillageCaves();
        return villageCaves.ContainsValue((wx, wy));
    }

    // OldVillages 改了之後，洞口要重挑
    internal void ForgetVillageCaves()
    {
        villageCaves.Clear();
        villageCavesDone = 0;
    }

    private void EnsureVillageCaves()
    {
        if (pickingCaves) return;
        pickingCaves = true;
        try
        {
            while (villageCavesDone < Villages.Count)
            {
                var v = Villages[villageCavesDone];
                if (!IsOldVillage(v.x, v.y)) villageCaves[v] = PickVillageCave(v);
                villageCavesDone++;
            }
        }
        finally { pickingCaves = false; }
    }

    // 避開據點、遺跡、別的村莊、世界外面；河湖珊瑚礁、洞口走不到邊緣、別的村莊挑過的排後面。
    // 8 區都不行時往外再找（整圈都是據點、遺跡或村莊幾乎不會發生，還是要永遠找得到）
    private (int x, int y) PickVillageCave((int x, int y) v)
    {
        var rng = new Random(ZoneSeed(v.x, v.y, Zone.SurfaceZ, VillageCaveSalt));
        var taken = villageCaves.Values.ToHashSet();
        for (var r = 1; ; r++)
        {
            var ring = (from dx in Enumerable.Range(-r, 2 * r + 1) from dy in Enumerable.Range(-r, 2 * r + 1)
                where Math.Max(Math.Abs(dx), Math.Abs(dy)) == r select (x: v.x + dx, y: v.y + dy))
                .Where(p => !IsVillage(p.x, p.y)).OrderBy(_ => rng.Next()).ToList();
            var valid = ring.Where(p => Exists(p.x, p.y, Zone.SurfaceZ) && Lairs.At(p.x, p.y) == null && Ruins.At(p.x, p.y) == null).ToList();
            foreach (var p in valid.OrderBy(p => (WetLand(p.x, p.y) ? 1 : 0) + (taken.Contains(p) ? 1 : 0)))
                if (StairsReachEdge(p.x, p.y)) return p;
            if (valid.Count > 0) return valid[0];
        }
    }

    // 河、湖、珊瑚礁的地形
    private bool WetLand(int wx, int wy) => TerrainAt(wx, wy) is TerrainFeatures.River or TerrainFeatures.Lake or TerrainFeatures.Reef;

    // 洞口那一區的樓梯走得到區的邊緣：先當成那一區有樓梯生成一次（生成時會開路通到四邊）
    private bool StairsReachEdge(int wx, int wy)
    {
        var (sx, sy) = StairsDownPosition(wx, wy, Zone.SurfaceZ);
        forcedStairs = (wx, wy);
        try
        {
            var zone = ZoneBuilder.Surface(this, wx, wy, new Random(ZoneSeed(wx, wy, Zone.SurfaceZ, 0)));
            var reach = ZoneBuilder.Reachable(zone, sx, sy);
            return Enumerable.Range(0, Zone.Width).Any(x => reach[x, 0] || reach[x, Zone.Height - 1])
                || Enumerable.Range(0, Zone.Height).Any(y => reach[0, y] || reach[Zone.Width - 1, y]);
        }
        finally { forcedStairs = null; }
    }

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
