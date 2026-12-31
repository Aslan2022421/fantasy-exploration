using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 道路（Roads、RoadShape）：路網、區界、過水、進村莊、世界地圖上的樣子
public class RoadTests
{
    public RoadTests() => TestData.Load();

    private static readonly (int dx, int dy)[] Cardinal = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    private static IEnumerable<(int x, int y)> RoadZones(ZoneManager zm) =>
        from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight) where zm.Roads.HasRoad(x, y) select (x, y);

    [Fact]
    public void 開局村三條主路到世界的盡頭_其他村莊約七成五接上_整張連通_沒有斷頭路_不走湖()
    {
        int joined = 0, all = 0;
        for (var seed = 0; seed < 24; seed++)
        {
            var zm = new ZoneManager(seed);
            var roads = zm.Roads;
            var home = zm.Villages[0];
            Assert.True(roads.At(home.x, home.y).HasFlag(Roads.Sides.East | Roads.Sides.South | Roads.Sides.West));
            // 主路到海岸：那一格世界地圖旁邊就是海或湖
            Assert.All(roads.Ends, p => Assert.Contains(Roads.Ways, w => TerrainFeatures.IsOpenWater(zm.TerrainAt(p.x + w.DX, p.y + w.DY))));
            var zones = RoadZones(zm).ToHashSet();
            var seen = new HashSet<(int x, int y)> { home };
            var queue = new Queue<(int x, int y)>(seen);
            while (queue.TryDequeue(out var at))
                foreach (var (side, back, dx, dy) in Roads.Ways)
                {
                    if (!roads.At(at.x, at.y).HasFlag(side)) continue;
                    var n = (x: at.x + dx, y: at.y + dy);
                    Assert.True(roads.At(n.x, n.y).HasFlag(back));
                    if (seen.Add(n)) queue.Enqueue(n);
                }
            Assert.Equal(zones.Count, seen.Count);
            Assert.All(zones.Where(p => Roads.Ways.Count(w => roads.At(p.x, p.y).HasFlag(w.Side)) == 1), p => Assert.True(zm.IsVillage(p.x, p.y) || roads.Ends.Contains(p)));
            Assert.DoesNotContain(zones, p => !zm.IsVillage(p.x, p.y) && TerrainFeatures.IsOpenWater(zm.TerrainAt(p.x, p.y)));
            joined += zm.Villages.Skip(1).Count(v => roads.HasRoad(v.x, v.y));
            all += zm.Villages.Count - 1;
        }
        Assert.InRange(joined / (double)all, 0.66, 0.84);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 路口兩邊同一格_區裡的路口互相走得到_路上不長東西()
    {
        var zm = new ZoneManager(3);
        var picked = RoadZones(zm).Where((_, i) => i % 9 == 0).Concat(zm.Villages.Where(v => zm.Roads.HasRoad(v.x, v.y))).Distinct().ToList();
        foreach (var (wx, wy) in picked)
        {
            var zone = zm.GetZone(wx, wy, Zone.SurfaceZ);
            var mouths = RoadShape.Mouths(zm, wx, wy);
            Assert.Equal(Roads.Ways.Count(w => (zm.Roads.At(wx, wy) | zm.StreetsAt(wx, wy)).HasFlag(w.Side)), mouths.Count);
            var seen = new HashSet<(int x, int y)> { (mouths[0].x, mouths[0].y) };
            var queue = new Queue<(int x, int y)>(seen);
            while (queue.TryDequeue(out var at))
                foreach (var (dx, dy) in Cardinal)
                    if (ZoneBuilder.IsRoad(zone, at.x + dx, at.y + dy) && seen.Add((at.x + dx, at.y + dy))) queue.Enqueue((at.x + dx, at.y + dy));
            Assert.All(mouths, m => Assert.Contains((m.x, m.y), seen));
            Assert.All(seen, p => Assert.DoesNotContain(zone.ObjectsAt(p.x, p.y), o => o.GetPart<Physics>()?.Solid == true || o.IsWater));
            foreach (var m in mouths.Where(m => m.x == Zone.Width - 1)) Assert.Contains(RoadShape.Mouths(zm, wx + 1, wy), n => (n.x, n.y, n.wide) == (0, m.y, m.wide));
            foreach (var m in mouths.Where(m => m.y == Zone.Height - 1)) Assert.Contains(RoadShape.Mouths(zm, wx, wy + 1), n => (n.x, n.y, n.wide) == (m.x, 0, m.wide));
        }
    }

    [Fact]
    public void 路進村莊通到廣場_房子一格不少()
    {
        for (var seed = 0; seed < 4; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var (wx, wy) in zm.Villages.Where(v => zm.Roads.HasRoad(v.x, v.y)).Take(6))
            {
                var zone = zm.GetZone(wx, wy, Zone.SurfaceZ);
                var plan = VillagePlan.Of(zm, wx, wy);
                Assert.Contains(zone.AllObjects(), o => Math.Abs(o.X - plan.Square.Center.x) <= 3 && Math.Abs(o.Y - plan.Square.Center.y) <= 3 && ZoneBuilder.IsRoad(zone, o.X, o.Y));
                Assert.DoesNotContain(zone.AllObjects(), o => (o.HasTag("Wall") || o.HasPart<Door>() || o.Blueprint == "WoodFloor") && ZoneBuilder.IsRoad(zone, o.X, o.Y));
                // 每一面牆底下都還是木地板，四個角都在，露天的不算（方屋一間一個左上角的字，圓屋削掉角之後是三個）
                Assert.All(zone.AllObjects().Where(o => o.Blueprint == "HouseWall"), w => Assert.Contains(zone.ObjectsAt(w.X, w.Y), o => o.Blueprint == "WoodFloor"));
                Assert.Equal(plan.Houses.Where(h => !h.Open).Sum(h => h.Round ? 3 : 1), zone.AllObjects().Count(o => o.Blueprint == "HouseWall" && o.GetPart<Render>()?.RenderString == "╔"));
                Assert.All(plan.Doors, d => Assert.Contains(zone.ObjectsAt(d.x, d.y), o => o.HasPart<Door>()));
                Assert.DoesNotContain(zone.AllObjects(), o => o.Blueprint == "Well");
            }
        }
    }

    [Fact]
    public void 過河是橋_橋走得過去()
    {
        var zm = (from seed in Enumerable.Range(0, 30) let w = new ZoneManager(seed)
            where RoadZones(w).Any(p => w.TerrainAt(p.x, p.y) == TerrainFeatures.River && !w.IsVillage(p.x, p.y)) select w).First();
        var zones = RoadZones(zm).Where(p => zm.TerrainAt(p.x, p.y) == TerrainFeatures.River && !zm.IsVillage(p.x, p.y)).Select(p => zm.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();
        var bridges = zones.SelectMany(z => z.AllObjects()).Where(o => o.Blueprint == RoadShape.Bridge).ToList();
        Assert.NotEmpty(bridges);
        var walker = GameObjectFactory.Create("Adventurer");
        Assert.All(bridges, b => Assert.True(b.Zone!.CanEnter(walker, b.X, b.Y) || b.Zone.CreatureAt(b.X, b.Y) != null));
    }

    [Theory]
    [InlineData(Roads.Sides.North, "│")]
    [InlineData(Roads.Sides.East | Roads.Sides.West, "─")]
    [InlineData(Roads.Sides.North | Roads.Sides.East, "└")]
    [InlineData(Roads.Sides.South | Roads.Sides.East, "┌")]
    [InlineData(Roads.Sides.North | Roads.Sides.West, "┘")]
    [InlineData(Roads.Sides.South | Roads.Sides.West, "┐")]
    [InlineData(Roads.Sides.North | Roads.Sides.South | Roads.Sides.East, "├")]
    [InlineData(Roads.Sides.North | Roads.Sides.South | Roads.Sides.West, "┤")]
    [InlineData(Roads.Sides.North | Roads.Sides.East | Roads.Sides.West, "┴")]
    [InlineData(Roads.Sides.South | Roads.Sides.East | Roads.Sides.West, "┬")]
    [InlineData(Roads.Sides.North | Roads.Sides.South | Roads.Sides.East | Roads.Sides.West, "┼")]
    public void 世界地圖照路往哪幾邊通畫線(Roads.Sides sides, string glyph) => Assert.Equal(glyph, Roads.Glyph(sides));

    [Fact]
    public void 世界地圖上有路的格子畫路_查看寫地形與有路()
    {
        var g = new GameState(5);
        Assert.True(g.EnterWorldMap());
        var home = (x: g.World.Villages[0].x / 3, y: g.World.Villages[0].y / 3);
        var (x, y) = (from p in RoadZones(g.World) let c = (x: p.x / 3, y: p.y / 3)
            where c != home && !g.World.Villages.Any(v => (v.x / 3, v.y / 3) == c) && g.World.Roads.OnMap(c.x, c.y) != Roads.Sides.None select c).First();
        var look = g.Zone.ObjectsAt(x, y).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!;
        Assert.Equal(Roads.Glyph(g.World.Roads.OnMap(x, y)), look.RenderString);
        Assert.Equal(DfColor.Brown, look.Color);
        Assert.Equal(GameObjectFactory.NameOf(g.World.TerrainAt(x * 3, y * 3)) + "，有路", look.DisplayName);
        Assert.Equal("=", g.Zone.ObjectsAt(home.x, home.y).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!.RenderString);
    }
}
