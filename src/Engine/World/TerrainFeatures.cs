namespace FantasyExploration.Engine;

// 蓋在世界地圖上的東西：海、湖、河（位置在 Geography），海邊的珊瑚礁，以及散布的隕坑、廢墟、古城。
// 近處的水只是普通的水，生物照岸邊的地形；遠處的才是大湖、河流那一套。
// cells 是每一格的地形，wilds 是那一格住著哪種地形的生物
public sealed class TerrainFeatures
{
    public const string Lake = "WorldGreatLake", Reef = "WorldCoralReef", River = "WorldRiver", SmallLake = "WorldLake", Sea = "WorldSea", DeepSea = "WorldDeepSea", Shoal = "WorldShoal";

    // 遠處：河從第 4 階的圈起，湖與海從第 5 階的圈起
    private const int FarRiver = 4, FarWater = 5, ReefCells = 14;

    private readonly Geography land;
    private readonly Homeland homeland;
    private readonly string[,] cells, wilds;
    private readonly Random rng;

    internal TerrainFeatures(Geography land, Homeland homeland, string[,] cells, string[,] wilds, Random rng) =>
        (this.land, this.homeland, this.cells, this.wilds, this.rng) = (land, homeland, cells, wilds, rng);

    // 湖或海，不是走在陸地上
    public static bool IsOpenWater(string terrain) => terrain is Lake or SmallLake or DeepSea || IsSea(terrain);

    // 海：近岸、淺灘、深海、珊瑚礁
    public static bool IsSea(string terrain) => terrain is Sea or DeepSea or Shoal or Reef;

    // 有水的地形
    public static bool IsWater(string terrain) => terrain == River || IsOpenWater(terrain);

    public void Place(Func<int, int, Heat> heat)
    {
        foreach (var lake in land.Lakes)
        {
            // 一座湖只算一種，有一格是近處就整座都是普通的湖
            var far = lake.Cells.Min(p => homeland.Tier[p.x, p.y]) >= FarWater;
            foreach (var p in lake.Cells) Put(p, far ? Lake : SmallLake, far ? Lake : null);
        }
        foreach (var p in Geography.Cells.Where(p => land.IsSea(p.x, p.y)))
            Put(p, homeland.IsShoal(p.x, p.y) ? Shoal : homeland.IsShallow(p.x, p.y) ? Sea : DeepSea, homeland.Tier[p.x, p.y] >= FarWater ? Lake : null);
        foreach (var p in land.Rivers.SelectMany(r => r.Cells)) Put(p, River, homeland.Tier[p.x, p.y] >= FarRiver ? River : null);
        PlaceReef(heat);
        Scatter("WorldCraters", 4, 3, t => t == 2);
        Scatter("WorldRuins", 5, 3, t => t is 4 or 5);
        Scatter("WorldAncientCity", 4, 3, t => t >= 6);
    }

    // wild 是 null 時生物照原本的（岸邊的地形）
    private void Put((int x, int y) p, string terrain, string? wild)
    {
        cells[p.x, p.y] = terrain;
        if (wild != null) wilds[p.x, p.y] = wild;
    }

    private bool Reached((int x, int y) p) => homeland.Far[p.x, p.y] < Homeland.Never;

    // 遠處溫和或熱的海岸：從離開局村最遠的那一格開始往兩邊。沒有這種海岸的世界就沒有
    private void PlaceReef(Func<int, int, Heat> heat)
    {
        var shore = Geography.Cells.Where(p => cells[p.x, p.y] == Sea && homeland.Tier[p.x, p.y] >= FarWater && Reached(p) && heat(p.x, p.y) != Heat.Cold).ToList();
        if (shore.Count == 0) return;
        var first = shore.MaxBy(p => homeland.Far[p.x, p.y]);
        foreach (var p in shore.OrderBy(p => Math.Abs(p.x - first.x) + Math.Abs(p.y - first.y)).ThenBy(p => p).Take(ReefCells)) Put(p, Reef, Reef);
    }

    // 幾塊小的，每塊 size 格連在一起，只放在走得到的地方，不蓋掉水與山
    private void Scatter(string terrain, int patches, int size, Func<int, bool> tier)
    {
        bool Open((int x, int y) p) => land.IsLand(p.x, p.y) && Reached(p) && tier(homeland.Tier[p.x, p.y]) && cells[p.x, p.y] is not River and not Terrains.Mountains && cells[p.x, p.y] != terrain;
        for (var tries = 0; patches > 0 && tries < 500; tries++)
        {
            var at = (x: rng.Next(ZoneManager.MapWidth), y: rng.Next(ZoneManager.MapHeight));
            if (!Open(at) || GameState.Neighbors(at.x, at.y).Any(n => cells[n.x, n.y] == terrain)) continue;
            var patch = new List<(int x, int y)> { at };
            while (patch.Count < size && patch.SelectMany(Geography.Beside).Where(p => Open(p) && !patch.Contains(p)).Distinct().ToList() is { Count: > 0 } more)
                patch.Add(more[rng.Next(more.Count)]);
            if (patch.Count < size) continue;
            foreach (var p in patch) Put(p, terrain, terrain);
            patches--;
        }
    }
}
