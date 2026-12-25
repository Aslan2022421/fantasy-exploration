namespace FantasyExploration.Engine;

// 一塊長方形，四邊都算在裡面
public readonly record struct Plot(int X1, int Y1, int X2, int Y2)
{
    public int Width => X2 - X1 + 1;
    public int Height => Y2 - Y1 + 1;
    public (int x, int y) Center => ((X1 + X2) / 2, (Y1 + Y2) / 2);
    public bool Contains(int x, int y) => x >= X1 && x <= X2 && y >= Y1 && y <= Y2;
    public Plot Shrink(int by) => new(X1 + by, Y1 + by, X2 - by, Y2 - by);
}

// 把路以外的地分成一塊一塊（照 Qud 的 InfluenceMap、GridTools.MaxRectByArea）：
// 每一塊從一個點往外長，跟別塊碰到就停；最大的一塊超過上限就再加一個點重分
public static class MarketPlots
{
    // 新的點離別的點至少這麼遠（InfluenceMapSeedStrategy.RandomPointFurtherThan4 的 AddSeedAtRandom(5)，要超過 5）
    private const int Apart = 5;

    public static List<List<(int x, int y)>> Split(bool[,] road, int most, Random rng)
    {
        var free = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where !road[x, y] select (x, y)).ToList();
        var seeds = new List<(int x, int y)>();
        while (true)
        {
            var (plots, far) = Grow(road, seeds);
            // 路隔開的每一片至少一個點
            var unreached = free.Where(p => far[p.x, p.y] < 0).ToList();
            if (unreached.Count > 0) { seeds.Add(unreached[rng.Next(unreached.Count)]); continue; }
            var largest = plots.MaxBy(p => p.Count);
            if (largest == null || largest.Count <= most) return plots;
            var apart = free.Where(p => far[p.x, p.y] > Apart).ToList();
            // 沒有夠遠的地方，就加在最大那一塊離點最遠的地方
            if (apart.Count == 0) apart = largest.Where(p => far[p.x, p.y] == largest.Max(q => far[q.x, q.y])).ToList();
            seeds.Add(apart[rng.Next(apart.Count)]);
        }
    }

    // 每個點同時往八個方向長；far 是離自己那個點幾步，長不到的是 −1
    private static (List<List<(int x, int y)>> Plots, int[,] Far) Grow(bool[,] road, List<(int x, int y)> seeds)
    {
        var far = new int[Zone.Width, Zone.Height];
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++) far[x, y] = -1;
        var plots = seeds.Select(s => new List<(int x, int y)> { s }).ToList();
        var queue = new Queue<((int x, int y) At, int Plot)>();
        for (var i = 0; i < seeds.Count; i++)
        {
            far[seeds[i].x, seeds[i].y] = 0;
            queue.Enqueue((seeds[i], i));
        }
        while (queue.TryDequeue(out var step))
            foreach (var n in GameState.Neighbors(step.At.x, step.At.y))
            {
                if (road[n.x, n.y] || far[n.x, n.y] >= 0) continue;
                far[n.x, n.y] = far[step.At.x, step.At.y] + 1;
                plots[step.Plot].Add(n);
                queue.Enqueue((n, step.Plot));
            }
        return (plots, far);
    }

    // 這一塊裡面積最大的長方形，四邊各往內縮一格留著走路
    public static Plot Biggest(List<(int x, int y)> cells)
    {
        var inside = cells.ToHashSet();
        int left = cells.Min(p => p.x), right = cells.Max(p => p.x), top = cells.Min(p => p.y), bottom = cells.Max(p => p.y);
        var tall = new int[Zone.Width];
        var (best, area) = (new Plot(left, top, left, top), 0);
        for (var y = top; y <= bottom; y++)
        {
            for (var x = left; x <= right; x++) tall[x] = inside.Contains((x, y)) ? tall[x] + 1 : 0;
            for (var x1 = left; x1 <= right; x1++)
            {
                var height = int.MaxValue;
                for (var x2 = x1; x2 <= right && tall[x2] > 0; x2++)
                {
                    height = Math.Min(height, tall[x2]);
                    if (height * (x2 - x1 + 1) <= area) continue;
                    (best, area) = (new Plot(x1, y - height + 1, x2, y), height * (x2 - x1 + 1));
                }
            }
        }
        return best.Shrink(1);
    }
}
