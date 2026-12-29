namespace FantasyExploration.Engine;

using static LandNumbers;

// 一條河：從山上的源頭一格一格往下，Cells 都是陸地；Mouth 是流進去的那一格（海、湖，或匯進別條河）
public sealed record RiverCourse(IReadOnlyList<(int x, int y)> Cells, (int x, int y) Mouth);

// 水往哪裡去：哪裡是海、低處積成湖、河從山上往低處流。一律照上下左右四邊算，河在區裡就是從四邊流進流出（RiverShape）
internal sealed class Drainage
{
    public bool[,] Sea { get; } = new bool[W, H];
    public bool[,] Lake { get; } = new bool[W, H];
    public List<RiverCourse> Rivers { get; } = new();

    // 最後的高低。陸地上的小窪地已經填平，每一格旁邊都有更低的，一路走下去一定到得了水
    public double[,] Height { get; }

    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;

    // 填窪地時每往外一格至少高這麼多，每格不一樣（1～8 倍），流過平地的河才會彎
    private const double Slope = 1e-6;
    private readonly double[,] slopes = new double[W, H];

    public Drainage(double[,] raw, Random rng)
    {
        Height = raw;
        foreach (var (x, y) in Geography.Cells) slopes[x, y] = Slope * (1 + 7 * rng.NextDouble());
        foreach (var body in Bodies((x, y) => raw[x, y] < Waterline))
            if (body.Count >= LeastSea || body.Any(p => Geography.OnEdge(p.x, p.y))) Mark(Sea, body);

        // 從海往內淹：淹到的高度比地面高，就是積得住水的窪地
        var level = Flood();
        for (var (depth, basins) = (LakeDepth, new bool[W, H]); ; depth += LakeDrop)
        {
            // 太大的留到水位低一點再看
            var large = Bodies((x, y) => level[x, y] - raw[x, y] > depth && (depth == LakeDepth || basins[x, y])).ToList();
            basins = new bool[W, H];
            foreach (var body in large)
                if (body.Count > MostLake) Mark(basins, body);
                else if (body.Count >= LeastLake) Mark(Lake, body);
            if (large.All(b => b.Count <= MostLake)) break;
        }

        // 有了湖再淹一次，剩下的小窪地填平
        Height = Flood();
        PlaceRivers(rng);
    }

    private bool IsWater((int x, int y) p) => Sea[p.x, p.y] || Lake[p.x, p.y];

    private static void Mark(bool[,] map, IEnumerable<(int x, int y)> cells)
    {
        foreach (var (x, y) in cells) map[x, y] = true;
    }

    // 從已經有的水面往內，由低到高一格一格淹過去；陸地每一格都比淹過來的那一格高
    private double[,] Flood()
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
        foreach (var p in Geography.Cells.Where(IsWater)) Reach(p, Height[p.x, p.y]);
        while (queue.TryDequeue(out var at, out _))
            foreach (var n in Geography.Beside(at))
                if (!seen[n.x, n.y]) Reach(n, Math.Max(Height[n.x, n.y], level[at.x, at.y] + slopes[n.x, n.y]));
        return level;
    }

    private void PlaceRivers(Random rng)
    {
        var river = new bool[W, H];
        // 每格山地先抽當不當源頭，再從高的開始流
        var springs = Geography.Cells.Where(p => !IsWater(p) && Height[p.x, p.y] > Mountain && rng.Next(100) < SpringPercent)
            .OrderByDescending(p => Height[p.x, p.y]).ToList();
        foreach (var spring in springs)
        {
            if (Geography.Cells.Any(p => river[p.x, p.y] && Math.Abs(p.x - spring.x) < SpringGap && Math.Abs(p.y - spring.y) < SpringGap)) continue;
            var cells = new List<(int x, int y)>();
            var at = spring;
            while (!IsWater(at) && !river[at.x, at.y])
            {
                cells.Add(at);
                var here = Height[at.x, at.y];
                // 旁邊有水或別條河就流進去，不跟它並排；不然往最低的那一格
                at = Geography.Beside(at).Where(n => Height[n.x, n.y] < here)
                    .OrderBy(n => IsWater(n) ? 0 : river[n.x, n.y] ? 1 : 2).ThenBy(n => Height[n.x, n.y]).First();
            }
            if (cells.Count < ShortestRiver || Abreast(cells, at)) continue;
            Mark(river, cells);
            Rivers.Add(new(cells, at));
        }

        // 有沒有一段貼著別條河或貼著自己：區裡相鄰的河會接起來，並排的會變成一整片，這種就不放
        bool Abreast(List<(int x, int y)> cells, (int x, int y) mouth) => cells.Where((p, i) => Geography.Beside(p).Any(n =>
            river[n.x, n.y] ? i < cells.Count - 1 || n != mouth : cells.IndexOf(n) is >= 0 and var j && Math.Abs(i - j) > 1)).Any();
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
