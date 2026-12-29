namespace FantasyExploration.Engine;

using static LandNumbers;

// 一條河：從源頭一格一格往下，Cells 都是陸地；Mouth 是流進去的那一格（海、湖，或匯進別條河）
public sealed record RiverCourse(IReadOnlyList<(int x, int y)> Cells, (int x, int y) Mouth);

// 雨水匯成河：陸地從高到低一格一格算，這一格的雨加上流進來的水，全部流給旁邊更低的一格，累積夠多才是河。
// 湖收到的水扣掉蒸發還有剩，才從最低的岸流出去，不夠的就沒有出口
internal sealed class RiverNetwork
{
    public List<RiverCourse> Rivers { get; } = new();
    public List<LakeBody> Lakes { get; }

    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;

    private readonly Drainage land;
    private readonly double[,] flow = new double[W, H];
    private readonly (int x, int y)[,] down = new (int x, int y)[W, H];

    // 從湖流出來的水，記在最低的那一格岸
    private readonly double[,] spill = new double[W, H];
    private readonly bool[,] river = new bool[W, H];

    public RiverNetwork(Drainage land, double[,] rain)
    {
        this.land = land;
        var (outlets, held) = Gather(rain);
        Trace();
        Lakes = land.Lakes.Select(l => new LakeBody(l.Cells, outlets.Contains(l) ? l.Rim : null, !outlets.Contains(l) && IsDry(l, held[l]))).ToList();
    }

    private double Height((int x, int y) p) => land.Height[p.x, p.y];
    private bool IsWater((int x, int y) p) => land.IsWater(p.x, p.y);
    private bool IsBig((int x, int y) p) => !IsWater(p) && flow[p.x, p.y] >= RiverFlow;

    private bool IsDry(Drainage.Basin lake, double held)
    {
        var lost = LakeEvaporation * lake.Cells.Count;
        return lost > DryLake * (held + lost) && !Rivers.Any(r => lake.Cells.Contains(r.Mouth));
    }

    // 流過那一格的水有多少，單位跟雨量一樣
    public double Flow(int x, int y) => flow[x, y];

    // 回傳有出口的湖，與每座湖收到的水扣掉蒸發剩多少
    private (HashSet<Drainage.Basin> Outlets, Dictionary<Drainage.Basin, double> Held) Gather(double[,] rain)
    {
        var held = land.Lakes.ToDictionary(l => l, l => l.Cells.Sum(p => rain[p.x, p.y] - LakeEvaporation));
        var (outlets, passed) = (new HashSet<Drainage.Basin>(), new HashSet<Drainage.Basin>());
        foreach (var at in Geography.Cells.Where(p => !land.Sea[p.x, p.y]).OrderByDescending(Height).ToList())
        {
            // 湖面整片一樣高，輪到第一格時流進來的都算完了
            if (land.LakeAt(at.x, at.y) is { } lake)
            {
                if (!passed.Add(lake) || lake.Sunken || held[lake] <= 0) continue;
                var (x, y) = lake.Rim!.Value;
                flow[x, y] += held[lake];
                spill[x, y] += held[lake];
                outlets.Add(lake);
                continue;
            }
            flow[at.x, at.y] += rain[at.x, at.y];
            // 旁邊有更低的水面或河就流進去，不跟它並排；不然往最低的那一格
            var to = Geography.Beside(at).Where(n => Height(n) < Height(at)).OrderBy(n => IsWater(n) ? 0 : IsBig(n) ? 1 : 2).ThenBy(Height).First();
            down[at.x, at.y] = to;
            if (land.LakeAt(to.x, to.y) is { } into) held[into] += flow[at.x, at.y];
            else if (!land.Sea[to.x, to.y]) flow[to.x, to.y] += flow[at.x, at.y];
        }
        return (outlets, held);
    }

    // 從每個河口往上找，水多的是主流，其他的是支流；水最多的先放
    private void Trace()
    {
        var mouths = new PriorityQueue<(int x, int y), (double, int)>();
        void Add((int x, int y) p) => mouths.Enqueue(p, (-flow[p.x, p.y], p.y * W + p.x));
        foreach (var p in Geography.Cells.Where(p => IsBig(p) && IsWater(down[p.x, p.y]))) Add(p);
        while (mouths.TryDequeue(out var at, out _))
        {
            while (true)
            {
                var feeds = Geography.Beside(at).Where(n => IsBig(n) && down[n.x, n.y] == at).OrderByDescending(n => flow[n.x, n.y]).ToList();
                // 湖流出來的水最多時，河從湖開始
                var main = feeds.Count > 0 && flow[feeds[0].x, feeds[0].y] >= spill[at.x, at.y] ? 1 : 0;
                foreach (var side in feeds.Skip(main)) Add(side);
                if (main == 0) break;
                at = feeds[0];
            }
            Place(at);
        }
    }

    // 從源頭往下放一條，碰到水或已經放好的河為止
    private void Place((int x, int y) at)
    {
        var cells = new List<(int x, int y)>();
        while (!IsWater(at) && !river[at.x, at.y])
        {
            // 繞一圈又回到旁邊的，中間那一段拿掉
            if (cells.FindIndex(p => Geography.Beside(p).Contains(at)) is >= 0 and var near) cells.RemoveRange(near + 1, cells.Count - near - 1);
            cells.Add(at);
            var here = at;
            at = Geography.Beside(at).Where(n => river[n.x, n.y] && Height(n) < Height(here)).OrderBy(Height).Append(down[at.x, at.y]).First();
        }
        // 貼著別條河的不放：區裡相鄰的河會接起來，並排的會變成一整片
        var last = cells.Count - 1;
        if (cells.Count < ShortestRiver || cells.Where((p, i) => Geography.Beside(p).Any(n => river[n.x, n.y] && (i < last || n != at))).Any()) return;
        foreach (var (x, y) in cells) river[x, y] = true;
        Rivers.Add(new(cells, at));
    }
}
