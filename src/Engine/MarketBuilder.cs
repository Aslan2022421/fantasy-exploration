namespace FantasyExploration.Engine;

// 市集的一區（照 Qud 的 XRL.World.ZoneBuilders.SixDayTents）：先畫路，路以外的地分成一塊一塊，
// 每一塊抽成帳篷、牲口欄或空地。沒有野外的生物、水池、樓梯（Worlds.xml 的 SixDayStilt 只有 SaltDunes 與 SixDayTents）
public static class MarketBuilder
{
    // 帳篷、牲口欄每邊至少幾格；牲口欄的機率
    public const int LeastSide = 6, PenPercent = 15;

    // 一區 3～4 頂帳篷，東南那一區至少 4 頂
    public const int LeastTents = 3, MostTents = 4, SoutheastTents = 4;

    // 一塊地最多幾格；東南那一區放不下 4 頂時每次加 100 重分，加到 2000 為止
    private const int PlotSize = 300, PlotStep = 100, PlotMost = 2000;

    public const string Canvas = "CanvasWall", Fence = "Fence", Gate = "FenceGate", HutWall = "PlankWall";

    // 各區的路從哪裡到哪裡，照 (x, y) 是九區裡的第幾區。正中央那一區 Qud 是大教堂，這裡只有一條從南邊進來的路
    private static readonly Dictionary<(int x, int y), ((int x, int y) From, (int x, int y) To)[]> Paths = new()
    {
        [(0, 0)] = new[] { ((38, 12), (79, 12)), ((38, 12), (38, 24)) },
        [(1, 0)] = new[] { ((0, 12), (79, 12)) },
        [(2, 0)] = new[] { ((0, 12), (38, 12)), ((38, 12), (38, 24)) },
        [(0, 1)] = new[] { ((38, 0), (38, 24)) },
        [(1, 1)] = new[] { ((38, 24), (38, 12)) },
        [(2, 1)] = new[] { ((38, 0), (38, 24)) },
        [(0, 2)] = new[] { ((38, 12), (79, 12)), ((38, 0), (38, 12)) },
        [(1, 2)] = new[] { ((22, 0), (38, 24)), ((23, 0), (38, 24)), ((38, 0), (38, 24)), ((40, 0), (40, 24)), ((38, 12), (0, 12)), ((38, 12), (79, 12)) },
        [(2, 2)] = new[] { ((0, 12), (38, 12)), ((38, 0), (38, 12)) },
    };

    public static Zone Build(ZoneManager zm, Market market, int wx, int wy)
    {
        var rng = new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, Market.ZoneSalt));
        var zone = new Zone { WX = wx, WY = wy, Z = Zone.SurfaceZ, Name = zm.PlaceName(wx, wy), SurfaceTier = zm.SurfaceTierAt(wx, wy) };
        var (ix, iy) = (wx - market.Center.x + 1, wy - market.Center.y + 1);
        var segments = Paths[(ix, iy)].ToList();
        // 世界的路接到落地的那一格
        segments.AddRange(RoadShape.Mouths(zm, wx, wy).Select(m => ((m.x, m.y), Market.LandingSpot)));
        var road = LayPaths(segments, rng);
        LayGround(zone, zm.TerrainAt(wx, wy), road, rng);
        if ((wx, wy) == market.Center) BuildCenter(zone, rng);
        else
        {
            BuildPlots(zone, road, (ix, iy), rng);
            OpenDoors(zone, segments[0].From);
        }
        VillageBuilder.AssignRaces(zone, zm.NationAt(wx, wy), new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, Market.FolkSalt)));
        Person.NamePeople(zone, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, Market.NameSalt)));
        return zone;
    }

    // 正中央那一區：放什麼由使用者定，要蓋的東西寫在這裡。地面與路（從南邊進來到正中間）已經鋪好
    private static void BuildCenter(Zone zone, Random rng) { }

    // 路走過的每一格連周圍一圈都是路（BuildSimplePathWithObject）
    private static bool[,] LayPaths(List<((int x, int y) From, (int x, int y) To)> segments, Random rng)
    {
        var road = new bool[Zone.Width, Zone.Height];
        foreach (var (from, to) in segments)
            foreach (var (x, y) in RoadShape.Route(from, to, (_, _) => 0, rng))
            {
                road[x, y] = true;
                foreach (var n in GameState.Neighbors(x, y)) road[n.x, n.y] = true;
            }
        return road;
    }

    private static void LayGround(Zone zone, string land, bool[,] road, Random rng)
    {
        var (floor, marks) = (Terrains.Tag(land, "Floor"), Terrains.Tag(land, "Marks"));
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                zone.Add(GameObjectFactory.Create(road[x, y] ? RoadShape.Road : rng.Next(8) < 5 ? floor : marks, rng), x, y);
    }

    private static bool Fits(Plot p) => p.Width >= LeastSide && p.Height >= LeastSide;

    private static void BuildPlots(Zone zone, bool[,] road, (int x, int y) at, Random rng)
    {
        var southeast = at == (2, 2);
        var least = southeast ? SoutheastTents : 0;
        var plots = new List<List<(int x, int y)>>();
        for (var size = PlotSize; size <= PlotMost; size += PlotStep)
        {
            plots = MarketPlots.Split(road, size, rng);
            if (plots.Count(p => Fits(MarketPlots.Biggest(p))) >= least) break;
        }
        var (left, built) = (Math.Max(rng.Next(LeastTents, MostTents + 1), least), 0);
        foreach (var cells in plots)
        {
            var plot = MarketPlots.Biggest(cells);
            if (Fits(plot) && rng.Next(100) < PenPercent && built >= least) AddPen(zone, plot, rng);
            else if (Fits(plot) && left > 0)
            {
                var tent = new MarketTent(plot, Facing(plot.Center, at), rng);
                foreach (var (x, y) in tent.Walls) AddWall(zone, Canvas, x, y, Glyph(tent.Walls.Append(tent.Door).ToHashSet(), x, y), rng);
                MarketStalls.Furnish(zone, tent, MarketStalls.Pick(southeast, built, rng), rng);
                (left, built) = (left - 1, built + 1);
            }
            else Scatter(zone, cells, Populations.Roll("Market Field", rng), rng);
        }
    }

    // 口朝哪邊：這一區分成九宮格，帳篷在上面就朝下、在左邊就朝右；在正中間就照這一區是市集的哪一邊
    private static Roads.Sides Facing((int x, int y) center, (int x, int y) zoneAt)
    {
        var (x, y) = (center.x * 3 / Zone.Width, center.y * 3 / Zone.Height);
        if ((x, y) == (1, 1)) (x, y) = zoneAt;
        return y == 0 ? Roads.Sides.South : y == 2 ? Roads.Sides.North : x == 0 ? Roads.Sides.East : Roads.Sides.West;
    }

    // ---- 牲口欄 ----

    // 柵欄圍一圈，一邊有柵門；離門遠的角落一間 4×4 的小屋，門跟柵門同一邊。左右哪個角落各半
    private static void AddPen(Zone zone, Plot plot, Random rng)
    {
        var side = Roads.Ways[rng.Next(4)].Side;
        var gate = MarketTent.DoorOn(plot, side, 2, rng);
        var second = rng.Next(2) == 1;
        var (top, west) = side switch
        {
            Roads.Sides.North => (false, second),
            Roads.Sides.South => (true, second),
            Roads.Sides.East => (second, true),
            _ => (second, false),
        };
        const int hutSide = 4;
        var (hx, hy) = (west ? plot.X1 : plot.X2 - hutSide + 1, top ? plot.Y1 : plot.Y2 - hutSide + 1);
        var hut = new Plot(hx, hy, hx + hutSide - 1, hy + hutSide - 1);
        var door = MarketTent.DoorOn(hut, side, 1, rng);
        foreach (var (x, y) in Edge(hut))
            if ((x, y) == door) AddThing(zone, "Door", x, y, rng);
            else AddWall(zone, HutWall, x, y, null, rng);
        foreach (var (x, y) in Edge(plot).Where(p => !hut.Contains(p.x, p.y)))
            if ((x, y) == gate) AddThing(zone, Gate, x, y, rng);
            else AddWall(zone, Fence, x, y, null, rng);
        var yard = Cells(plot.Shrink(1)).Where(p => !hut.Contains(p.x, p.y)).ToList();
        Scatter(zone, yard, Populations.Roll("Market Pen", rng), rng);
        Scatter(zone, Cells(hut.Shrink(1)).ToList(), Populations.Roll("Market Pen Hut", rng), rng);
    }

    private static IEnumerable<(int x, int y)> Cells(Plot p) =>
        from x in Enumerable.Range(p.X1, p.Width) from y in Enumerable.Range(p.Y1, p.Height) select (x, y);

    private static IEnumerable<(int x, int y)> Edge(Plot p) => Cells(p).Where(c => !p.Shrink(1).Contains(c.x, c.y));

    // ---- 放東西 ----

    // 把抽到的東西散在這幾格的空地上；營火放在最中間
    private static void Scatter(Zone zone, List<(int x, int y)> cells, List<(string Blueprint, int Count)> things, Random rng)
    {
        var free = cells.Where(p => zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor"))).OrderBy(p => p).ToList();
        foreach (var (blueprint, count) in things)
            for (var left = count; left > 0 && free.Count > 0; left--)
            {
                var (cx, cy) = (free.Average(p => p.x), free.Average(p => p.y));
                var at = blueprint == "Campfire" ? free.MinBy(p => Math.Abs(p.x - cx) + Math.Abs(p.y - cy)) : free[rng.Next(free.Count)];
                free.Remove(at);
                var kind = GameObjectFactory.Template(blueprint)!;
                if (kind.HasPart<Talker>()) AddPerson(zone, blueprint, at.x, at.y, rng);
                else if (kind.IsCreature) VillageBuilder.Place(zone, blueprint, at.x, at.y, rng, zone.Tier);
                else AddThing(zone, blueprint, at.x, at.y, rng);
            }
    }

    // 市集的人：身上帶的是同名的表
    internal static void AddPerson(Zone zone, string blueprint, int x, int y, Random rng)
    {
        var o = VillageBuilder.Place(zone, blueprint, x, y, rng, zone.Tier);
        o.GetPart<Brain>()!.Faction = Market.Faction;
        foreach (var item in Populations.Create(blueprint, zone.Tier, rng)) o.GetPart<Inventory>()!.Add(item);
    }

    private static void AddThing(Zone zone, string blueprint, int x, int y, Random rng) => zone.Add(GameObjectFactory.Create(blueprint, rng, zone.Tier), x, y);

    private static void AddWall(Zone zone, string blueprint, int x, int y, string? glyph, Random rng)
    {
        var wall = GameObjectFactory.Create(blueprint, rng);
        if (glyph != null) wall.GetPart<Render>()!.RenderString = glyph;
        zone.Add(wall, x, y);
    }

    // 帆布牆接到哪幾邊就畫哪一種線；口那一格也算接著，牆頭才不會歪
    private static string Glyph(HashSet<(int x, int y)> walls, int x, int y)
    {
        var sides = Roads.Ways.Where(w => walls.Contains((x + w.DX, y + w.DY))).Aggregate(Roads.Sides.None, (s, w) => s | w.Side);
        return Roads.Glyph(sides);
    }

    // 每個口都要從路上走得到：樹剛好圍住的（很少）就把這一區的樹拿掉
    private static void OpenDoors(Zone zone, (int x, int y) from)
    {
        if (Unreached(zone, from).Count == 0) return;
        foreach (var tree in zone.AllObjects().Where(o => o.HasTag("Tree")).ToList()) zone.Remove(tree);
    }

    // 攤商、牲口欄的門與小屋的門，從路上走不到的有哪些；帳篷的口沒有東西，看裡面的攤商走不走得到
    public static List<GameObject> Unreached(Zone zone, (int x, int y) from)
    {
        var reach = ZoneBuilder.Reachable(zone, from.x, from.y);
        return zone.AllObjects().Where(o => (o.HasPart<Door>() || o.HasPart<Talker>() || o.HasPart<Container>()) && !reach[o.X, o.Y]).ToList();
    }
}
