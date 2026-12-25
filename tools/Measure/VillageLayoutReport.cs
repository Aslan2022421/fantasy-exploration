using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 村莊的格局：很多個世界的每一個村莊，間數、廣場、人數、走不到的門、關住的人、堵在門口的東西、路接不接得到廣場
internal static class VillageLayoutReport
{
    private sealed record Row(int Seed, (int x, int y) At, bool First, int Houses, int Doors, int Square, int Folk, int Others, int Beds,
        int LostDoors, int Trapped, int Clutter, int LostCells, int LostMouths);

    public static void Print(int seeds)
    {
        var rows = Enumerable.Range(1, seeds).AsParallel().AsOrdered().SelectMany(seed =>
        {
            var zm = new ZoneManager(seed);
            return zm.Villages.Select((v, i) => Look(zm, seed, v, i == 0)).ToList();
        }).ToList();
        var (home, rest) = (rows.Where(r => r.First).ToList(), rows.Where(r => !r.First).ToList());
        Console.WriteLine($"村莊格局：{seeds} 個世界，開局村 {home.Count} 座、其他村 {rest.Count} 座");
        Spread("間數", rows, r => r.Houses);
        Spread("門數", rows, r => r.Doors);
        Spread("廣場（包含區中央那塊空地的最大長方形，格）", rows, r => r.Square / 20 * 20);
        Spread("開局村的一般村民", home, r => r.Folk);
        Spread("其他村的一般村民", rest, r => r.Folk);
        Spread("村長與開店的人", rows, r => r.Others);
        Spread("床", rows, r => r.Beds);
        void Bad(string what, Func<Row, int> of) =>
            Console.WriteLine($"　{what} {rows.Sum(of)}{string.Concat(rows.Where(r => of(r) > 0).Take(5).Select(r => $"（種子 {r.Seed} 的 {r.At.x},{r.At.y}）"))}");
        var worlds = Enumerable.Range(1, 3).Select(s => new ZoneManager(s)).ToList();
        var keeps = worlds.SelectMany(zm => zm.Villages.Select(v => RoadShape.Mouths(zm, v.x, v.y).Select(m => (m.x, m.y)).ToList())).ToList();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var plans = keeps.Select((k, i) => VillagePlan.Make(new Random(i), k, new Random(i))).ToList();
        var squares = plans.Select(p => p.Square.Width * p.Square.Height).ToList();
        Console.WriteLine($"　格局裡留的廣場：{squares.Min()}～{squares.Max()} 格，平均 {squares.Average():0}");
        Console.WriteLine($"　切地：{plans.Count} 座，切了幾次 {string.Join("、", plans.GroupBy(p => p.Tried).OrderBy(g => g.Key).Select(g => $"{g.Key}×{g.Count()}"))}；一座平均 {watch.Elapsed.TotalMilliseconds / plans.Count:0.0} 毫秒");
        Bad("走不到的門", r => r.LostDoors);
        Bad("關住的人", r => r.Trapped);
        Bad("堵在門口的東西", r => r.Clutter);
        Bad("屋裡走不到的空格", r => r.LostCells);
        Bad("走不到廣場的路口", r => r.LostMouths);
    }

    // 用字畫出一個世界的前幾座村莊，人寫 @、山羊寫 g
    public static void Draw(int seed, int count)
    {
        var zm = new ZoneManager(seed);
        foreach (var (vx, vy) in zm.Villages.Take(count))
        {
            var zone = zm.GetZone(vx, vy, Zone.SurfaceZ);
            Console.WriteLine($"種子 {seed} 的 {vx},{vy}　廣場 {VillagePlan.Of(zm, vx, vy).Square}");
            for (var y = 0; y < Zone.Height; y++)
                Console.WriteLine(string.Concat(Enumerable.Range(0, Zone.Width).Select(x =>
                {
                    var here = zone.ObjectsAt(x, y);
                    if (here.FirstOrDefault(o => o.IsCreature) is { } c) return c.HasPart<Talker>() ? "@" : "g";
                    return here.All(o => o.HasTag("Floor")) ? ZoneBuilder.IsRoad(zone, x, y) ? "," : here.Any(o => o.Blueprint == "WoodFloor") ? "·" : " " : here[^1].GetPart<Render>()!.RenderString;
                })));
        }
    }

    private static void Spread(string what, List<Row> rows, Func<Row, int> of) =>
        Console.WriteLine($"　{what}：平均 {rows.Average(of):0.0}；{string.Join("、", rows.GroupBy(of).OrderBy(g => g.Key).Select(g => $"{g.Key}×{g.Count()}"))}");

    private static Row Look(ZoneManager zm, int seed, (int x, int y) v, bool first)
    {
        var zone = zm.GetZone(v.x, v.y, Zone.SurfaceZ);
        bool Solid(int x, int y) => zone.ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true && !o.IsCreature);
        bool Indoors(int x, int y) => zone.ObjectsAt(x, y).Any(o => o.Blueprint == "WoodFloor");
        var center = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where !Solid(x, y) && !Indoors(x, y)
            orderby Math.Max(Math.Abs(x - Zone.Width / 2), Math.Abs(y - Zone.Height / 2)) select (x, y)).First();
        // 門一推就開，算走得過去；只走上下左右，斜著鑽過牆角的不算
        var reach = RoadReport.Flood((center.x, center.y), p => Roads.Ways.Select(w => (x: p.x + w.DX, y: p.y + w.DY))
            .Where(n => Zone.Inside(n.x, n.y) && (!Solid(n.x, n.y) || zone.ObjectsAt(n.x, n.y).Any(o => o.HasPart<Door>()))));
        var doors = zone.AllObjects().Where(o => o.HasPart<Door>()).ToList();
        var folk = zone.AllObjects().Where(o => o.HasPart<Talker>()).ToList();
        var clutter = doors.Sum(d => Roads.Ways.Count(w => Zone.Inside(d.X + w.DX, d.Y + w.DY)
            && zone.ObjectsAt(d.X + w.DX, d.Y + w.DY).Any(o => !o.HasTag("Floor") && !o.HasTag("Wall") && !o.IsCreature)));
        var lostCells = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where Indoors(x, y) && !Solid(x, y) && !reach.Contains((x, y)) select x).Count();
        return new Row(seed, v, first, VillageBuilder.Rooms(zone, elders: true).Count, doors.Count, Rect(center, (x, y) => !Solid(x, y) && !Indoors(x, y)),
            folk.Count(o => o.Blueprint == "Villager"), folk.Count(o => o.Blueprint != "Villager"), zone.AllObjects().Count(o => o.HasPart<Bed>()),
            doors.Count(d => !reach.Contains((d.X, d.Y))), folk.Count(o => !reach.Contains((o.X, o.Y))), clutter, lostCells,
            RoadShape.Mouths(zm, v.x, v.y).Count(m => !reach.Contains((m.x, m.y)) || !ZoneBuilder.IsRoad(zone, m.x, m.y)));
    }

    // 包含這一格、全部都是空地的最大長方形有幾格
    private static int Rect((int x, int y) at, Func<int, int, bool> open)
    {
        var best = 0;
        for (var top = at.y; top >= 0 && open(at.x, top); top--)
            for (var bottom = at.y; bottom < Zone.Height && open(at.x, bottom); bottom++)
            {
                bool Column(int x) => x >= 0 && x < Zone.Width && Enumerable.Range(top, bottom - top + 1).All(y => open(x, y));
                int left = at.x, right = at.x;
                while (Column(left - 1)) left--;
                while (Column(right + 1)) right++;
                if (Column(at.x)) best = Math.Max(best, (right - left + 1) * (bottom - top + 1));
            }
        return best;
    }
}
