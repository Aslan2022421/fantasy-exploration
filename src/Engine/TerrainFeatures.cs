namespace FantasyExploration.Engine;

// 蓋在世界地圖一圈一圈地形上面的東西：一座大湖、湖邊的珊瑚礁、幾條河，以及散布的隕坑、廢墟、古城。
// 大小與數量都是自訂。tiers 是每一格原本那一圈的階級
public sealed class TerrainFeatures(string[,] cells, int[,] tiers, Random rng, Noise rough)
{
    public const string Lake = "WorldGreatLake", Reef = "WorldCoralReef", River = "WorldRiver";
    private const int LakeCells = 48, ReefCells = 14;

    // 河走在第 3 階以外；從那一圈的山地或雨林流出來，至少、至多幾格
    private const int RiverFromTier = 3, ShortestRiver = 10, LongestRiver = 34;

    private static readonly (int dx, int dy)[] Sides = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    // 每條河的源頭
    public List<(int x, int y)> Springs { get; } = new();

    public void Place()
    {
        var lake = PlaceLake();
        PlaceReef(lake);
        PlaceRivers(lake);
        Scatter("WorldCraters", 4, 3, t => t == 2);
        Scatter("WorldRuins", 5, 3, t => t is 4 or 5);
        Scatter("WorldAncientCity", 4, 3, t => t >= 6);
    }

    // 一片連著的水域，橫的比直的長；只長在第 5 階以外
    private List<(int x, int y)> PlaceLake()
    {
        var starts = All().Where(p => tiers[p.x, p.y] == 6 && p.x is >= 8 and < ZoneManager.MapWidth - 8 && p.y is >= 3 and < ZoneManager.MapHeight - 3).ToList();
        var center = starts[rng.Next(starts.Count)];
        double Far((int x, int y) p) => Math.Sqrt((p.x - center.x) * (p.x - center.x) / 3.0 + (p.y - center.y) * (p.y - center.y)) + rough.At(p.x * 0.3, p.y * 0.3);
        var lake = new List<(int x, int y)>();
        var seen = new HashSet<(int x, int y)> { center };
        var edge = new PriorityQueue<(int x, int y), double>();
        edge.Enqueue(center, 0);
        while (lake.Count < LakeCells && edge.TryDequeue(out var at, out _))
        {
            lake.Add(at);
            cells[at.x, at.y] = Lake;
            foreach (var n in Beside(at))
                if (tiers[n.x, n.y] >= 5 && seen.Add(n)) edge.Enqueue(n, Far(n));
        }
        return lake;
    }

    // 貼著湖的格子裡，從離開局村最遠的那一格開始往兩邊
    private void PlaceReef(List<(int x, int y)> lake)
    {
        var shore = lake.SelectMany(p => GameState.Neighbors(p.x, p.y)).Distinct().Where(p => cells[p.x, p.y] != Lake).ToList();
        var first = shore.OrderByDescending(p => tiers[p.x, p.y]).ThenByDescending(p => Math.Abs(p.x - ZoneManager.MapWidth / 2) + Math.Abs(p.y - ZoneManager.MapHeight / 2)).First();
        foreach (var (x, y) in shore.OrderBy(p => Math.Abs(p.x - first.x) + Math.Abs(p.y - first.y)).Take(ReefCells)) cells[x, y] = Reef;
    }

    // 一條流進湖裡，一條流到離湖遠的左右那一邊，一條流到上邊或下邊（找不到路就沒有第三條）。河跟河不相連
    private void PlaceRivers(List<(int x, int y)> lake)
    {
        PlaceRiver(lake.SelectMany(Beside).Where(Free));
        var side = lake.Average(p => p.x) < ZoneManager.MapWidth / 2.0 ? ZoneManager.MapWidth - 1 : 0;
        PlaceRiver(Enumerable.Range(0, ZoneManager.MapHeight).Select(y => (side, y)).Where(Free));
        var end = rng.Next(2) * (ZoneManager.MapHeight - 1);
        PlaceRiver(Enumerable.Range(0, ZoneManager.MapWidth).Select(x => (x, end)).Where(Free));
    }

    // 從出海口往回找每一格怎麼走最省（每一格的花費照雜訊，路才會彎），再挑一個夠遠的地方當源頭
    private void PlaceRiver(IEnumerable<(int x, int y)> mouths)
    {
        var from = new Dictionary<(int x, int y), (int x, int y)>();
        var length = new Dictionary<(int x, int y), int>();
        var queue = new PriorityQueue<((int x, int y) At, (int x, int y) From), double>();
        var choices = mouths.Distinct().ToList();
        if (choices.Count == 0) return;
        var mouth = choices[rng.Next(choices.Count)];
        queue.Enqueue((mouth, mouth), 0);
        while (queue.TryDequeue(out var step, out var cost))
        {
            if (!from.TryAdd(step.At, step.From)) continue;
            length[step.At] = step.At == mouth ? 1 : length[step.From] + 1;
            foreach (var n in Beside(step.At))
                if (Free(n) && !from.ContainsKey(n)) queue.Enqueue((n, step.At), cost + 1 + 6 * Math.Abs(rough.At(n.x * 0.25, n.y * 0.25)));
        }
        var springs = length.Where(p => p.Value is >= ShortestRiver and <= LongestRiver && tiers[p.Key.x, p.Key.y] == 4).Select(p => p.Key).Order().ToList();
        if (springs.Count == 0) springs = length.OrderByDescending(p => p.Value).ThenBy(p => p.Key).Take(1).Select(p => p.Key).ToList();
        Springs.Add(springs[rng.Next(springs.Count)]);
        for (var at = Springs[^1]; ; at = from[at])
        {
            cells[at.x, at.y] = River;
            if (at == mouth) return;
        }
    }

    // 河可以流過的格子：第 3 階以外，不是湖與礁，也不貼著別條河
    private bool Free((int x, int y) p) => tiers[p.x, p.y] >= RiverFromTier && cells[p.x, p.y] is not (Lake or Reef or River)
        && !GameState.Neighbors(p.x, p.y).Any(n => cells[n.x, n.y] == River);

    // 幾塊小的，每塊 size 格連在一起，不蓋掉湖、礁、河
    private void Scatter(string land, int patches, int size, Func<int, bool> tier)
    {
        bool Open((int x, int y) p) => tier(tiers[p.x, p.y]) && cells[p.x, p.y] is not (Lake or Reef or River) && cells[p.x, p.y] != land;
        for (var tries = 0; patches > 0 && tries < 500; tries++)
        {
            var at = (x: rng.Next(ZoneManager.MapWidth), y: rng.Next(ZoneManager.MapHeight));
            if (!Open(at) || GameState.Neighbors(at.x, at.y).Any(n => cells[n.x, n.y] == land)) continue;
            var patch = new List<(int x, int y)> { at };
            while (patch.Count < size && patch.SelectMany(Beside).Where(p => Open(p) && !patch.Contains(p)).Distinct().ToList() is { Count: > 0 } more)
                patch.Add(more[rng.Next(more.Count)]);
            if (patch.Count < size) continue;
            foreach (var (x, y) in patch) cells[x, y] = land;
            patches--;
        }
    }

    private static IEnumerable<(int x, int y)> All() =>
        from x in Enumerable.Range(0, ZoneManager.MapWidth) from y in Enumerable.Range(0, ZoneManager.MapHeight) select (x, y);

    private static IEnumerable<(int x, int y)> Beside((int x, int y) p) => Sides.Select(d => (x: p.x + d.dx, y: p.y + d.dy)).Where(OnMap);

    private static bool OnMap((int x, int y) p) => p.x >= 0 && p.y >= 0 && p.x < ZoneManager.MapWidth && p.y < ZoneManager.MapHeight;
}
