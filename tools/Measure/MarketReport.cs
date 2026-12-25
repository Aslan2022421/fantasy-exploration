using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 市集：幾座聚落有、各幾區、每區幾頂帳篷、走不到的有幾個。加「地圖」畫出第一座的每一區
internal static class MarketReport
{
    public static void Print(int seed, bool map)
    {
        const int worlds = 25;
        var found = Enumerable.Range(seed, worlds).AsParallel().AsOrdered().Select(s =>
        {
            var zm = new ZoneManager(s);
            return (All: zm.Villages.Count, Markets: zm.Villages.Where(v => zm.HoldsMarket(v.x, v.y)).Select(v => ZonesOf(zm, v)).ToList());
        }).ToList();
        var markets = found.SelectMany(f => f.Markets).ToList();
        var zones = markets.SelectMany(m => m).ToList();
        Console.WriteLine($"市集：{found.Sum(f => f.All)} 座聚落有 {markets.Count} 座；每個世界 {found.Min(f => f.Markets.Count)}～{found.Max(f => f.Markets.Count)} 座；每座 {string.Join("、", markets.GroupBy(m => m.Count).OrderBy(g => g.Key).Select(g => $"{g.Key} 區 {g.Count()} 座"))}");
        Console.WriteLine($"　　帳篷：每區 {string.Join("、", zones.GroupBy(Tents).OrderBy(g => g.Key).Select(g => $"{g.Key} 頂 {g.Count()} 區"))}；走不到的人、門、箱子 {zones.Sum(z => MarketBuilder.Unreached(z).Count)} 個");
        if (map) foreach (var zone in markets[0]) Draw(zone);
    }

    private static List<Zone> ZonesOf(ZoneManager zm, (int x, int y) v) =>
        (from y in Enumerable.Range(v.y - 1, 3) from x in Enumerable.Range(v.x - 1, 3) where zm.MarketHome(x, y) != null select zm.GetZone(x, y, Zone.SurfaceZ)).ToList();

    // 牆連成一圈的算一頂。口有一格寬，隔一格也算連著；兩頂帳篷至少隔兩格
    private static int Tents(Zone zone)
    {
        var walls = zone.AllObjects().Where(o => o.Blueprint == MarketBuilder.Canvas).Select(o => (o.X, o.Y)).ToHashSet();
        var tents = 0;
        for (; walls.Count > 0; tents++)
            foreach (var at in RoadReport.Flood(walls.First(), w => from dx in Enumerable.Range(-2, 5) from dy in Enumerable.Range(-2, 5)
                where (dx == 0 || dy == 0 || Math.Abs(dx) + Math.Abs(dy) == 2) && walls.Contains((w.x + dx, w.y + dy)) select (w.x + dx, w.y + dy))) walls.Remove(at);
        return tents;
    }

    private static void Draw(Zone zone)
    {
        Console.WriteLine($"--- {zone.Id} {zone.Name}");
        for (var y = 0; y < Zone.Height; y++)
            Console.WriteLine(string.Concat(Enumerable.Range(0, Zone.Width).Select(x => zone.ObjectsAt(x, y).MaxBy(o => o.GetPart<Render>()?.RenderLayer ?? 0)!.GetPart<Render>()!.RenderString)));
    }
}
