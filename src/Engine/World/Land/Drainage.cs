namespace FantasyExploration.Engine;

using static LandNumbers;

// 一座湖：哪幾格；Outlet 是湖水流出去的那一格岸，沒有出口的是 null；Dry 是快乾掉的：沒有河流進來，蒸發比收到的水多很多
public sealed record LakeBody(IReadOnlyList<(int x, int y)> Cells, (int x, int y)? Outlet, bool Dry);

// 哪裡是海、低處積成湖，以及把窪地填平，讓每一格都有更低的地方可以流。一律照上下左右四邊算，河在區裡就是從四邊流進流出（RiverShape）
internal sealed class Drainage
{
    // 一座湖。大窪地只積到低處的是 Sunken：四周比湖面高很多，水流不出去
    internal sealed class Basin(List<(int x, int y)> cells, bool sunken)
    {
        public List<(int x, int y)> Cells => cells;
        public bool Sunken => sunken;

        // 最低的那一格岸
        public (int x, int y)? Rim { get; set; }
    }

    public bool[,] Sea { get; } = new bool[W, H];
    public List<Basin> Lakes { get; } = new();

    // 最後的高低。陸地上的小窪地已經填平，每一格旁邊都有更低的；湖面比最低的岸高一點點，一路走下去一定到得了海或沒有出口的湖
    public double[,] Height { get; }

    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;

    // 填窪地時每往外一格至少高這麼多，每格不一樣（1～8 倍），流過平地的河才會彎
    private const double Slope = 1e-6;
    private readonly double[,] slopes = new double[W, H];
    private readonly Basin?[,] basinAt = new Basin?[W, H];

    // raw 是原本的高低，挖通海灣時會改
    public Drainage(double[,] raw, Random rng)
    {
        foreach (var (x, y) in Geography.Cells) slopes[x, y] = Slope * (1 + 7 * rng.NextDouble());
        foreach (var body in Bodies((x, y) => raw[x, y] < Waterline))
            if (body.Count >= LeastSea || body.Any(p => Geography.OnEdge(p.x, p.y))) Mark(Sea, body);
        FindLakes(raw);
        while (Lakes.FirstOrDefault(l => OpensToSea(raw, l)) is { } bay) JoinSea(raw, bay);
        foreach (var lake in Lakes)
            foreach (var (x, y) in lake.Cells) basinAt[x, y] = lake;
        Height = Flood(raw);
    }

    public Basin? LakeAt(int x, int y) => basinAt[x, y];
    public bool IsWater(int x, int y) => Sea[x, y] || basinAt[x, y] != null;

    // 從海往內淹：淹到的高度比地面高，就是積得住水的窪地。太大的留到水位低一點再看
    private void FindLakes(double[,] raw)
    {
        var level = Flood(raw);
        var basins = new bool[W, H];
        for (var depth = LakeDepth; ; depth += LakeDrop)
        {
            var first = depth == LakeDepth;
            var found = Bodies((x, y) => level[x, y] - raw[x, y] > depth && (first || basins[x, y])).ToList();
            Lakes.AddRange(found.Where(b => b.Count is >= LeastLake and <= MostLake).Select(b => new Basin(b, !first)));
            basins = new bool[W, H];
            foreach (var body in found.Where(b => b.Count > MostLake)) Mark(basins, body);
            if (found.All(b => b.Count <= MostLake)) return;
        }
    }

    // 緊貼著海，或是小湖跟海只隔一格低地
    private bool OpensToSea(double[,] raw, Basin lake)
    {
        var shore = lake.Cells.SelectMany(Geography.Beside).ToList();
        return shore.Any(p => Sea[p.x, p.y]) || lake.Cells.Count <= BayLake && shore.Any(p => IsSpit(raw, p));
    }

    private bool IsSpit(double[,] raw, (int x, int y) p) => raw[p.x, p.y] < SpitHeight && Geography.Beside(p).Any(n => Sea[n.x, n.y]);

    // 挖通中間那一格，湖變成海灣
    private void JoinSea(double[,] raw, Basin lake)
    {
        var shore = lake.Cells.SelectMany(Geography.Beside).Except(lake.Cells).ToList();
        var gap = shore.Any(p => Sea[p.x, p.y]) ? [] : shore.Where(p => IsSpit(raw, p)).OrderBy(p => raw[p.x, p.y]).Take(1).ToList();
        foreach (var (x, y) in lake.Cells.Concat(gap))
        {
            Sea[x, y] = true;
            raw[x, y] = Math.Min(raw[x, y], BayFloor);
        }
        Lakes.Remove(lake);
    }

    private static void Mark(bool[,] map, IEnumerable<(int x, int y)> cells)
    {
        foreach (var (x, y) in cells) map[x, y] = true;
    }

    // 從海與流不出去的湖往外，由低到高一格一格淹過去；陸地每一格都比淹過來的那一格高。
    // 其他的湖整座一起淹到，淹過來的那一格就是最低的岸
    private double[,] Flood(double[,] raw)
    {
        var level = new double[W, H];
        var seen = new bool[W, H];
        var queue = new PriorityQueue<(int x, int y), (double, int)>();
        void Reach((int x, int y) p, double height)
        {
            seen[p.x, p.y] = true;
            level[p.x, p.y] = height;
            // 一樣高的照位置排，同一個種子每次一樣
            queue.Enqueue(p, (height, p.y * W + p.x));
        }
        foreach (var p in Geography.Cells.Where(p => Sea[p.x, p.y] || basinAt[p.x, p.y]?.Sunken == true)) Reach(p, raw[p.x, p.y]);
        while (queue.TryDequeue(out var at, out _))
            foreach (var n in Geography.Beside(at))
            {
                if (seen[n.x, n.y]) continue;
                var least = level[at.x, at.y] + slopes[n.x, n.y];
                if (basinAt[n.x, n.y] is { } lake)
                {
                    lake.Rim = at;
                    var surface = Math.Max(least, lake.Cells.Max(p => raw[p.x, p.y]));
                    foreach (var p in lake.Cells) Reach(p, surface);
                }
                else Reach(n, Math.Max(raw[n.x, n.y], least));
            }
        return level;
    }

    // 符合條件的格子分成一片一片，上下左右相連的算同一片
    internal static IEnumerable<List<(int x, int y)>> Bodies(Func<int, int, bool> fits)
    {
        var seen = new bool[W, H];
        foreach (var start in Geography.Cells)
        {
            if (seen[start.x, start.y] || !fits(start.x, start.y)) continue;
            var body = new List<(int x, int y)> { start };
            seen[start.x, start.y] = true;
            for (var i = 0; i < body.Count; i++)
                foreach (var n in Geography.Beside(body[i]))
                    if (!seen[n.x, n.y] && fits(n.x, n.y))
                    {
                        seen[n.x, n.y] = true;
                        body.Add(n);
                    }
            yield return body;
        }
    }
}
