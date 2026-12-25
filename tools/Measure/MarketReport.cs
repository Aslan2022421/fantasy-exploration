using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 村莊的市集：幾座村莊有、各搭了幾頂帳篷、走不到的有幾個。加「地圖」畫出前三座
internal static class MarketReport
{
    public static void Print(int seed, bool map)
    {
        const int worlds = 25;
        var found = Enumerable.Range(seed, worlds).AsParallel().AsOrdered().Select(s =>
        {
            var zm = new ZoneManager(s);
            return (Seed: s, All: zm.Villages.Count, Home: VillageMarket.Held(zm, zm.Villages[0].x, zm.Villages[0].y),
                Zones: zm.Villages.Where(v => VillageMarket.Held(zm, v.x, v.y)).Select(v => (Zone: zm.GetZone(v.x, v.y, Zone.SurfaceZ), VillagePlan.Of(zm, v.x, v.y).Square.Center)).ToList());
        }).ToList();
        var zones = found.SelectMany(f => f.Zones).ToList();
        Console.WriteLine($"市集：{found.Sum(f => f.All)} 座村莊有 {zones.Count} 座；每個世界 {found.Min(f => f.Zones.Count)}～{found.Max(f => f.Zones.Count)} 座；開局村就有的世界 {found.Count(f => f.Home)}／{worlds}");
        Console.WriteLine($"　　帳篷：{string.Join("、", zones.GroupBy(z => Tents(z.Zone)).OrderBy(g => g.Key).Select(g => $"{g.Key} 頂 {g.Count()} 座"))}；走不到的人、門、箱子 {zones.Sum(z => VillageMarket.Unreached(z.Zone, z.Center).Count)} 個");
        if (map) foreach (var (zone, _) in zones.Take(3)) Draw(zone);
    }

    private static int Tents(Zone zone) => zone.Creatures.Count(o => o.IsTrader && o.Blueprint.StartsWith("Market"));

    private static void Draw(Zone zone)
    {
        Console.WriteLine($"--- {zone.Id} {zone.Name}");
        for (var y = 0; y < Zone.Height; y++)
            Console.WriteLine(string.Concat(Enumerable.Range(0, Zone.Width).Select(x => zone.ObjectsAt(x, y).MaxBy(o => o.GetPart<Render>()?.RenderLayer ?? 0)!.GetPart<Render>()!.RenderString)));
    }
}
