namespace FantasyExploration.Engine;

// 世界的路網（照 Qud 的 JoppaWorldBuilder.BuildRoadSystems）：開局村往東、南、西各拉一條主路到那個方向最遠的海岸，
// 其他村莊 75% 接上最近的路。一步是一區，只走上下左右。
// 路線的走法是自訂（Qud 是亂走到碰上路網為止）：各地形照走過去要多久算錢，湖、海與礁石走不過去，過河另外加錢。整張由世界種子決定，不用存檔
public sealed class Roads
{
    [Flags]
    public enum Sides : byte { None = 0, North = 1, East = 2, South = 4, West = 8 }

    public static readonly (Sides Side, Sides Back, int DX, int DY)[] Ways =
    {
        (Sides.North, Sides.South, 0, -1), (Sides.East, Sides.West, 1, 0), (Sides.South, Sides.North, 0, 1), (Sides.West, Sides.East, -1, 0),
    };

    // 其他村莊接上路網的機率；接上的有一半是寬的（Qud 的 ROAD_SIZE_3，其他大小畫起來一樣）
    public const int VillagePercent = 75, WidePercent = 50;

    // 主路離開開局村的頭幾步照著方向走（BuildRoadAsLoopErasedWalkToNetwork 的 startStep）
    private const int FirstSteps = 3;

    // 自訂：踏進河多算幾步平地；雜訊讓路不會筆直
    private const double RiverCost = 12, Wobble = 0.8;

    private const int W = ZoneManager.WorldWidth, H = ZoneManager.WorldHeight;
    private readonly Sides[,] sides = new Sides[W, H];
    private readonly bool[,] wide = new bool[W, H];
    private readonly double[,] cost = new double[W, H];
    private readonly bool[,] river = new bool[W, H];

    // 主路在海岸的那一區；路停在區裡面，不走進海裡
    public IReadOnlyList<(int x, int y)> Ends { get; }

    public Roads(int seed, Func<int, int, string> terrainAt, IReadOnlyList<(int x, int y)> villages)
    {
        var (rng, noise) = (new Random(seed), new Noise(unchecked(seed * 31 + 7)));
        var speeds = new Dictionary<string, double>();
        for (var x = 0; x < W; x++)
            for (var y = 0; y < H; y++)
            {
                var land = terrainAt(x, y);
                river[x, y] = land == TerrainFeatures.River;
                if (!speeds.TryGetValue(land, out var speed)) speeds[land] = speed = GameObjectFactory.Template(land)!.GetPart<TerrainTravel>()!.Segments / 1000.0;
                cost[x, y] = TerrainFeatures.IsOpenWater(land) ? double.PositiveInfinity
                    : speed * (1 + Wobble * Math.Abs(noise.At(x * 0.15, y * 0.15)));
            }
        var home = villages[0];
        var ends = new List<(int x, int y)>();
        var near = Connected(home);
        foreach (var (way, big) in new[] { (Sides.East, false), (Sides.South, true), (Sides.West, false) })
        {
            var (_, _, dx, dy) = Ways.First(w => w.Side == way);
            // 路走得到的地方裡往那個方向最遠的；一樣遠的挑最正的
            var edge = near.MaxBy(p => (p.x * dx + p.y * dy, -Math.Abs((p.x - home.x) * dy) - Math.Abs((p.y - home.y) * dx), p.x, p.y));
            var path = Enumerable.Range(0, FirstSteps).Select(i => (x: home.x + dx * i, y: home.y + dy * i)).ToList();
            // 往那個方向的海岸要從另一頭繞過去時，不走回頭路，不然頭幾步會變成斷頭路
            if (Find((home.x + dx * FirstSteps, home.y + dy * FirstSteps), p => p == edge, path.Contains) is not { } rest) continue;
            path.AddRange(rest);
            Lay(path, big);
            ends.Add(path[^1]);
        }
        // 離開局村近的先接，遠的才有路可以接
        foreach (var v in villages.Skip(1).OrderBy(v => Math.Abs(v.x - home.x) + Math.Abs(v.y - home.y)).ThenBy(v => v))
        {
            var (joins, big) = (rng.Next(100) < VillagePercent, rng.Next(100) < WidePercent);
            if (joins && !HasRoad(v.x, v.y) && Find(v, p => HasRoad(p.x, p.y)) is { } path) Lay(path, big);
        }
        Ends = ends.Where(e => !villages.Contains(e)).Distinct().ToList();
    }

    // 世界地圖那一格有路、但沒有經過正中央那一區時，從中央接到那一格裡的路
    internal void JoinCenter((int x, int y) center)
    {
        if (HasRoad(center.x, center.y)) return;
        bool Outside((int x, int y) p) => Math.Abs(p.x - center.x) > 1 || Math.Abs(p.y - center.y) > 1;
        if (Find(center, p => HasRoad(p.x, p.y), Outside) is { } path) Lay(path, IsWide(path[^1].x, path[^1].y));
    }

    public Sides At(int wx, int wy) => Inside(wx, wy) ? sides[wx, wy] : Sides.None;
    public bool HasRoad(int wx, int wy) => At(wx, wy) != Sides.None;
    public bool IsWide(int wx, int wy) => Inside(wx, wy) && wide[wx, wy];

    // 世界地圖上那一格的路往哪幾邊通出去
    public Sides OnMap(int mx, int my)
    {
        const int size = ZoneManager.ZonesPerCell;
        var found = Sides.None;
        for (var i = 0; i < size; i++)
        {
            found |= At(mx * size + i, my * size) & Sides.North;
            found |= At(mx * size + i, my * size + size - 1) & Sides.South;
            found |= At(mx * size, my * size + i) & Sides.West;
            found |= At(mx * size + size - 1, my * size + i) & Sides.East;
        }
        return found;
    }

    // 往哪幾邊通就畫哪一個（矮人要塞的泥土路也照方向分這 15 種，見 graphics_world_map.txt 的 ROAD_DIRT）；只通一邊的畫直線
    public static string Glyph(Sides s) => " │─└││┌├─┘─┴┐┤┬┼"[(int)s].ToString();

    private void Lay(List<(int x, int y)> path, bool big)
    {
        for (var i = 0; i < path.Count; i++)
        {
            wide[path[i].x, path[i].y] |= big;
            if (i == 0) continue;
            var (a, b) = (path[i - 1], path[i]);
            var way = Ways.First(w => (a.x + w.DX, a.y + w.DY) == b);
            sides[a.x, a.y] |= way.Side;
            sides[b.x, b.y] |= way.Back;
        }
    }

    // 路從 from 接得到的每一區
    private List<(int x, int y)> Connected((int x, int y) from)
    {
        var (seen, all) = (new bool[W, H], new List<(int x, int y)> { from });
        seen[from.x, from.y] = true;
        for (var i = 0; i < all.Count; i++)
            foreach (var (_, _, dx, dy) in Ways)
            {
                var (x, y) = (all[i].x + dx, all[i].y + dy);
                if (!Inside(x, y) || seen[x, y] || double.IsPositiveInfinity(cost[x, y])) continue;
                seen[x, y] = true;
                all.Add((x, y));
            }
        return all;
    }

    // 從 from 到最省的一個目標；走不到是 null
    private List<(int x, int y)>? Find((int x, int y) from, Func<(int x, int y), bool> goal, Func<(int x, int y), bool>? blocked = null)
    {
        var came = new Dictionary<(int x, int y), (int x, int y)>();
        var queue = new PriorityQueue<((int x, int y) At, (int x, int y) From), double>();
        queue.Enqueue((from, from), 0);
        while (queue.TryDequeue(out var step, out var spent))
        {
            if (!came.TryAdd(step.At, step.From)) continue;
            if (goal(step.At))
            {
                var path = new List<(int x, int y)> { step.At };
                while (path[^1] != from) path.Add(came[path[^1]]);
                path.Reverse();
                return path;
            }
            foreach (var (_, _, dx, dy) in Ways)
            {
                var n = (x: step.At.x + dx, y: step.At.y + dy);
                if (!Inside(n.x, n.y) || came.ContainsKey(n) || double.IsPositiveInfinity(cost[n.x, n.y]) || blocked?.Invoke(n) == true) continue;
                queue.Enqueue((n, step.At), spent + cost[n.x, n.y] + (river[n.x, n.y] && !river[step.At.x, step.At.y] ? RiverCost : 0));
            }
        }
        return null;
    }

    private static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
}
