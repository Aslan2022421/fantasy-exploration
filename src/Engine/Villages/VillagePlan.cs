namespace FantasyExploration.Engine;

// 一間房子：外牆的長方形，圓屋的四個角空著、斜角各往裡補一格牆（VillageBase.FabricateHut）。
// Use 是誰在裡面開店（藍圖名，旅店是 Innkeeper），或是哪一種工作的房子（WorkHouse.Id）；空的是住家
public sealed record House(Rect Walls, bool Round, string Use = "")
{
    public bool IsHome => Use == "";

    // 露天的（豬圈、墓地、焦屋），裡面沒有木地板
    public bool Open => WorkHouses.IsOpen(Use);

    private bool Corner(int x, int y) => (x == Walls.X1 || x == Walls.X2) && (y == Walls.Y1 || y == Walls.Y2);

    public bool Covers(int x, int y) => Walls.Contains(x, y) && !(Round && Corner(x, y));

    // 門也算在牆上
    public bool OnWall(int x, int y) => Covers(x, y) && (Walls.OnEdge(x, y)
        || (Round && (x == Walls.X1 + 1 || x == Walls.X2 - 1) && (y == Walls.Y1 + 1 || y == Walls.Y2 - 1)));

    public IEnumerable<(int x, int y)> Cells => Walls.Cells.Where(p => Covers(p.x, p.y));
}

// 村莊的格局（照 Qud 的 Village.BuildZone）：整區切成一塊一塊（RegionMap），離中央最近的一塊留作廣場，
// 再留最大的一塊蓋旅店，其他夠大的照順序蓋住家，店家在房子之間找空位蓋；最後從一塊走到下一塊，路穿過牆的地方就是門。
// 由世界種子決定，同一區每次算出來都一樣
public sealed class VillagePlan
{
    // 用自己的亂數
    public const int Salt = 70;

    // 幾間住家：Stat.Random(4, 9)。旅店與店家另外算
    public const int FewestHouses = 4, MostHouses = 9;

    // 廣場找離 (40, 13) 最近、縮一格之後長寬至少 6 的那一塊；蓋房子的那一塊縮一格之後長寬至少 5；房子長寬至少抽 6
    private const int CenterX = 40, CenterY = 13, SquareSide = 6, LotSide = 5, HouseSide = 6;

    // 穿牆的花費（VillageBase.CarvePathwaysFromLocations）
    private const int ThroughWall = 999;

    // 店家的外牆多大（自訂）：長寬各從這兩個數之間抽，最小的跟最小的住家一樣
    private const int ShopLeast = 7, ShopMost = 9;

    // 找店家的空位時，最多試幾個位置
    private const int ShopTries = 30;

    // 間數不到、或有房子開不了門就重切；幾乎都是一次就成（tools/Measure 的「村莊」）
    private const int Tries = 200;

    private readonly bool[,] walls = new bool[Zone.Width, Zone.Height];

    // 第一間是首領的；國王住的那一區沒有別的首領，他住城堡（Leaders）
    public List<House> Houses { get; } = new();
    public House LeaderHouse => HouseOf(WorkHouses.Castle) ?? Houses[0];

    // 這一行的房子；沒有是 null
    public House? HouseOf(string use) => Houses.FirstOrDefault(h => h.Use == use);

    // 那一格在哪一間裡；在屋外是 null
    public House? HouseAt(int x, int y) => Houses.FirstOrDefault(h => h.Covers(x, y));
    public List<(int x, int y)> Doors { get; } = new();

    // 廣場裡最大的長方形，中央那一格是村子的中心，路接到這裡
    public Rect Square { get; private set; }

    // 切了幾次才成（量測用）
    public int Tried { get; private set; }

    // 蓋好之後再切一次的每一塊，村民分散在這裡面；廣場是哪一塊
    public List<List<(int x, int y)>> Regions { get; private set; } = new();
    public int SquareRegion { get; private set; }

    // 那一區村莊的格局。路口旁邊不蓋房子
    public static VillagePlan Of(ZoneManager zm, int wx, int wy)
    {
        if (zm.VillagePlans.TryGetValue((wx, wy), out var known)) return known;
        var keep = RoadShape.Mouths(zm, wx, wy).Select(m => (m.x, m.y)).ToList();
        return zm.KeepPlan(wx, wy, Make(new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, Salt)), keep, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageHouses.StyleSalt)),
            zm.HomeOf(wx, wy) == (wx, wy)
                ? VillageTrades.ShopsOf(zm, wx, wy).Prepend(VillageBuilder.Innkeeper).Concat(WorkHouses.Civic(zm, wx, wy)).Concat(WorkHouses.For(zm, wx, wy)).ToList()
                : WorkHouses.Civic(zm, wx, wy)));
    }

    // uses 是要蓋哪幾種房子（House.Use），前面的先挑地；只有住家是 null
    public static VillagePlan Make(Random rng, IReadOnlyList<(int x, int y)> keep, Random styleRng, IReadOnlyList<string>? uses = null)
    {
        for (var i = 0; i < Tries; i++)
            if (new VillagePlan().Lay(rng, keep, styleRng, uses ?? Array.Empty<string>()) is { } plan) { plan.Tried = i + 1; return plan; }
        throw new InvalidOperationException("切不出村莊");
    }

    private VillagePlan? Lay(Random rng, IReadOnlyList<(int x, int y)> keep, Random styleRng, IReadOnlyList<string> uses)
    {
        var map = RegionMap.Open(rng);
        var lots = map.Seeds.Select((_, i) => map.Largest(i).Shrink(1)).ToList();
        var wanted = rng.Next(FewestHouses, MostHouses + 1);
        var squares = Enumerable.Range(0, lots.Count).Where(i => lots[i].Width >= SquareSide && lots[i].Height >= SquareSide && map.Touching(i) > 1).ToList();
        if (squares.Count == 0) return null;
        SquareRegion = squares.MinBy(i => (int)Math.Sqrt((map.Seeds[i].x - CenterX) * (map.Seeds[i].x - CenterX) + (map.Seeds[i].y - CenterY) * (map.Seeds[i].y - CenterY)));
        Square = lots[SquareRegion];
        bool Fits(int i)
        {
            if (i == SquareRegion || lots[i].Width < LotSide || lots[i].Height < LotSide) return false;
            // Qud Village.BuildZone：內側只有一個相鄰分區且至少九格的地，不蓋一般住宅。
            var region = map.Regions[i];
            return region.Count < 9 || region.Any(p => p.x == 0 || p.y == 0 || p.x == Zone.Width - 1 || p.y == Zone.Height - 1) || map.Touching(i) > 1;
        }
        // 旅店或城堡佔最大的一塊，整塊蓋滿；蓋不下就換下一塊
        var inn = -1;
        var grand = uses.FirstOrDefault(u => u is VillageBuilder.Innkeeper or WorkHouses.Castle);
        if (grand != null)
            foreach (var i in Enumerable.Range(0, lots.Count).Where(i => Fits(i) && lots[i].Width >= ShopLeast && lots[i].Height >= ShopLeast).OrderByDescending(i => lots[i].Width * lots[i].Height))
                if (Raise(new House(lots[i], false, grand), keep)) { inn = i; break; }
        for (var i = 0; i < lots.Count && Houses.Count(h => h.IsHome) < wanted; i++)
            if (i != inn && Fits(i)) Build(lots[i], keep, rng, styleRng);
        if (Houses.Count(h => h.IsHome) < FewestHouses) return null;
        // 旅店的二樓要排得出客房，也不能比一般住家小，不然整座重切
        if (grand != null && HouseOf(grand) is { Walls: var big } && (Math.Max(big.Width, big.Height) < VillageBuilder.InnLength
            || big.Width * big.Height < Houses.Where(h => h.IsHome).Average(h => h.Walls.Width * h.Walls.Height))) return null;
        // 城堡裡面至少 11×6（舊版 v0.1.7 的 castle）
        if (HouseOf(WorkHouses.Castle) is { Walls: var keepWalls } && (Math.Max(keepWalls.Width, keepWalls.Height) < 13 || Math.Min(keepWalls.Width, keepWalls.Height) < 8)) return null;
        // 每一塊的起點移到長方形的中央（PopulationLayout），房子的就在屋裡
        var seeds = lots.Select(l => l.Center).ToList();
        foreach (var use in uses.Where(u => u != grand))
            if (Squeeze(use, keep, rng, styleRng) is { } shop)
            {
                // 別塊地的起點讓店蓋住了，移到最近的屋外空地，不然路會在店的牆上多開一扇通不出去的門
                for (var i = 0; i < seeds.Count; i++)
                    if (shop.Covers(seeds[i].x, seeds[i].y))
                        seeds[i] = GameState.Around(seeds[i].x, seeds[i].y).First(p => HouseAt(p.x, p.y) == null && !seeds.Contains(p));
                seeds.Add(shop.Walls.Center);
            }
        // 工作的房子一間都塞不下就整座重切，村民才有地方去
        var works = uses.Where(u => u != grand && WorkHouses.Of(u) != null).ToList();
        if (works.Count > 0 && works.All(u => HouseOf(u) == null)) return null;
        // 村長家排第一
        if (inn >= 0) (Houses[0], Houses[1]) = (Houses[1], Houses[0]);
        CutDoors(seeds, rng);
        if (Houses.Any(h => !Doors.Any(d => h.OnWall(d.x, d.y)))) return null;
        Regions = map.Again(walls, seeds, rng).Regions;
        return this;
    }

    // 一間房子的大小與位置（FabricateHut）。擋到路口、或把空地圍成走不出去的死角就不蓋，換下一塊
    private void Build(Rect lot, IReadOnlyList<(int x, int y)> keep, Random rng, Random styleRng)
    {
        int Side(int most) => Math.Max(HouseSide, rng.Next(most - 2, most + 1));
        var ((cx, cy), w, h) = (lot.Center, Side(lot.Width), Side(lot.Height));
        Raise(new House(new Rect(cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), VillageHouses.IsRound(styleRng)), keep);
    }

    // 蓋得下就記下來，回傳有沒有蓋成
    private bool Raise(House house, IReadOnlyList<(int x, int y)> keep)
    {
        if (keep.Any(k => k.x >= house.Walls.X1 - 1 && k.x <= house.Walls.X2 + 1 && k.y >= house.Walls.Y1 - 1 && k.y <= house.Walls.Y2 + 1)) return false;
        Houses.Add(house);
        if (!OneOutdoors()) { Houses.RemoveAt(Houses.Count - 1); return false; }
        foreach (var (x, y) in house.Cells) walls[x, y] = house.OnWall(x, y);
        return true;
    }

    // 店家：在房子之間找離廣場近的空位，跟別的房子至少隔一格；抽到的大小放不下，再用最小的找一次。還是找不到就把一間住家改成店，住家只剩最少的間數時不改。
    // 新蓋的才回傳，改的本來就有起點
    private House? Squeeze(string use, IReadOnlyList<(int x, int y)> keep, Random rng, Random styleRng)
    {
        var size = (rng.Next(ShopLeast, ShopMost + 1), rng.Next(ShopLeast, ShopMost + 1));
        bool Apart(Rect a, Rect b) => a.X2 + 1 < b.X1 || b.X2 + 1 < a.X1 || a.Y2 + 1 < b.Y1 || b.Y2 + 1 < a.Y1;
        var round = VillageHouses.IsRound(styleRng);
        foreach (var (w, h) in new[] { size, (ShopLeast, ShopLeast) }.Distinct())
        {
            var spots = (from x in Enumerable.Range(1, Zone.Width - w - 1) from y in Enumerable.Range(1, Zone.Height - h - 1)
                         let walls = new Rect(x, y, x + w - 1, y + h - 1)
                         where Apart(walls, Square) && Houses.All(o => Apart(walls, o.Walls))
                         let far = Math.Abs(walls.Center.x - Square.Center.x) + Math.Abs(walls.Center.y - Square.Center.y)
                         orderby far, x, y select walls).Take(ShopTries);
            foreach (var walls in spots)
                if (Raise(new House(walls, round, use), keep)) return Houses[^1];
        }
        var home = Houses.FindLastIndex(o => o.IsHome);
        if (Houses.Count(o => o.IsHome) > FewestHouses) Houses[home] = Houses[home] with { Use = use };
        return null;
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
