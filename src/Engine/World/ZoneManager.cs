namespace FantasyExploration.Engine;

// 管世界上所有的區（照 Qud 的 ZoneManager）：區用到才生成，生成用的種子由世界種子和區的編號決定，
// 所以同一個世界、同一區不管什麼時候生成都一樣；生成過的區留著（存檔時一起存），回去時原樣還在。
// 大小照 Qud：世界地圖 80×25 格，一格是 3×3 區；第 10 層是地表，11～49 是地下，第 9 層是旅店的二樓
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
    private HashSet<(int x, int y)>? villages;
    private readonly Lazy<Terrains> terrains;

    // 要地與要塞；要先有一般聚落、路、隘口與渡口才蓋得了，所以那幾樣都從這裡拿
    private readonly Lazy<Strongholds> strongholds;
    public Strongholds Strongholds => strongholds.Value;

    // 世界的路網
    public Roads Roads => Strongholds.Roads;

    // 路經過的隘口與大河渡口
    public Passages Passages => Strongholds.Passages;

    // 世界上的種族與國家
    private readonly Lazy<Nations> nations;
    public Nations Nations => nations.Value;
    public Nation NationAt(int wx, int wy) => Nations.At(wx / ZonesPerCell, wy / ZonesPerCell);

    // 開局前填好的空格，據點、村莊、歷史、書都照它設置
    private readonly Lazy<WorldCards> cards;
    public WorldCards Cards => cards.Value;

    // 現在各國的歷史
    private readonly Lazy<NationHistory> history;
    public NationHistory History => history.Value;

    // 這個世界全部的史事：遺跡、古國、現在的國家
    public IEnumerable<Fact> Facts => Ruins.Facts.Concat(History.Facts);

    // 世界上的據點，與河流源頭的那一區
    private readonly Lazy<Lairs> lairs;
    public Lairs Lairs => lairs.Value;

    // 世界上的遺跡。避開據點，所以在據點之後排
    private readonly Lazy<Ruins> ruins;
    public Ruins Ruins => ruins.Value;

    // 算過的村莊格局（VillagePlan.Of），不用存檔
    internal Dictionary<(int x, int y), VillagePlan> VillagePlans { get; } = new();
    internal VillagePlan KeepPlan(int x, int y, VillagePlan plan) => VillagePlans[(x, y)] = plan;

    // 每個村莊的洞口在哪一區（同一個種子每次一樣，跟先問哪個村莊無關）；沒有洞口的記 null。
    // 挑一個要把候選的區整個生成一次，所以問到哪個村莊才算哪個，算過就留著
    private readonly Dictionary<(int x, int y), (int x, int y)?> villageCaves = new();
    private bool pickingCaves;

    // 正在試算洞口那一區的樓梯時，把那一區當成有樓梯（生成地表時開路要用）
    private (int x, int y)? forcedStairs;

    // 遺跡在這一層的階級（照 Qud 的 ZoneTierOverride）：整座都是那一階，不管多深。不是遺跡是 null
    public Ruin? RuinLevel(int wx, int wy, int z) => z >= Zone.SurfaceZ && z <= Zone.SurfaceZ + Ruins.MostBelow && Ruins.At(wx, wy) is { } ruin && z <= ruin.Bottom ? ruin : null;

    public IEnumerable<(int x, int y)> RiverSources => terrains.Value.RiverSources.Select(c => (c.x * ZonesPerCell + 1, c.y * ZonesPerCell + 1));

    // 某一區的地形（藍圖名）
    public string TerrainAt(int wx, int wy) => terrains.Value.At(wx / ZonesPerCell, wy / ZonesPerCell);
    // 住著哪種地形的生物，階級也照它：近處的水照岸邊的地形，其他跟 TerrainAt 一樣
    public string WildAt(int wx, int wy) => terrains.Value.WildAt(wx / ZonesPerCell, wy / ZonesPerCell);
    public int SurfaceTierAt(int wx, int wy) => Terrains.Number(WildAt(wx, wy), "Tier");

    // 從開局村走不走得到那一區。走不到的地方（深海、海中的小島）不放要玩家去的東西
    public bool CanReach(int wx, int wy) => terrains.Value.CanReach(wx / ZonesPerCell, wy / ZonesPerCell);

    // 這個世界的地圖，給量測與畫圖用
    public Terrains Terrains => terrains.Value;

    public int WorldSeed { get; }
    public IReadOnlyDictionary<string, Zone> Zones => zones;

    // 有村莊的區，開局的那個在第一個
    public IReadOnlyList<(int x, int y)> Villages => Strongholds.Villages;

    // 剛到坑洞那一格、還沒往下掉的東西（GameState.SettleFalls）
    private readonly Queue<GameObject> falling = new();
    internal void WillFall(GameObject o) => falling.Enqueue(o);
    internal bool NextFalling(out GameObject o) => falling.TryDequeue(out o!);

    // 現在玩的這一局（GameState 建好時設定），零件要寫訊息、給經驗時用
    public GameState? Game { get; internal set; }
    internal void PlayedBy(GameState game) => Game = game;

    public ZoneManager(int worldSeed)
    {
        WorldSeed = worldSeed;
        caves = new(() => new CaveMaze(WorldWidth, WorldHeight, MaxZ - Zone.SurfaceZ, ZoneSeed(0, 0, 0, 3)));
        terrains = new(() => new Terrains(ZoneSeed(0, 0, 0, 10)));
        strongholds = new(PlaceVillages);
        nations = new(() => new Nations(ZoneSeed(0, 0, 0, 32), terrains.Value));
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

    // 有沒有這一層：地表與地下，加上旅店的二樓
    public bool HasLevel(int wx, int wy, int z) => Exists(wx, wy, z)
        || (z == InnUpstairs.Z && Exists(wx, wy, Zone.SurfaceZ) && HasHouses(wx, wy) && VillagePlan.Of(this, wx, wy).HouseOf(VillageBuilder.Innkeeper) != null);

    public Zone GetZone(int wx, int wy, int z)
    {
        if (!HasLevel(wx, wy, z)) throw new ArgumentOutOfRangeException(nameof(z), $"世界外的區 {MakeId(wx, wy, z)}");
        if (zones.TryGetValue(MakeId(wx, wy, z), out var zone)) return zone;
        if (z < Zone.SurfaceZ)
        {
            Restore(zone = InnUpstairs.Build(this, wx, wy));
            return zone;
        }
        var rng = new Random(ZoneSeed(wx, wy, z, 0));
        zone = z == Zone.SurfaceZ ? ZoneBuilder.Surface(this, wx, wy, rng) : ZoneBuilder.Cave(this, wx, wy, z, rng);
        zone.TierOverride = RuinLevel(wx, wy, z)?.Tier;
        // 市集沒有井與水池；有建築的區都不長水邊的植物
        if (z != Zone.SurfaceZ || MarketHome(wx, wy) == null) Provisions.Place(this, zone);
        if (z == Zone.SurfaceZ && HomeOf(wx, wy) == null) PlantBuilder.PlaceBank(zone, TerrainAt(wx, wy), new Random(ZoneSeed(wx, wy, z, PlantBuilder.BankSalt)));
        // 雞與小甲蟲最後才放，其他東西的位置不受影響；市集沒有
        if (z == Zone.SurfaceZ && MarketHome(wx, wy) == null)
        {
            var village = HomeOf(wx, wy) != null;
            if (village) VillageBuilder.AddChickens(zone, VillagePlan.Of(this, wx, wy), new Random(ZoneSeed(wx, wy, z, VillageBuilder.ChickenSalt)));
            VillageBuilder.ScatterBeetles(zone, new Random(ZoneSeed(wx, wy, z, VillageBuilder.BeetleSalt)), village);
        }
        Restore(zone);
        return zone;
    }

    // 測試用：把這一區換成重新擲過的。只有這一區自己的內容換一批（樹、生物、植物、礦坑、地上的東西）；
    // 路、河、樓梯、洞口的位置要跟隔壁接得上，亂數不變。換掉的那一區不再屬於這個世界
    private ((int x, int y, int z) At, int By)? reroll;
    private static readonly HashSet<int> Rerolled = new()
        { 0, MineBuilder.Salt, PlantBuilder.Salt, PlantBuilder.BankSalt, ZoneBuilder.FishSalt, ZoneBuilder.CaveGlobalsSalt, HeroParties.Salt, HeroParties.LairSalt, VillageBuilder.BeetleSalt };

    internal Zone Regenerate(int wx, int wy, int z, int by)
    {
        zones.Remove(MakeId(wx, wy, z));
        reroll = ((wx, wy, z), by);
        try { return GetZone(wx, wy, z); }
        finally { reroll = null; }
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

    // 鋪上每一格的地形
    private void DrawTerrain(Zone map)
    {
        for (var x = 0; x < MapWidth; x++)
            for (var y = 0; y < MapHeight; y++)
            {
                map.Add(GameObjectFactory.Create(terrains.Value.At(x, y)), x, y);
                map.Seen[x, y] = true;
            }
    }

    // 收進一區（剛生成的，或讀檔放回來的）
    public void Restore(Zone zone)
    {
        zone.World = this;
        zones[zone.Id] = zone;
        foreach (var c in zone.Creatures) WaterEffect.Sync(c);
    }

    // ---- 上下與隔壁怎麼通 ----

    // 深海沒有樓梯。據點與遺跡一路通到最底層。聚落有建築的區沒有往下的樓梯。地表的樓梯：村莊的洞口在郊外的某一區，其他區照機率
    public bool HasStairsDown(int wx, int wy, int z) => Exists(wx, wy, z) && z < MaxZ && (z < Zone.SurfaceZ + Lairs.MostBelow && z < Lairs.At(wx, wy)?.Bottom || z < RuinLevel(wx, wy, z)?.Bottom || (z == Zone.SurfaceZ
        ? TerrainAt(wx, wy) != TerrainFeatures.DeepSea && (forcedStairs == (wx, wy) || IsVillageCave(wx, wy)
          || (HomeOf(wx, wy) == null && new Random(ZoneSeed(wx, wy, z, 4)).Next(100) < SurfaceStairsPercent))
        : CaveExits(wx, wy, z).HasFlag(CaveMaze.Exits.Down)));

    // 村莊的洞口在哪一區：相鄰 8 區裡由世界種子挑一區。不是村莊、九區都有建築的大聚落（R21）是 null
    public (int x, int y)? VillageCave(int wx, int wy)
    {
        if (!IsVillage(wx, wy)) return null;
        EnsureVillageCave((wx, wy));
        return villageCaves.GetValueOrDefault((wx, wy));
    }

    // 這一區是不是某個村莊的洞口。只可能是自己這一格聚落的；有建築的區不會有洞口
    public bool IsVillageCave(int wx, int wy) =>
        SettlementAt(wx, wy) is { } s && HomeOf(wx, wy) == null && VillageCave(s.Home.x, s.Home.y) == (wx, wy);

    // 每個村莊都在自己那一格（3×3 區）裡挑，互不影響，可以分開算
    private void EnsureVillageCave((int x, int y) village)
    {
        if (pickingCaves || villageCaves.ContainsKey(village)) return;
        pickingCaves = true;
        try { villageCaves[village] = PickVillageCave(village); }
        finally { pickingCaves = false; }
    }

    private bool FitsCave((int x, int y) p) => Exists(p.x, p.y, Zone.SurfaceZ) && !IsVillage(p.x, p.y) && HomeOf(p.x, p.y) == null && Lairs.At(p.x, p.y) == null && Ruins.At(p.x, p.y) == null;

    // 從郊外挑；河湖珊瑚礁、洞口走不到邊緣的排後面。R21：聚落 9 區都有建築時沒有郊外，沒有洞口
    private (int x, int y)? PickVillageCave((int x, int y) v)
    {
        if (SettlementAt(v.x, v.y) is { Zones.Count: 9 }) return null;
        var rng = new Random(ZoneSeed(v.x, v.y, Zone.SurfaceZ, VillageCaveSalt));
        var around = GameState.Neighbors(1, 1).Select(p => (x: v.x - 1 + p.x, y: v.y - 1 + p.y));
        var valid = around.OrderBy(_ => rng.Next()).ToList().Where(FitsCave).ToList();
        foreach (var p in valid.OrderBy(p => WetLand(p.x, p.y)))
            if (StairsReachEdge(p.x, p.y)) return p;
        return valid[0];
    }

    // 河、湖、海、珊瑚礁的地形
    private bool WetLand(int wx, int wy) => TerrainFeatures.IsWater(TerrainAt(wx, wy));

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
        WorldSeed * 73856093 ^ wx * 19349663 ^ wy * 83492791 ^ z * 50331653 ^ salt * 1000003
        ^ (reroll is { } r && r.At == (wx, wy, z) && Rerolled.Contains(salt) ? r.By : 0));
}
