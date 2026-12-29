namespace FantasyExploration.Engine;

// 世界地圖每一格是哪種地形。種類與每種的樣子寫在 data/blueprints/WorldTerrain*.xml，這裡只決定擺在哪（規格見 design/plan/world.md「世界地圖的生成」）。
// 先有世界（Geography：海陸、山脈、河、湖、乾濕）與冷熱（Climate），再挑開局村、從那裡往外算難度的圈（Homeland），
// 是山就是山地，不是就拿冷熱與在哪一圈查表；最後蓋上水與散布的小塊（TerrainFeatures）
public sealed class Terrains
{
    public const string Start = "WorldGrassland", Mountains = "WorldMountains", ColdMountains = "WorldColdMountains";

    // 第 2 階起，哪一圈、冷熱是哪一種地形
    private static readonly Dictionary<int, (string Cold, string Mild, string Hot)> Table = new()
    {
        [2] = ("WorldTaiga", "WorldHills", "WorldDesert"),
        [4] = ("WorldTundra", "WorldHills", "WorldJungle"),
        [5] = ("WorldTundra", "WorldFungalForest", "WorldBananaGrove"),
        [6] = ("WorldIceField", "WorldCrystalLand", "WorldDeepJungle"),
        [8] = ("WorldIceField", "WorldCrystalLand", "WorldCrystalLand"),
    };

    // 第 1 階不看冷熱，看乾濕：這一圈的格子由乾到濕排，各佔這一圈多少（%）。
    // 跟這一圈的其他格比，不看絕對的乾濕：風從西邊來，開局村在東邊時附近都偏乾，照絕對的會幾乎整圈都是峽谷
    private static readonly (string Land, int Share)[] First = { ("WorldCanyon", 20), (Start, 40), ("WorldMarsh", 20), ("WorldReedMarsh", 20) };

    private readonly string[,] cells = new string[W, H], wilds = new string[W, H];
    private readonly Homeland homeland;
    private readonly Climate climate;

    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;

    public Geography Land { get; }

    // 開局村在哪一格
    public (int x, int y) Home => homeland.Home;

    // 每條河從世界地圖的哪一格流出來；只有遠處的，近的是普通的河
    public IReadOnlyList<(int x, int y)> RiverSources { get; }

    public Terrains(int seed)
    {
        Land = new Geography(seed);
        climate = new Climate(seed);
        homeland = new Homeland(Land, seed);
        foreach (var (x, y) in Geography.Cells.Where(p => Land.IsLand(p.x, p.y)))
            wilds[x, y] = Land.IsMountain(x, y) ? Mountains : TierAt(x, y) is > 1 and var tier ? Pick(Table[tier], HeatAt(x, y)) : Start;
        PlaceFirst();
        foreach (var (x, y) in GameState.Neighbors(Home.x, Home.y).Append(Home)) wilds[x, y] = Start;
        foreach (var (x, y) in Geography.Cells) cells[x, y] = wilds[x, y];
        FindColdMountains();
        FillWater();
        var features = new TerrainFeatures(Land, homeland, cells, wilds, new Random(Geography.Seed(seed, 80)));
        features.Place(HeatAt);
        RiverSources = Land.Rivers.Select(r => r.Cells[0]).Where(p => cells[p.x, p.y] == TerrainFeatures.River && wilds[p.x, p.y] == TerrainFeatures.River && CanReach(p.x, p.y)).ToList();
    }

    private static string Pick((string Cold, string Mild, string Hot) row, Heat heat) => heat switch { Heat.Cold => row.Cold, Heat.Hot => row.Hot, _ => row.Mild };

    private void PlaceFirst()
    {
        var dryToWet = Geography.Cells.Where(p => TierAt(p.x, p.y) == 1 && Land.IsLand(p.x, p.y) && !Land.IsMountain(p.x, p.y)).OrderBy(p => Land.Wetness(p.x, p.y)).ToList();
        var (from, total) = (0, 0);
        foreach (var (land, share) in First)
        {
            var to = dryToWet.Count * (total += share) / 100;
            foreach (var (x, y) in dryToWet.GetRange(from, to - from)) wilds[x, y] = land;
            from = to;
        }
    }

    // 山地最近的平地是針葉林或凍原，住的就多了劍齒虎；世界地圖上仍是山地
    private void FindColdMountains()
    {
        var from = new string?[W, H];
        var queue = new Queue<(int x, int y)>(Geography.Cells.Where(p => Land.IsLand(p.x, p.y) && !Land.IsMountain(p.x, p.y)));
        foreach (var (x, y) in queue) from[x, y] = cells[x, y];
        while (queue.TryDequeue(out var at))
            foreach (var n in Geography.Beside(at))
                if (Land.IsLand(n.x, n.y) && from[n.x, n.y] == null)
                {
                    from[n.x, n.y] = from[at.x, at.y];
                    if (from[at.x, at.y] is "WorldTaiga" or "WorldTundra") wilds[n.x, n.y] = ColdMountains;
                    queue.Enqueue(n);
                }
    }

    // 水裡先照最近的岸邊算
    private void FillWater()
    {
        var queue = new Queue<(int x, int y)>(Geography.Cells.Where(p => Land.IsLand(p.x, p.y)));
        while (queue.TryDequeue(out var at))
            foreach (var n in Geography.Beside(at))
                if (wilds[n.x, n.y] == null)
                {
                    wilds[n.x, n.y] = wilds[at.x, at.y];
                    queue.Enqueue(n);
                }
    }

    // 世界地圖第 (x, y) 格的地形（藍圖名）
    public string At(int x, int y) => cells[x, y];

    // 那一格住著哪種地形的生物，階級也照它。跟 At 不一樣的只有近處的水（照岸邊的地形）與冷的地形旁邊的山地
    public string WildAt(int x, int y) => wilds[x, y];

    // 從開局村走不走得到。海中的小島與深海走不到，不放要玩家去的東西
    public bool CanReach(int x, int y) => homeland.Far[x, y] < Homeland.Never;

    // 從開局村走過去多遠（一格的寬是 1，直的一格 1.5）；走不到是無限大
    public double FarFrom(int x, int y) => homeland.Far[x, y];

    // 在難度的哪一圈，用那一圈的階級表示
    public int TierAt(int x, int y) => homeland.Tier[x, y];

    // 多熱：0 是中間，越大越熱
    public double Warmth(int x, int y) => climate.At(x, y, Land.Height(x, y));
    public Heat HeatAt(int x, int y) => Climate.KindOf(Warmth(x, y));

    public static string Tag(string terrain, string tag, string fallback = "") => GameObjectFactory.Get(terrain).Tags.GetValueOrDefault(tag) ?? fallback;
    public static int Number(string terrain, string tag) => int.Parse(Tag(terrain, tag, "0"));
}
