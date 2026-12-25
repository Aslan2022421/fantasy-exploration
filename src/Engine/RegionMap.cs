namespace FantasyExploration.Engine;

// 長方形，四邊都包含在內
public readonly record struct Rect(int X1, int Y1, int X2, int Y2)
{
    public int Width => X2 - X1 + 1;
    public int Height => Y2 - Y1 + 1;
    public (int x, int y) Center => ((X1 + X2) / 2, (Y1 + Y2) / 2);
    public bool Contains(int x, int y) => x >= X1 && x <= X2 && y >= Y1 && y <= Y2;
    public Rect Shrink(int by) => new(X1 + by, Y1 + by, X2 - by, Y2 - by);
}

// 把一區切成一塊一塊的地（照 Qud 的 Genkit.InfluenceMap）：每一塊從一個起點往八個方向長，長到碰到別塊為止；
// 每一塊長得多快不一樣，大小才會不同。牆不屬於任何一塊
public sealed class RegionMap
{
    // 一塊最多幾格（Village.BuildZone 的 LargestSize() > 150 就再加一個起點）
    private const int MostCells = 150;

    // 每一塊每次長得出去的機率，千分之幾（BuildZone 的 SeedGrowthProbability：Stat.Random(10, 1000)）
    private const int SlowestGrowth = 10, FastestGrowth = 1000;

    private const int None = -1;

    private readonly bool[,] walls;
    private readonly int[] growth;
    private readonly int[,] owner = new int[Zone.Width, Zone.Height];

    public List<(int x, int y)> Seeds { get; }

    // 照起點的順序，每一塊有哪些格子
    public List<List<(int x, int y)>> Regions { get; } = new();

    private RegionMap(bool[,] walls, List<(int x, int y)> seeds, int[] growth, Random rng)
    {
        (this.walls, Seeds, this.growth) = (walls, seeds, growth);
        Grow(rng);
    }

    // 空地上的起點每次都一樣，不看亂數，只算一次
    private static readonly Lazy<List<(int x, int y)>> openSeeds = new(OpenSeeds);

    // 一塊空地切好的樣子，起點固定，形狀由 rng 決定
    public static RegionMap Open(Random rng)
    {
        var seeds = openSeeds.Value.ToList();
        return new RegionMap(new bool[Zone.Width, Zone.Height], seeds, seeds.Select(_ => rng.Next(SlowestGrowth, FastestGrowth + 1)).ToArray(), rng);
    }

    // 蓋了房子之後照新的牆與起點再切一次，長得多快照舊
    public RegionMap Again(bool[,] newWalls, List<(int x, int y)> newSeeds, Random rng) => new(newWalls, newSeeds, growth, rng);

    private void Grow(Random rng)
    {
        for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) owner[x, y] = None;
        var front = new Queue<(int x, int y)>();
        for (var i = 0; i < Seeds.Count; i++)
        {
            Regions.Add(new() { Seeds[i] });
            owner[Seeds[i].x, Seeds[i].y] = i;
            front.Enqueue(Seeds[i]);
        }
        while (front.TryDequeue(out var at))
        {
            var mine = owner[at.x, at.y];
            if (rng.Next(FastestGrowth) >= growth[mine]) { front.Enqueue(at); continue; }
            foreach (var n in GameState.Neighbors(at.x, at.y))
            {
                if (walls[n.x, n.y] || owner[n.x, n.y] != None) continue;
                owner[n.x, n.y] = mine;
                Regions[mine].Add(n);
                front.Enqueue(n);
            }
        }
    }

    // 跟這一塊相鄰的有幾塊
    public int Touching(int region) => Regions[region].SelectMany(p => GameState.Neighbors(p.x, p.y)).Select(n => owner[n.x, n.y]).Where(o => o != None && o != region).Distinct().Count();

    // 這一塊裡面最大的長方形（GridTools.MaxRectByArea）；一樣大的取先找到的
    public Rect Largest(int region)
    {
        var (best, area) = (default(Rect), 0);
        var tall = new int[Zone.Width];
        for (var y = 0; y < Zone.Height; y++)
        {
            for (var x = 0; x < Zone.Width; x++) tall[x] = owner[x, y] == region ? tall[x] + 1 : 0;
            for (var x = 0; x < Zone.Width; x++)
            {
                if (tall[x] == 0) continue;
                int left = x, right = x;
                while (left > 0 && tall[left - 1] >= tall[x]) left--;
                while (right < Zone.Width - 1 && tall[right + 1] >= tall[x]) right++;
                if ((right - left + 1) * tall[x] is var size && size > area) (best, area) = (new Rect(left, y - tall[x] + 1, right, y), size);
            }
        }
        return best;
    }

    // 從角落開始，一直在最大的那一塊裡離起點最遠的格子加起點，直到每一塊都不超過上限（SeedAllUnseeded、AddSeedAtMaximaInLargestSeed）
    private static List<(int x, int y)> OpenSeeds()
    {
        var seeds = new List<(int x, int y)> { (0, 0) };
        while (true)
        {
            var (far, owner, sizes) = (new int[Zone.Width, Zone.Height], new int[Zone.Width, Zone.Height], new int[seeds.Count]);
            for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) owner[x, y] = None;
            var front = new Queue<(int x, int y)>(seeds);
            for (var i = 0; i < seeds.Count; i++) owner[seeds[i].x, seeds[i].y] = i;
            while (front.TryDequeue(out var at))
                foreach (var n in GameState.Neighbors(at.x, at.y))
                {
                    if (owner[n.x, n.y] != None) continue;
                    owner[n.x, n.y] = owner[at.x, at.y];
                    far[n.x, n.y] = far[at.x, at.y] + 1;
                    sizes[owner[at.x, at.y]]++;
                    front.Enqueue(n);
                }
            var largest = Array.IndexOf(sizes, sizes.Max());
            if (sizes[largest] <= MostCells) return seeds;
            seeds.Add((from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where owner[x, y] == largest select (x, y)).MaxBy(p => far[p.x, p.y]));
        }
    }
}
