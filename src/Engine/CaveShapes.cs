namespace FantasyExploration.Engine;

// 洞穴的形狀（照 Qud 的 ZoneBuilders.Strata）：每區挑兩種岩石，各有自己的形狀，主要的那一種佔大半、另一種成片混進來；
// 再把每一個出入口挖通。只算哪一格是什麼岩石（null 是空地），東西由 ZoneBuilder 放。
// 自訂：Qud 的比例用全世界連續的雜訊決定，這裡每區用自己的亂數擲
public static class CaveShapes
{
    public static readonly string[] Rocks = { "Shale", "Limestone", "Sandstone" };

    private const int W = Zone.Width, H = Zone.Height;

    // 一種岩石的形狀：true 是岩石
    public static bool[,] Shape(string rock, Random rng) => rock switch
    {
        "Limestone" => RandomWalk(rng),
        "Sandstone" => Windy(rng),
        _ => Cellular(rng),
    };

    public static string?[,] Build(IReadOnlyList<(int x, int y)> openings, Random rng)
    {
        var first = rng.Next(Rocks.Length);
        var second = (first + rng.Next(1, Rocks.Length)) % Rocks.Length;
        var (main, other) = (Shape(Rocks[first], rng), Shape(Rocks[second], rng));
        // 成片混進來：低於門檻的地方是另一種（secondaryThreshold 是 0.5 上下 0.2，最多 0.5）
        var patches = new Noise(rng.Next());
        var threshold = 0.3 + 0.2 * rng.NextDouble();
        var cells = new string?[W, H];
        for (var x = 0; x < W; x++)
            for (var y = 0; y < H; y++)
            {
                var isMain = (patches.Fractal(x * 0.01, y * 0.01) + 1) / 2 > threshold;
                // 最外圈一定是岩石，不然會跟隔壁區對不上
                if (Edge(x, y) || (isMain ? main : other)[x, y]) cells[x, y] = Rocks[isMain ? first : second];
            }
        Connect(cells, openings, rng);
        return cells;
    }

    private static bool Edge(int x, int y) => x == 0 || y == 0 || x == W - 1 || y == H - 1;

    // 頁岩：隨機撒洞再平滑（getCaveLayout、CellularGrid）。岩石比例 40～80%、平滑 1～4 次，兩個一起變大；外圍兩格是岩石。
    // 平滑：空格旁有 6 個以上岩石變岩石，岩石旁有 5 個以上才保留
    private static bool[,] Cellular(Random rng)
    {
        var t = rng.NextDouble();
        int percent = 40 + (int)Math.Round(40 * t), passes = 1 + (int)Math.Round(3 * t);
        var rock = new bool[W, H];
        for (var x = 0; x < W; x++)
            for (var y = 0; y < H; y++)
                rock[x, y] = x < 2 || y < 2 || x >= W - 2 || y >= H - 2 || rng.Next(100) < percent;
        for (; passes > 0; passes--)
        {
            var next = new bool[W, H];
            for (var x = 0; x < W; x++)
                for (var y = 0; y < H; y++)
                    next[x, y] = Edge(x, y) || GameState.Neighbors(x, y).Count(p => rock[p.x, p.y]) >= (rock[x, y] ? 5 : 6);
            rock = next;
        }
        return rock;
    }

    // 石灰岩：隨機走路挖（getRandomWalkCaveLayout）。每輪 500 步，最多 3 輪，下一輪從最大一塊實心長方形的中央開始，不到 300 格就停
    private static bool[,] RandomWalk(Random rng)
    {
        var rock = new bool[W, H];
        for (var x = 0; x < W; x++)
            for (var y = 0; y < H; y++) rock[x, y] = true;
        int px = rng.Next(W), py = rng.Next(H);
        for (var round = 0; round < 3; round++)
        {
            for (var step = 0; step < 500; step++)
            {
                rock[px, py] = false;
                var (dx, dy) = rng.Next(4) switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) };
                (px, py) = (Math.Clamp(px + dx, 0, W - 1), Math.Clamp(py + dy, 0, H - 1));
            }
            var (left, top, width, height) = LargestSolid(rock);
            if (width * height <= 300) break;
            (px, py) = (left + width / 2, top + height / 2);
        }
        return rock;
    }

    // 最大的一塊全是岩石的長方形：每一列往上連續幾格岩石，當成長條圖找最大的
    private static (int left, int top, int width, int height) LargestSolid(bool[,] rock)
    {
        var best = (left: 0, top: 0, width: 0, height: 0);
        var up = new int[W + 1];
        for (var y = 0; y < H; y++)
        {
            var stack = new Stack<int>();
            for (var x = 0; x <= W; x++)
            {
                if (x < W) up[x] = rock[x, y] ? up[x] + 1 : 0;
                while (stack.Count > 0 && up[stack.Peek()] >= (x < W ? up[x] : 0))
                {
                    var height = up[stack.Pop()];
                    var left = stack.Count > 0 ? stack.Peek() + 1 : 0;
                    if (height * (x - left) > best.width * best.height) best = (left, y - height + 1, x - left, height);
                }
                stack.Push(x);
            }
        }
        return best;
    }

    // 砂岩：彎曲的長廊（getWindyLayout）。Billow 雜訊是 |n|×2−1，大於 −0.6 的是岩石；頻率 0.05～0.15
    private static bool[,] Windy(Random rng)
    {
        var noise = new Noise(rng.Next());
        var frequency = 0.05 + 0.1 * rng.NextDouble();
        var rock = new bool[W, H];
        for (var x = 0; x < W; x++)
            for (var y = 0; y < H; y++) rock[x, y] = Math.Abs(noise.At(x * frequency, y * frequency)) * 2 - 1 > -0.6;
        return rock;
    }

    // 把出入口全部挖通（ConnectMaze）：從其中一個到其他每一個各找一條路，沿路挖開；路旁 0～4 格（每一步可能再多 1）裡的岩石 75% 跟著挖掉。
    // 出入口不到兩個就在中間補兩個點。只有出入口本身可以在地圖邊緣
    private static void Connect(string?[,] cells, IReadOnlyList<(int x, int y)> openings, Random rng)
    {
        var nodes = openings.OrderBy(_ => rng.Next()).ToList();
        while (nodes.Count < 2)
        {
            nodes.Add((rng.Next(10, 71), rng.Next(5, 16)));
            nodes.Add((rng.Next(10, 71), rng.Next(5, 16)));
        }
        var width = rng.Next(5);
        foreach (var node in nodes.Skip(1))
        {
            var path = Dig(cells, nodes[0], node, rng);
            foreach (var (x, y) in path) cells[x, y] = null;
            foreach (var (x, y) in path)
            {
                var r = width + rng.Next(2);
                for (var nx = Math.Max(1, x - r); nx <= Math.Min(W - 2, x + r); nx++)
                    for (var ny = Math.Max(1, y - r); ny <= Math.Min(H - 2, y + r); ny++)
                        if (rng.Next(100) < 75) cells[nx, ny] = null;
            }
        }
    }

    // 兩點之間最省力的路：空地 1、岩石 3，每一格再隨機加 0～2，才會彎彎曲曲、順著現有的洞走
    private static List<(int x, int y)> Dig(string?[,] cells, (int x, int y) from, (int x, int y) to, Random rng)
    {
        var cost = new int[W, H];
        for (var x = 0; x < W; x++)
            for (var y = 0; y < H; y++) cost[x, y] = (cells[x, y] == null ? 1 : 3) + rng.Next(3);
        var came = new Dictionary<(int x, int y), (int x, int y)> { [to] = to };
        var spent = new Dictionary<(int x, int y), int> { [to] = 0 };
        var queue = new PriorityQueue<(int x, int y), int>();
        queue.Enqueue(to, 0);
        while (queue.TryDequeue(out var at, out var sofar) && at != from)
        {
            if (sofar > spent[at]) continue;
            foreach (var next in GameState.Neighbors(at.x, at.y))
            {
                if (Edge(next.x, next.y) && next != from) continue;
                var total = sofar + cost[next.x, next.y];
                if (spent.TryGetValue(next, out var known) && known <= total) continue;
                spent[next] = total;
                came[next] = at;
                queue.Enqueue(next, total);
            }
        }
        var path = new List<(int x, int y)> { from };
        while (path[^1] != to) path.Add(came[path[^1]]);
        return path;
    }
}
