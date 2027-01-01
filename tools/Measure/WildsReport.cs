using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 一種地形的一區平均有什麼：每種生物多少區遇得到、一次幾隻，樹、植株各幾棵，幾成有礦岩
internal static class WildsReport
{
    private const int PerWorld = 6;

    public static void Print(int seed, int worlds, IReadOnlyList<string> lands)
    {
        var all = Enumerable.Range(seed, worlds).AsParallel().AsOrdered().Select(s =>
        {
            var zm = new ZoneManager(s);
            var rng = new Random(s);
            return lands.Select(land => (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
                where zm.WildAt(x, y) == land && zm.CanReach(x, y) && zm.SettlementAt(x, y) == null && zm.Lairs.At(x, y) == null && zm.Ruins.At(x, y) == null select (x, y)).ToList()
                .OrderBy(_ => rng.Next()).Take(PerWorld).Select(p => Look(zm.GetZone(p.x, p.y, Zone.SurfaceZ))).ToList()).ToList();
        }).ToList();
        for (var i = 0; i < lands.Count; i++)
        {
            var zones = all.SelectMany(w => w[i]).ToList();
            Console.WriteLine($"{GameObjectFactory.NameOf(lands[i])}（{lands[i]}）：看了 {zones.Count} 區");
            if (zones.Count == 0) continue;
            Console.WriteLine($"　樹 {zones.Average(z => z.Trees):0}、植株 {zones.Average(z => z.Plants):0.0}、有礦岩的 {100.0 * zones.Count(z => z.Ore) / zones.Count:0}%、一隻生物都沒有的 {100.0 * zones.Count(z => z.Creatures.Count == 0) / zones.Count:0}%");
            foreach (var kind in zones.SelectMany(z => z.Creatures.Keys).Distinct().Order(StringComparer.Ordinal))
            {
                var met = zones.Where(z => z.Creatures.ContainsKey(kind)).Select(z => z.Creatures[kind]).ToList();
                Console.WriteLine($"　{GameObjectFactory.NameOf(kind)}：{100.0 * met.Count / zones.Count:0}% 的區遇得到，一次平均 {met.Average():0.0} 隻");
            }
        }
    }

    private static (Dictionary<string, int> Creatures, int Trees, int Plants, bool Ore) Look(Zone z) =>
        (z.Creatures.GroupBy(o => o.Blueprint).ToDictionary(g => g.Key, g => g.Count()), z.AllObjects().Count(o => o.HasTag("Tree")),
            z.AllObjects().Count(o => o.HasPart<Harvestable>()), z.AllObjects().Any(o => o.HasPart<OreRock>()));
}
