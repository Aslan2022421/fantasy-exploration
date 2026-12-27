namespace FantasyExploration.Engine;

// 一間房子：外牆的長方形，圓屋的四個角空著、斜角各往裡補一格牆（VillageBase.FabricateHut）
public sealed record House(Rect Walls, bool Round)
{
    private bool Corner(int x, int y) => (x == Walls.X1 || x == Walls.X2) && (y == Walls.Y1 || y == Walls.Y2);

    public bool Covers(int x, int y) => Walls.Contains(x, y) && !(Round && Corner(x, y));

    // 門也算在牆上
    public bool OnWall(int x, int y) => Covers(x, y) && (Walls.OnEdge(x, y)
        || (Round && (x == Walls.X1 + 1 || x == Walls.X2 - 1) && (y == Walls.Y1 + 1 || y == Walls.Y2 - 1)));

    public IEnumerable<(int x, int y)> Cells => Walls.Cells.Where(p => Covers(p.x, p.y));
}

// 村莊的格局（照 Qud 的 Village.BuildZone）：整區切成一塊一塊（RegionMap），離中央最近的一塊留作廣場，
// 其他夠大的照順序蓋房子，再從一塊走到下一塊，路穿過牆的地方就是門。由世界種子決定，同一區每次算出來都一樣
public sealed class VillagePlan
{
    // 用自己的亂數
    public const int Salt = 70;

    // 幾間房子：Stat.Random(4, 9)
    public const int FewestHouses = 4, MostHouses = 9;

    // 廣場找離 (40, 13) 最近、縮一格之後長寬至少 6 的那一塊；蓋房子的那一塊縮一格之後長寬至少 5；房子長寬至少抽 6
    private const int CenterX = 40, CenterY = 13, SquareSide = 6, LotSide = 5, HouseSide = 6;

    // 穿牆的花費（VillageBase.CarvePathwaysFromLocations）
    private const int ThroughWall = 999;

    // 間數不到、或有房子開不了門就重切；幾乎都是一次就成（tools/Measure 的「村莊」）
    private const int Tries = 200;

    private readonly bool[,] walls = new bool[Zone.Width, Zone.Height];

    // 第一間是村長的
    public List<House> Houses { get; } = new();
    public List<(int x, int y)> Doors { get; } = new();

    // 廣場裡最大的長方形，中央那一格是村子的中心，路接到這裡
    public Rect Square { get; private set; }

    // 切了幾次才成（量測用）
    public int Tried { get; private set; }

    // 蓋好之後再切一次的每一塊，村民分散在這裡面；廣場是哪一塊
    public List<List<(int x, int y)>> Regions { get; private set; } = new();
    public int SquareRegion { get; private set; }

    // 那一區村莊的格局。路口、往下的樓梯（只有舊存檔的村莊有）旁邊不蓋房子；舊存檔的世界全是方屋
    public static VillagePlan Of(ZoneManager zm, int wx, int wy)
    {
        if (zm.VillagePlans.TryGetValue((wx, wy, zm.Plain), out var known)) return known;
        var keep = RoadShape.Mouths(zm, wx, wy).Select(m => (m.x, m.y)).ToList();
        if (zm.HasStairsDown(wx, wy, Zone.SurfaceZ)) keep.Add(zm.StairsDownPosition(wx, wy, Zone.SurfaceZ));
        return zm.VillagePlans[(wx, wy, zm.Plain)] = Make(new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, Salt)), keep, zm.Cards == null ? null : new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageHouses.StyleSalt)));
    }

    public static VillagePlan Make(Random rng, IReadOnlyList<(int x, int y)> keep, Random? styleRng = null)
    {
        for (var i = 0; i < Tries; i++)
            if (new VillagePlan().Lay(rng, keep, styleRng) is { } plan) { plan.Tried = i + 1; return plan; }
        throw new InvalidOperationException("切不出村莊");
    }

    private VillagePlan? Lay(Random rng, IReadOnlyList<(int x, int y)> keep, Random? styleRng)
    {
        var map = RegionMap.Open(rng);
        var lots = map.Seeds.Select((_, i) => map.Largest(i).Shrink(1)).ToList();
        var wanted = rng.Next(FewestHouses, MostHouses + 1);
        var squares = Enumerable.Range(0, lots.Count).Where(i => lots[i].Width >= SquareSide && lots[i].Height >= SquareSide && map.Touching(i) > 1).ToList();
        if (squares.Count == 0) return null;
        SquareRegion = squares.MinBy(i => (int)Math.Sqrt((map.Seeds[i].x - CenterX) * (map.Seeds[i].x - CenterX) + (map.Seeds[i].y - CenterY) * (map.Seeds[i].y - CenterY)));
        Square = lots[SquareRegion];
        for (var i = 0; i < lots.Count && Houses.Count < wanted; i++)
        {
            if (i == SquareRegion || lots[i].Width < LotSide || lots[i].Height < LotSide) continue;
            // Qud Village.BuildZone：內側只有一個相鄰分區且至少九格的地，不蓋一般住宅。
            var region = map.Regions[i];
            if (region.Count >= 9 && !region.Any(p => p.x == 0 || p.y == 0 || p.x == Zone.Width - 1 || p.y == Zone.Height - 1)
                && map.Touching(i) <= 1) continue;
            Build(lots[i], keep, rng, styleRng);
        }
        if (Houses.Count < FewestHouses) return null;

        // 每一塊的起點移到長方形的中央（PopulationLayout），房子的就在屋裡
        var seeds = lots.Select(l => l.Center).ToList();
        CutDoors(seeds, rng);
        if (Houses.Any(h => !Doors.Any(d => h.OnWall(d.x, d.y)))) return null;
        Regions = map.Again(walls, seeds, rng).Regions;
        return this;
    }

    // 一間房子的大小與位置（FabricateHut）。擋到路口、或把空地圍成走不出去的死角就不蓋，換下一塊
    private void Build(Rect lot, IReadOnlyList<(int x, int y)> keep, Random rng, Random? styleRng)
    {
        int Side(int most) => Math.Max(HouseSide, rng.Next(most - 2, most + 1));
        var ((cx, cy), w, h) = (lot.Center, Side(lot.Width), Side(lot.Height));
        var house = new House(new Rect(cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), styleRng != null && VillageHouses.IsRound(styleRng));
        if (keep.Any(k => k.x >= house.Walls.X1 - 1 && k.x <= house.Walls.X2 + 1 && k.y >= house.Walls.Y1 - 1 && k.y <= house.Walls.Y2 + 1)) return;
        Houses.Add(house);
        if (!OneOutdoors()) { Houses.RemoveAt(Houses.Count - 1); return; }
        foreach (var (x, y) in house.Cells) walls[x, y] = house.OnWall(x, y);
    }

    // 屋外的空地是不是全部連在一起（上下左右）
    private bool OneOutdoors()
    {
        var (done, left) = (new bool[Zone.Width, Zone.Height], Zone.Width * Zone.Height);
        foreach (var (x, y) in Houses.SelectMany(h => h.Cells)) (done[x, y], left) = (true, left - 1);
        var queue = new Queue<(int x, int y)>();
        void Reach(int x, int y)
        {
            if (!Zone.Inside(x, y) || done[x, y]) return;
            (done[x, y], left) = (true, left - 1);
            queue.Enqueue((x, y));
        }
        Reach(Square.Center.x, Square.Center.y);
        while (queue.TryDequeue(out var at))
            foreach (var w in Roads.Ways) Reach(at.x + w.DX, at.y + w.DY);
        return left == 0;
    }

    // 照順序把每一塊接到已經接好的裡面最近的一塊，路穿過牆的地方開門（CarvePathwaysFromLocations）。
    // 只在直的牆上開，兩側是牆、前後是空的，才不會像 clearDegenerateDoors 要拆掉
    private void CutDoors(List<(int x, int y)> seeds, Random rng)
    {
        bool Wall(int x, int y) => Zone.Inside(x, y) && walls[x, y];
        bool Open(int x, int y) => Zone.Inside(x, y) && !walls[x, y] && !Doors.Contains((x, y));
        bool Straight(int x, int y) => (Wall(x - 1, y) && Wall(x + 1, y) && Open(x, y - 1) && Open(x, y + 1)) || (Wall(x, y - 1) && Wall(x, y + 1) && Open(x - 1, y) && Open(x + 1, y));
        for (var i = 1; i < seeds.Count; i++)
        {
            var to = seeds[i];
            var from = seeds.Take(i).MinBy(s => (s.x - to.x) * (s.x - to.x) + (s.y - to.y) * (s.y - to.y));
            foreach (var (x, y) in RoadShape.Route(from, to, (x, y) => !walls[x, y] ? 0 : Straight(x, y) ? ThroughWall : RoadShape.Blocked, rng))
            {
                if (!walls[x, y]) continue;
                walls[x, y] = false;
                Doors.Add((x, y));
            }
        }
    }
}
