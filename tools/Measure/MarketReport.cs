using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 市集：好幾個世界的位置、每一區幾頂帳篷、走不到的門與攤商、各種攤的比例。加「地圖」畫出九區
internal static class MarketReport
{
    // 照 StiltTents 的比重（data/populations/Market.xml），Table 是空帳篷
    private static readonly (string Stall, int Weight)[] Weights =
    {
        ("MarketFruit", 4), ("MarketBooks", 4), ("MarketApothecary", 3), ("MarketShoes", 4), ("MarketFish", 4),
        ("MarketHats", 4), ("MarketGloves", 4), ("MarketCloaks", 4), ("MarketArmor", 4), ("Table", 4),
    };

    private sealed record ZoneCount(int Seed, (int x, int y) At, int Tents, int Pens, int Travelers, int Unreached, List<string> Stalls);

    public static void Print(int seed, bool map)
    {
        const int worlds = 25;
        var zms = Enumerable.Range(seed, worlds).AsParallel().AsOrdered().Select(s => (Seed: s, World: new ZoneManager(s))).ToList();
        var found = zms.AsParallel().AsOrdered().Where(z => z.World.Market != null).ToList();
        var away = found.Select(z => Away(z.World)).ToList();
        var roads = found.Count(z => z.World.Roads.HasRoad(z.World.Market!.Landing.x, z.World.Market.Landing.y));
        Console.WriteLine($"市集：{worlds} 個世界有 {found.Count} 座；離開局村 {away.Min()}～{away.Max()} 格（剛好 {Market.Away} 格的 {away.Count(a => a == Market.Away)}）；有路接到的 {roads}");

        var zones = found.AsParallel().AsOrdered().SelectMany(z => z.World.Market!.Zones.Where(p => p != z.World.Market.Center).Select(p => Count(z.Seed, z.World, p)).ToList()).ToList();
        Console.WriteLine($"　　帳篷：每區 {string.Join("、", zones.GroupBy(c => c.Tents).OrderBy(g => g.Key).Select(g => $"{g.Key} 頂 {g.Count()} 區"))}；東南那一區最少 {zones.Where(c => c.At == (2, 2)).Min(c => c.Tents)} 頂");
        Console.WriteLine($"　　牲口欄平均每座 {zones.Sum(c => c.Pens) / (double)found.Count:0.0} 個；客人平均每座 {zones.Sum(c => c.Travelers) / (double)found.Count:0.0} 人；走不到的門、攤商、箱子 {zones.Sum(c => c.Unreached)} 個");
        foreach (var bad in zones.Where(c => c.Unreached > 0)) Console.WriteLine($"　　走不到：種子 {bad.Seed} 第 {bad.At} 區 {bad.Unreached} 個");

        // 東南那一區有兩頂是固定的，比例只看其他七區
        var stalls = zones.Where(c => c.At != (2, 2)).SelectMany(c => c.Stalls).ToList();
        var total = Weights.Sum(w => w.Weight);
        foreach (var (stall, weight) in Weights)
            Console.WriteLine($"　　{(stall == "Table" ? "空帳篷" : GameObjectFactory.NameOf(stall))}：{100.0 * stalls.Count(s => s == stall) / stalls.Count:0.0}%（比重算 {100.0 * weight / total:0.0}%）");
        if (map) foreach (var p in found[0].World.Market!.Zones.OrderBy(p => p.y).ThenBy(p => p.x)) Draw(found[0].World.GetZone(p.x, p.y, Zone.SurfaceZ));
    }

    private static int Away(ZoneManager zm)
    {
        var (home, at) = (zm.Villages[0], zm.Market!.Cell);
        return Math.Max(Math.Abs(home.x / ZoneManager.ZonesPerCell - at.x), Math.Abs(home.y / ZoneManager.ZonesPerCell - at.y));
    }

    // 牆連成一圈的算一頂；裡面沒有攤商的是空帳篷
    private static ZoneCount Count(int seed, ZoneManager zm, (int x, int y) p)
    {
        var zone = zm.GetZone(p.x, p.y, Zone.SurfaceZ);
        var walls = zone.AllObjects().Where(o => o.Blueprint == MarketBuilder.Canvas).Select(o => (o.X, o.Y)).ToHashSet();
        var tents = 0;
        while (walls.Count > 0)
        {
            tents++;
            // 口有一格寬，隔一格也算連著；兩頂帳篷至少隔兩格
            foreach (var at in RoadReport.Flood(walls.First(), w => from dx in Enumerable.Range(-2, 5) from dy in Enumerable.Range(-2, 5)
                where (dx == 0 || dy == 0 || Math.Abs(dx) + Math.Abs(dy) == 2) && walls.Contains((w.x + dx, w.y + dy)) select (w.x + dx, w.y + dy))) walls.Remove(at);
        }
        var traders = zone.Creatures.Where(o => o.IsTrader && o.Blueprint != "MarketHerder").Select(o => o.Blueprint).ToList();
        traders.AddRange(Enumerable.Repeat("Table", Math.Max(0, tents - traders.Count)));
        var road = zone.AllObjects().First(o => o.Blueprint == RoadShape.Road);
        return new(seed, (p.x - zm.Market!.Center.x + 1, p.y - zm.Market.Center.y + 1), tents, zone.AllObjects().Count(o => o.Blueprint == MarketBuilder.Gate),
            zone.Creatures.Count(o => o.Blueprint == "MarketTraveler"), MarketBuilder.Unreached(zone, (road.X, road.Y)).Count, traders);
    }

    private static void Draw(Zone zone)
    {
        Console.WriteLine($"--- {zone.Id} {zone.Name}");
        for (var y = 0; y < Zone.Height; y++)
            Console.WriteLine(string.Concat(Enumerable.Range(0, Zone.Width).Select(x => zone.ObjectsAt(x, y).MaxBy(o => o.GetPart<Render>()?.RenderLayer ?? 0)!.GetPart<Render>()!.RenderString)));
    }
}
