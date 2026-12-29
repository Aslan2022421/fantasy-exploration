namespace FantasyExploration.Engine;

using static LandNumbers;

// 開局村在哪一格、哪些深水要開淺灘，以及從開局村走過去的路程與難度的圈
internal sealed class Homeland
{
    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;

    // 走不到的地方在路程表上的值
    public const double Never = double.PositiveInfinity;

    private readonly Geography land;
    private readonly bool[,] shoal = new bool[W, H];

    public (int x, int y) Home { get; }

    // 從開局村走到那一格多遠（一格的寬是 1）；走不到是 Never
    public double[,] Far { get; }

    // 那一格算第幾階。走不到的地方照離走得到的地方多遠接著算
    public int[,] Tier { get; } = new int[W, H];

    public Homeland(Geography land, int seed)
    {
        this.land = land;
        OpenShoals();
        (Home, Far) = Settle(new Random(Geography.Seed(seed, 70)));
        var all = Spread(Geography.Cells.Where(p => Far[p.x, p.y] < Never).Select(p => (p, Far[p.x, p.y])), (_, _) => true);
        foreach (var (x, y) in Geography.Cells) Tier[x, y] = TierOf(Far[x, y] < Never ? Far[x, y] : all[x, y]);
    }

    public static int TierOf(double far) => Rings.Last(r => far >= r.From).Tier;

    // 岸邊的海：上下左右有陸地，走得進去。再外面是深海
    public bool IsShallow(int x, int y) => land.IsSea(x, y) && Geography.Beside((x, y)).Any(n => land.IsLand(n.x, n.y));
    public bool IsShoal(int x, int y) => shoal[x, y];
    public bool IsDeep(int x, int y) => land.IsSea(x, y) && !shoal[x, y] && !IsShallow(x, y);

    // 被深海隔開的陸地，從要跨最少深海的地方開一條淺灘接過來；太小的島、隔得太遠的不接（舊版 gridtools.js 的 linkRegions）
    private void OpenShoals()
    {
        var (steps, from) = (new int[W, H], new (int x, int y)[W, H]);
        foreach (var (x, y) in Geography.Cells) steps[x, y] = int.MaxValue;
        var queue = new PriorityQueue<(int x, int y), (int, int)>();
        void Reach((int x, int y) p, (int x, int y) before, int count)
        {
            if (count >= steps[p.x, p.y]) return;
            (steps[p.x, p.y], from[p.x, p.y]) = (count, before);
            queue.Enqueue(p, (count, p.y * W + p.x));
        }
        var main = land.Landmasses()[0][0];
        Reach(main, main, 0);
        while (queue.TryDequeue(out var at, out var spent))
            if (spent.Item1 == steps[at.x, at.y])
                foreach (var n in Geography.Beside(at)) Reach(n, at, spent.Item1 + (IsDeep(n.x, n.y) ? 1 : 0));
        // 先圈出來再開，開了一條之後深淺會變
        var apart = Drainage.Bodies((x, y) => !IsDeep(x, y)).Where(b => b.Count(p => land.IsLand(p.x, p.y)) >= LeastShoalLand).ToList();
        foreach (var body in apart)
        {
            var at = body.MinBy(p => (steps[p.x, p.y], p.y, p.x));
            if (steps[at.x, at.y] is 0 or > MostShoal) continue;
            for (; at != main; at = from[at.x, at.y])
                if (IsDeep(at.x, at.y)) shoal[at.x, at.y] = true;
        }
    }

    // 最大那塊陸地上隨機一處：地勢低、附近沒有高山、不靠世界邊緣、四周八格都是陸地沒有河，而且最外圈走得到。
    // 到處都是山就挑離山最遠的
    private ((int x, int y), double[,]) Settle(Random rng)
    {
        var order = land.Landmasses()[0].Where(p => p.x >= HomeEdgeX && p.x < W - HomeEdgeX && p.y >= HomeEdgeY && p.y < H - HomeEdgeY
            && !land.IsRiver(p.x, p.y) && GameState.Neighbors(p.x, p.y).All(n => land.IsLand(n.x, n.y) && !land.IsRiver(n.x, n.y))).OrderBy(_ => rng.Next()).ToList();
        var mountains = FromMountains();
        int FromMountain((int x, int y) p) => mountains[p.x, p.y];
        double[,] From((int x, int y) p) => Spread(new[] { (p, 0.0) }, (x, y) => !IsDeep(x, y));
        bool FarEnough(double[,] far) => Geography.Cells.Count(p => land.IsLand(p.x, p.y) && far[p.x, p.y] < Never && far[p.x, p.y] >= Rings[^1].From) >= LeastOutermost;
        var low = order.Where(p => land.Height(p.x, p.y) < HomeHeight).ToList();
        foreach (var p in low.Where(p => FromMountain(p) > HomeFromMountain))
            if (From(p) is var far && FarEnough(far)) return (p, far);
        var ranked = (order.Count > 0 ? order : land.Landmasses()[0].Where(p => !land.IsRiver(p.x, p.y)).ToList()).OrderByDescending(FromMountain).ToList();
        foreach (var p in ranked)
            if (From(p) is var far && FarEnough(far)) return (p, far);
        return (ranked[0], From(ranked[0]));
    }

    // 每一格離最近的山幾格；世界上沒有山就都一樣
    private int[,] FromMountains()
    {
        var far = new int[W, H];
        foreach (var (x, y) in Geography.Cells) far[x, y] = land.IsMountain(x, y) ? 0 : W;
        var queue = new Queue<(int x, int y)>(Geography.Cells.Where(p => land.IsMountain(p.x, p.y)));
        while (queue.TryDequeue(out var at))
            foreach (var n in GameState.Neighbors(at.x, at.y))
                if (far[n.x, n.y] == W)
                {
                    far[n.x, n.y] = far[at.x, at.y] + 1;
                    queue.Enqueue(n);
                }
        return far;
    }

    // 從幾格出發，走到每一格的路程：八個方向，斜的要兩邊至少有一邊也走得過去
    private static double[,] Spread(IEnumerable<((int x, int y) At, double Far)> starts, Func<int, int, bool> open)
    {
        var far = new double[W, H];
        foreach (var (x, y) in Geography.Cells) far[x, y] = Never;
        var queue = new PriorityQueue<(int x, int y), double>();
        foreach (var (at, spent) in starts)
        {
            far[at.x, at.y] = spent;
            queue.Enqueue(at, spent);
        }
        while (queue.TryDequeue(out var at, out var spent))
        {
            if (spent > far[at.x, at.y]) continue;
            foreach (var n in GameState.Neighbors(at.x, at.y))
            {
                if (!open(n.x, n.y) || n.x != at.x && n.y != at.y && !open(n.x, at.y) && !open(at.x, n.y)) continue;
                var (dx, dy) = (n.x - at.x, (n.y - at.y) * RowHeight);
                var total = spent + Math.Sqrt(dx * dx + dy * dy);
                if (total >= far[n.x, n.y]) continue;
                far[n.x, n.y] = total;
                queue.Enqueue(n, total);
            }
        }
        return far;
    }
}
