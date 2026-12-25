namespace FantasyExploration.Engine;

// 市集的一區（照 Qud 的 XRL.World.ZoneBuilders.SixDayTents）：先畫路，路以外的地分成一塊一塊，
// 每一塊抽成帳篷、牲口欄或空地。沒有野外的生物、水池、樓梯。人、牆與東西都是中間那個聚落的（Zone.Home）
public static class MarketBuilder
{
    // 亂數編號：各區怎麼排、種族、名字
    private const int ZoneSalt = 97, FolkSalt = 98, NameSalt = 99;

    // 帳篷、牲口欄每邊至少幾格；牲口欄的機率
    public const int LeastSide = 6, PenPercent = 15;

    // 一區 3～4 頂帳篷，東南那一區至少 4 頂
    public const int LeastTents = 3, MostTents = 4, SoutheastTents = 4;

    // 一塊地最多幾格；東南那一區放不下 4 頂時每次加 100 重分，加到 2000 為止
    private const int PlotSize = 300, PlotStep = 100, PlotMost = 2000;

    public const string Canvas = "CanvasWall", Fence = "Fence", Gate = "FenceGate", HutWall = "PlankWall";

    // 每一區的路都經過這一格，世界的路也接到這裡
    private static readonly (int x, int y) Hub = (38, 12);

    // 各區的路從哪裡到哪裡，照 (x, y) 是九區裡的第幾區；外圍八區連成一圈
    private static readonly Dictionary<(int x, int y), ((int x, int y) From, (int x, int y) To)[]> Paths = new()
    {
        [(0, 0)] = new[] { (Hub, (79, 12)), (Hub, (38, 24)) },
        [(1, 0)] = new[] { (Hub, (0, 12)), (Hub, (79, 12)) },
        [(2, 0)] = new[] { (Hub, (0, 12)), (Hub, (38, 24)) },
        [(0, 1)] = new[] { (Hub, (38, 0)), (Hub, (38, 24)) },
        [(2, 1)] = new[] { (Hub, (38, 0)), (Hub, (38, 24)) },
        [(0, 2)] = new[] { (Hub, (79, 12)), (Hub, (38, 0)) },
        [(1, 2)] = new[] { (Hub, (38, 0)), (Hub, (38, 24)), (Hub, (0, 12)), (Hub, (79, 12)), ((22, 0), (38, 24)), ((23, 0), (38, 24)), ((40, 0), (40, 24)) },
        [(2, 2)] = new[] { (Hub, (0, 12)), (Hub, (38, 0)) },
    };

    public static Zone Build(ZoneManager zm, (int x, int y) home, int wx, int wy)
    {
        Random Rng(int salt) => new(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, salt));
        var rng = Rng(ZoneSalt);
        var zone = new Zone { WX = wx, WY = wy, Z = Zone.SurfaceZ, Home = home, Name = zm.PlaceName(wx, wy), SurfaceTier = zm.SurfaceTierAt(wx, wy) };
        var at = (wx - home.x + 1, wy - home.y + 1);
        var road = LayPaths(Paths[at].Concat(RoadShape.Mouths(zm, wx, wy).Select(m => (Hub, (m.x, m.y)))), rng);
        LayGround(zone, zm.TerrainAt(wx, wy), road, rng);
        BuildPlots(zone, road, at, rng);
        // 每個口都要從路上走得到：樹剛好圍住的（很少）就把這一區的樹拿掉
        if (Unreached(zone).Count > 0) foreach (var tree in zone.AllObjects().Where(o => o.HasTag("Tree")).ToList()) zone.Remove(tree);
        VillageBuilder.AssignRaces(zone, zm.NationAt(wx, wy), Rng(FolkSalt));
        Person.NamePeople(zone, Rng(NameSalt));
        return zone;
    }

    // 路都是寬的，走過的每一格連周圍一圈（BuildSimplePathWithObject）
    private static bool[,] LayPaths(IEnumerable<((int x, int y) From, (int x, int y) To)> segments, Random rng)
    {
        var road = new bool[Zone.Width, Zone.Height];
        foreach (var (from, to) in segments) RoadShape.Draw((from.x, from.y, true), (to.x, to.y, true), (_, _) => 0, (x, y, _) => road[x, y] = true, rng);
        return road;
    }

    private static void LayGround(Zone zone, string land, bool[,] road, Random rng)
    {
        var (floor, marks) = (Terrains.Tag(land, "Floor"), Terrains.Tag(land, "Marks"));
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                zone.Add(GameObjectFactory.Create(road[x, y] ? RoadShape.Road : rng.Next(8) < 5 ? floor : marks, rng), x, y);
    }

    private static void BuildPlots(Zone zone, bool[,] road, (int x, int y) at, Random rng)
    {
        var southeast = at == (2, 2);
        var least = southeast ? SoutheastTents : 0;
        static bool Fits(Rect p) => p.Width >= LeastSide && p.Height >= LeastSide;
        // 每一塊裡最大的長方形，四邊各縮一格留著走路
        List<(List<(int x, int y)> Cells, Rect Plot)> Split(int most)
        {
            var map = RegionMap.Around(road, most, rng);
            return map.Regions.Select((cells, i) => (cells, map.Largest(i).Shrink(1))).ToList();
        }
        var plots = Split(PlotSize);
        for (var size = PlotSize + PlotStep; size <= PlotMost && plots.Count(p => Fits(p.Plot)) < least; size += PlotStep) plots = Split(size);

        var (left, built) = (Math.Max(rng.Next(LeastTents, MostTents + 1), least), 0);
        foreach (var (cells, plot) in plots)
        {
            if (Fits(plot) && rng.Next(100) < PenPercent && built >= least) AddPen(zone, plot, rng);
            else if (Fits(plot) && left > 0)
            {
                var tent = new MarketTent(plot, Facing(plot.Center, at), rng);
                var frame = tent.Walls.Append(tent.Door).ToHashSet();
                foreach (var (x, y) in tent.Walls) AddWall(zone, Canvas, x, y, Glyph(frame, x, y), rng);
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

    // 柵欄圍一圈，一邊有柵門；離門遠的角落一間 4×4 的小屋，門跟柵門同一邊。左右哪個角落各半
    private static void AddPen(Zone zone, Rect plot, Random rng)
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
        var hut = new Rect(hx, hy, hx + hutSide - 1, hy + hutSide - 1);
        var door = MarketTent.DoorOn(hut, side, 1, rng);
        foreach (var (x, y) in hut.Cells.Where(p => hut.OnEdge(p.x, p.y)))
            if ((x, y) == door) zone.Add(GameObjectFactory.Create("Door", rng), x, y);
            else AddWall(zone, HutWall, x, y, null, rng);
        foreach (var (x, y) in plot.Cells.Where(p => plot.OnEdge(p.x, p.y) && !hut.Contains(p.x, p.y)))
            if ((x, y) == gate) zone.Add(GameObjectFactory.Create(Gate, rng), x, y);
            else AddWall(zone, Fence, x, y, null, rng);
        Scatter(zone, plot.Shrink(1).Cells.Where(p => !hut.Contains(p.x, p.y)), Populations.Roll("Market Pen", rng), rng);
        Scatter(zone, hut.Shrink(1).Cells, Populations.Roll("Market Pen Hut", rng), rng);
    }

    // 把抽到的東西散在這幾格的空地上；營火放在最中間。樹與營火沒有主人
    private static void Scatter(Zone zone, IEnumerable<(int x, int y)> cells, List<(string Blueprint, int Count)> things, Random rng)
    {
        var free = cells.Where(p => zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor"))).OrderBy(p => p).ToList();
        foreach (var (blueprint, count) in things)
            for (var left = count; left > 0 && free.Count > 0; left--)
            {
                var at = blueprint == "Campfire" ? Middle(free) : free[rng.Next(free.Count)];
                free.Remove(at);
                var kind = GameObjectFactory.Template(blueprint)!;
                if (kind.HasPart<Talker>()) MarketStalls.AddPerson(zone, blueprint, at.x, at.y, rng);
                else if (kind.IsCreature) VillageBuilder.Place(zone, blueprint, at.x, at.y, rng, zone.Tier);
                else if (kind.HasTag("Tree") || blueprint == "Campfire") zone.Add(GameObjectFactory.Create(blueprint, rng, zone.Tier), at.x, at.y);
                else VillageBuilder.Put(zone, blueprint, at.x, at.y, rng);
            }
    }

    private static (int x, int y) Middle(List<(int x, int y)> cells)
    {
        var (cx, cy) = (cells.Average(p => p.x), cells.Average(p => p.y));
        return cells.MinBy(p => Math.Abs(p.x - cx) + Math.Abs(p.y - cy));
    }

    private static void AddWall(Zone zone, string blueprint, int x, int y, string? glyph, Random rng)
    {
        var wall = GameObjectFactory.Create(blueprint, rng);
        if (glyph != null) wall.GetPart<Render>()!.RenderString = glyph;
        wall.GetPart<Physics>()!.Owner = zone.VillageFaction;
        zone.Add(wall, x, y);
    }

    // 帆布牆接到哪幾邊就畫哪一種線；口那一格也算接著，牆頭才不會歪
    private static string Glyph(HashSet<(int x, int y)> frame, int x, int y) =>
        Roads.Glyph(Roads.Ways.Where(w => frame.Contains((x + w.DX, y + w.DY))).Aggregate(Roads.Sides.None, (s, w) => s | w.Side));

    // 從路上走不到的人、門與箱子
    public static List<GameObject> Unreached(Zone zone)
    {
        var reach = ZoneBuilder.Reachable(zone, Hub.x, Hub.y);
        return zone.AllObjects().Where(o => (o.HasPart<Door>() || o.HasPart<Talker>() || o.HasPart<Container>()) && !reach[o.X, o.Y]).ToList();
    }
}
