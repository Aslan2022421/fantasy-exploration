using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 路網：接上路的村莊、斷頭路、區界接不接得上、路口彼此走不走得到
internal static class RoadReport
{
    private const int Sample = 500;

    public static void Print(ZoneManager zm)
    {
        var roads = zm.Roads;
        var zones = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where roads.HasRoad(x, y) select (x, y)).ToList();
        var others = zm.Villages.Skip(1).ToList();
        var joined = others.Count(v => roads.HasRoad(v.x, v.y));
        var ends = zones.Where(p => Roads.Ways.Count(w => roads.At(p.x, p.y).HasFlag(w.Side)) == 1).ToList();
        var dead = ends.Count(p => !zm.IsVillage(p.x, p.y) && !roads.Ends.Contains(p));
        Console.WriteLine($"路：{zones.Count} 區，寬的 {zones.Count(p => roads.IsWide(p.x, p.y))}；接上路的村莊 {joined}／{others.Count}（{100.0 * joined / others.Count:0}%）；盡頭 {roads.Ends.Count} 處，斷頭路 {dead} 處");
        Console.WriteLine($"　　一區沒有連成一張網的 {zones.Count - Reached(roads, zm.Villages[0]).Count}；經過水的 {zones.Count(p => zm.TerrainAt(p.x, p.y) == TerrainFeatures.River)} 區是河、{zones.Count(p => zm.TerrainAt(p.x, p.y) is TerrainFeatures.Lake or TerrainFeatures.Reef)} 區是湖與礁石");

        // 村莊全看，其他抽樣
        Walk(zm, zones.Where(p => zm.IsVillage(p.x, p.y)).Concat(zones.OrderBy(p => zm.ZoneSeed(p.x, p.y, 0, 99)).Take(Sample)).Distinct().ToList());
    }

    // 蓋在隘口與渡口上的那幾座：九區裡有路的每一區都看
    public static void Strongholds(int seed, int worlds)
    {
        foreach (var s in Enumerable.Range(seed, worlds))
        {
            var zm = new ZoneManager(s);
            var built = zm.Strongholds.Built;
            if (built.Count == 0) continue;
            Console.WriteLine($"種子 {s}：{string.Join("、", built.Select(v => $"{zm.KindName(v.x, v.y)}（{v.x},{v.y}，中央{(zm.Roads.HasRoad(v.x, v.y) ? "有路" : "沒有路")}）"))}");
            Walk(zm, built.SelectMany(v => Enumerable.Range(0, 9).Select(i => (v.x + i % 3 - 1, v.y + i / 3 - 1))).Where(p => zm.Roads.HasRoad(p.Item1, p.Item2)).ToList());
        }
    }

    private static void Walk(ZoneManager zm, List<(int x, int y)> picked)
    {
        int seams = 0, broken = 0, apart = 0, loose = 0, bridges = 0;
        foreach (var (x, y) in picked)
        {
            var zone = zm.GetZone(x, y, Zone.SurfaceZ);
            var mouths = RoadShape.Mouths(zm, x, y);
            var reach = AlongRoad(zone, (mouths[0].x, mouths[0].y));
            if (mouths.Any(m => !reach.Contains((m.x, m.y)))) apart++;
            if (zm.IsVillage(x, y) && VillagePlan.Of(zm, x, y).Square.Center is var (sx, sy) && !reach.Any(p => Math.Abs(p.x - sx) <= 3 && Math.Abs(p.y - sy) <= 3)) loose++;
            bridges += zone.AllObjects().Count(o => o.Blueprint == RoadShape.Bridge);
            foreach (var m in mouths)
            {
                int dx = m.x == 0 ? -1 : m.x == Zone.Width - 1 ? 1 : 0, dy = m.y == 0 ? -1 : m.y == Zone.Height - 1 ? 1 : 0;
                var next = zm.GetZone(x + dx, y + dy, Zone.SurfaceZ);
                seams++;
                if (!Walkable(zone, m.x, m.y) || !Walkable(next, (m.x + dx + Zone.Width) % Zone.Width, (m.y + dy + Zone.Height) % Zone.Height)) broken++;
            }
        }
        Console.WriteLine($"　　看了 {picked.Count} 區：路口 {seams} 個、跟隔壁接不上 {broken}；路口之間沒連通 {apart} 區；沒通到村莊街上 {loose} 座；橋 {bridges} 格");
    }

    private static bool Walkable(Zone zone, int x, int y) => ZoneBuilder.IsRoad(zone, x, y) && zone.ObjectsAt(x, y).All(o => o.GetPart<Physics>()?.Solid != true);

    private static HashSet<(int x, int y)> AlongRoad(Zone zone, (int x, int y) from) => Flood(from, p => Roads.Ways
        .Select(w => (x: p.x + w.DX, y: p.y + w.DY)).Where(n => Zone.Inside(n.x, n.y) && Walkable(zone, n.x, n.y)));

    private static HashSet<(int x, int y)> Reached(Roads roads, (int x, int y) from) => Flood(from, p => Roads.Ways
        .Where(w => roads.At(p.x, p.y).HasFlag(w.Side)).Select(w => (x: p.x + w.DX, y: p.y + w.DY)));

    public static HashSet<(int x, int y)> Flood((int x, int y) from, Func<(int x, int y), IEnumerable<(int x, int y)>> next)
    {
        var seen = new HashSet<(int x, int y)> { from };
        var queue = new Queue<(int x, int y)>(seen);
        while (queue.TryDequeue(out var at))
            foreach (var n in next(at))
                if (seen.Add(n)) queue.Enqueue(n);
        return seen;
    }
}
