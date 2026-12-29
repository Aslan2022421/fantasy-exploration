namespace FantasyExploration.Engine;

using static LandNumbers;

// 世界本來的樣子，這時候不管村子在哪：每一格多高、是海是湖是山地、下多少雨、河怎麼流、乾還是濕。只看世界種子，同一個種子每次一樣。
// 規格見 design/plan/world.md「世界地圖的生成」。遊戲現在的地形還是 Terrains，還沒有用到這裡
public sealed class Geography
{
    public WorldShape Shape { get; }
    public IReadOnlyList<RiverCourse> Rivers => rivers.Rivers;
    public IReadOnlyList<LakeBody> Lakes => rivers.Lakes;

    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;
    private static readonly (int dx, int dy)[] Sides = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    private readonly Drainage water;
    private readonly RiverNetwork rivers;
    private readonly double[,] rain;
    private readonly bool[,] river = new bool[W, H];
    private readonly double[,] wet = new double[W, H];

    public Geography(int seed)
    {
        for (var attempt = 0; ; attempt++)
        {
            var land = new RawLand(seed, attempt);
            Shape = land.Shape;
            var raw = new double[W, H];
            foreach (var (x, y) in Cells) raw[x, y] = land.At(x, y);
            water = new Drainage(raw, new Random(unchecked(seed * 17 + 5)));
            if (attempt == MostTries || Landmasses()[0].Count >= LeastMainland) break;
        }
        rain = Rainfall.Fall(water.Height, water.IsWater, new Noise(unchecked(seed * 13 + 11)));
        rivers = new RiverNetwork(water, rain);
        foreach (var (x, y) in Rivers.SelectMany(r => r.Cells)) river[x, y] = true;
        MeasureWet();
    }

    // 世界地圖的每一格
    public static IReadOnlyList<(int x, int y)> Cells { get; } =
        (from y in Enumerable.Range(0, H) from x in Enumerable.Range(0, W) select (x, y)).ToArray();

    public bool IsSea(int x, int y) => water.Sea[x, y];
    public bool IsLake(int x, int y) => water.LakeAt(x, y) != null;
    public bool IsLand(int x, int y) => !IsSea(x, y) && !IsLake(x, y);
    public bool IsRiver(int x, int y) => river[x, y];
    public bool IsMountain(int x, int y) => IsLand(x, y) && Height(x, y) > Mountain;

    // 多高：平地約 0，海面 -0.34，山地 0.42 以上；湖是湖面的高度
    public double Height(int x, int y) => water.Height[x, y];

    // 雨量：1 是水氣滿的時候一格平地的雨量
    public double Rain(int x, int y) => rain[x, y];

    // 多濕：0 是中間，越大越濕，大約 -1～1
    public double Wetness(int x, int y) => wet[x, y];

    // 陸地分成一塊一塊，最大的在前面
    public IReadOnlyList<IReadOnlyList<(int x, int y)>> Landmasses() => Drainage.Bodies(IsLand).OrderByDescending(b => b.Count).ToList();

    internal static bool OnEdge(int x, int y) => x is 0 or W - 1 || y is 0 or H - 1;

    // 上下左右、還在世界裡的格子
    internal static IEnumerable<(int x, int y)> Beside((int x, int y) p)
    {
        foreach (var (dx, dy) in Sides)
            if (p.x + dx is >= 0 and < W && p.y + dy is >= 0 and < H) yield return (p.x + dx, p.y + dy);
    }

    // 雨多的濕，離水近的再濕一點。雨量看周圍 3×3 格的平均，才不會一格乾一格濕
    private void MeasureWet()
    {
        // 離水幾格，水自己是 1
        var far = new int[W, H];
        var queue = new Queue<(int x, int y)>(Cells.Where(p => !IsLand(p.x, p.y) || IsRiver(p.x, p.y)));
        foreach (var (x, y) in queue) far[x, y] = 1;
        while (queue.TryDequeue(out var at))
            foreach (var n in Beside(at))
                if (far[n.x, n.y] == 0)
                {
                    far[n.x, n.y] = far[at.x, at.y] + 1;
                    queue.Enqueue(n);
                }
        foreach (var (x, y) in Cells)
        {
            var (total, count) = (0.0, 0);
            for (var nx = Math.Max(0, x - 1); nx <= Math.Min(W - 1, x + 1); nx++)
                for (var ny = Math.Max(0, y - 1); ny <= Math.Min(H - 1, y + 1); ny++) (total, count) = (total + rain[nx, ny], count + 1);
            var around = total / count;
            wet[x, y] = 2 * around / (around + MiddleRain) - 1 + ShoreWet * Math.Max(0, 1 - (far[x, y] - 1.0) / WetRange);
        }
    }
}
