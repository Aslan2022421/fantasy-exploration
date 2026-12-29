namespace FantasyExploration.Engine;

// 一個國家：首都在世界地圖的哪一格、國土幾格、各族占的地（種族 Id 對格數，生成後就固定）
public sealed record Nation(int Id, (int x, int y) Capital, int Size, IReadOnlyDictionary<string, int> Land)
{
    // 國名：從首都那一族的名單抽，同一個世界不重複；用完了抽人類的
    public string Name { get; init; } = "";

    // 第二個家長另外抽的機率（%），其他時候跟第一個同族。使用者要混血稀有一點，30 是 Claude 定的：全世界約一成村民是混血
    public const int OtherParentPercent = 30;

    // 一個村民的父母各是哪一族，照各族占的地抽（使用者定）；兩個不一樣就是混血
    public (Race, Race) PickParents(Random rng)
    {
        var first = PickRace(rng);
        return (first, rng.Next(100) < OtherParentPercent ? PickRace(rng) : first);
    }

    private Race PickRace(Random rng)
    {
        var left = rng.Next(Land.Values.Sum());
        foreach (var (race, cells) in Land)
            if ((left -= cells) < 0) return Races.Get(race);
        throw new InvalidOperationException("國家沒有國土");
    }
}

// 世界上的種族與國家，一格是世界地圖的一格，由世界種子決定，不用存檔。
// 種族的分布照 Azgaar 的 cultures-generator.ts（MIT）：每一族有幾支（Race.Branches），從裡面抽出 12 支，各從一個地方往外擴張，每支擴張力不同。
// 國家照 Fantasy Map Simulator 的 generateStatesOnProvinces：首都彼此隔開，每國擴張力不同，往外佔地；一國的種族比例照各族占的地（使用者定）。
// 翻山、過河的花費也照它，國界多半停在山與大河；兩邊看氣溫的部分不做
public sealed class Nations
{
    // 幾個國家（Fantasy Map Simulator 的 startNations 預設）
    public const int Count = 12;

    // 世界上最多幾支種族（Azgaar 的 cultures.limit 預設）
    public const int MostBranches = 12;

    // 擴張的花費：原生的地形 10（兩邊一樣）；分布種族時換地形加 20、別種地形的花費乘 2（Azgaar 的 getBiomeCost、biomeChangeCost）；
    // 國家每佔一格加 10，同一支的地 −9、別支的地和水 +100（Fantasy Map Simulator 的 s$u）；水 1000（l$o，分布種族時也用這個）
    private const double Native = 10, Change = 20, Foreign = 2, Step = 10, SameBranch = -9, OtherBranch = 100, Water = 1000;

    // 別種地形的花費用走過去要多久（TerrainTravel.Segments，照 Qud）；兩邊都有草原，拿它對齊：我們 1000、Fantasy Map Simulator 50
    private const double SegmentsPerCost = 1000 / 50.0;

    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;
    private readonly string[,] land = new string[W, H];
    private readonly Dictionary<string, double> costs = new();
    private readonly int[,] branch, owner;
    private readonly List<string> branches;

    public IReadOnlyList<Nation> All { get; }

    // 首都與種族的起點都在走得到的陸地上
    public Nations(int seed, Terrains terrains)
    {
        var rng = new Random(seed);
        foreach (var (x, y) in Cells())
        {
            var kind = land[x, y] = terrains.At(x, y);
            if (!costs.ContainsKey(kind)) costs[kind] = GameObjectFactory.Template(kind)!.GetPart<TerrainTravel>()!.Segments / SegmentsPerCost;
        }
        var dry = Cells().Where(p => !IsWater(p.x, p.y)).ToList();
        var starts = dry.Where(p => terrains.CanReach(p.x, p.y)).ToList();

        branches = PickBranches(Races.All.SelectMany(r => r.Branches.Select(odd => (r.Id, odd))).ToList(), rng);
        // Azgaar 的 placeCenter：隔多遠從（寬＋高）÷2÷幾支開始，放不下就乘 0.9 再試
        var centers = Spread(starts, branches.Count, (W + H) / 2.0 / branches.Count, 0.9, rng);
        // defineCultureExpansionism：（0～1 × 4 ÷ 2 ＋ 1），取一位小數
        var growth = centers.Select(_ => Math.Round(rng.NextDouble() * 2 + 1, 1)).ToList();
        branch = Grow(centers, growth, (home, from, to) => (home == to ? Native : costs[to] * Foreign) + (from == to ? 0 : Change), null);

        // 首都隔多遠從「面積 ÷ 國家數」的平方根開始，放不下就除以 1.2 再試；擴張力 1～6，取一位小數
        var capitals = Spread(starts, Count, Math.Sqrt(W * H / (double)Count), 1 / 1.2, rng);
        var power = capitals.Select(_ => Math.Round(rng.NextDouble() * 5 + 1, 1)).ToList();
        owner = Grow(capitals, power, (home, _, to) => home == to ? Native : costs[to], branch, (x, y) => Barrier(terrains.Land, x, y));

        All = capitals.Select((c, i) =>
        {
            var mine = dry.Where(p => owner[p.x, p.y] == i).ToList();
            var share = Races.All.Select(r => (r.Id, Cells: mine.Count(p => branches[branch[p.x, p.y]] == r.Id))).Where(s => s.Cells > 0).ToDictionary(s => s.Id, s => s.Cells);
            return new Nation(i, c, mine.Count, share);
        }).ToList();
        var used = new HashSet<string>();
        All = All.Select(n =>
        {
            var own = Names.Nations(RaceAt(n.Capital.x, n.Capital.y).Id);
            var name = Names.Pick(own.Any(o => !used.Contains(o)) ? own : Names.Nations(Races.All[0].Id), used, rng);
            used.Add(name);
            return n with { Name = name };
        }).ToList();
    }

    // Azgaar 的 selectCultures：不超過上限就全放；不然每次隨便挑一支，照它的機率留下來，沒留下就重挑
    private static List<string> PickBranches(List<(string Race, double Odd)> all, Random rng)
    {
        if (all.Count <= MostBranches) return all.Select(b => b.Race).ToList();
        var picked = new List<string>();
        while (picked.Count < MostBranches)
        {
            var i = rng.Next(all.Count);
            if (rng.NextDouble() >= all[i].Odd) continue;
            picked.Add(all[i].Race);
            all.RemoveAt(i);
        }
        return picked;
    }

    // 世界地圖那一格是哪一國的、住哪一族
    public Nation At(int mx, int my) => All[owner[mx, my]];

    // 國土上有哪些地形（不重複）
    public IEnumerable<string> LandsOf(Nation n) => Cells().Where(c => owner[c.x, c.y] == n.Id).Select(c => land[c.x, c.y]).Distinct();

    // 接壤最長的鄰國；水不算，四周都是水的沒有
    public Nation? NeighborOf(Nation n) => (from c in Cells() where owner[c.x, c.y] == n.Id && !IsWater(c.x, c.y)
        from d in new[] { (x: 0, y: -1), (x: 1, y: 0), (x: 0, y: 1), (x: -1, y: 0) }
        let at = (x: c.x + d.x, y: c.y + d.y)
        where at.x >= 0 && at.y >= 0 && at.x < W && at.y < H && !IsWater(at.x, at.y) && owner[at.x, at.y] != n.Id
        group at by owner[at.x, at.y] into g orderby g.Count() descending, g.Key select All[g.Key]).FirstOrDefault();

    public Race RaceAt(int mx, int my) => Races.Get(branches[branch[mx, my]]);

    private static IEnumerable<(int x, int y)> Cells() => from x in Enumerable.Range(0, W) from y in Enumerable.Range(0, H) select (x, y);

    private bool IsWater(int x, int y) => TerrainFeatures.IsOpenWater(land[x, y]);

    // 挑幾個彼此至少隔 apart 的地方；一輪放不滿就縮短距離重來
    private static List<(int x, int y)> Spread(List<(int x, int y)> from, int count, double apart, double shrink, Random rng)
    {
        var order = from.OrderBy(_ => rng.Next()).ToList();
        while (true)
        {
            var picked = new List<(int x, int y)>();
            foreach (var p in order)
            {
                if (picked.Any(q => (p.x - q.x) * (p.x - q.x) + (p.y - q.y) * (p.y - q.y) < apart * apart)) continue;
                picked.Add(p);
                if (picked.Count == count) return picked;
            }
            apart *= shrink;
        }
    }

    // 國家踏進那一格另外多花多少：山、高地、河（Fantasy Map Simulator 的 l$o、l$r）
    private static double Barrier(Geography land, int x, int y) =>
        (land.IsMountain(x, y) ? LandNumbers.MountainCost : land.Height(x, y) >= LandNumbers.HighGround ? LandNumbers.HighGroundCost : 0)
        + (land.IsRiver(x, y) ? Math.Clamp(land.Flow(x, y) * LandNumbers.RiverCostPerFlow, LandNumbers.LeastRiverCost, LandNumbers.MostRiverCost) : 0);

    // 每一支從自己的起點往外佔，最便宜的先到；起點不會讓別人佔走。ground 有給的話，每一格再加同一支或別支的花費
    private int[,] Grow(List<(int x, int y)> starts, List<double> power, Func<string, string, string, double> terrain, int[,]? ground, Func<int, int, double>? barrier = null)
    {
        var (taken, cost) = (new int[W, H], new double[W, H]);
        foreach (var (x, y) in Cells()) cost[x, y] = double.PositiveInfinity;
        var edge = new PriorityQueue<(int x, int y, int who), (double, int)>();
        var (order, homes) = (0, starts.ToHashSet());
        for (var i = 0; i < starts.Count; i++)
        {
            var (x, y) = starts[i];
            (taken[x, y], cost[x, y]) = (i, 0);
            edge.Enqueue((x, y, i), (0, order++));
        }
        while (edge.TryDequeue(out var at, out var spent))
        {
            if (taken[at.x, at.y] != at.who || spent.Item1 > cost[at.x, at.y]) continue;
            var (hx, hy) = starts[at.who];
            foreach (var (dx, dy) in new[] { (0, -1), (1, 0), (0, 1), (-1, 0) })
            {
                var (x, y) = (at.x + dx, at.y + dy);
                if (x < 0 || y < 0 || x >= W || y >= H || homes.Contains((x, y))) continue;
                var step = IsWater(x, y) ? Water : terrain(land[hx, hy], land[at.x, at.y], land[x, y]) + (barrier?.Invoke(x, y) ?? 0);
                var total = spent.Item1 + (ground == null
                    ? step / power[at.who]
                    : Step + Math.Max(0, step + (!IsWater(x, y) && ground[x, y] == ground[hx, hy] ? SameBranch : OtherBranch)) / power[at.who]);
                if (total >= cost[x, y]) continue;
                (taken[x, y], cost[x, y]) = (at.who, total);
                edge.Enqueue((x, y, at.who), (total, order++));
            }
        }
        return taken;
    }
}
