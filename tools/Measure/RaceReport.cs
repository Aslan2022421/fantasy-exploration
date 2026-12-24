using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 村莊的主要種族：多個世界的所有村莊裡各族占幾座、每種地形各族幾座、開局村是哪一族。只挑種族，不生成區
internal static class RaceReport
{
    public static void PrintMany(int worlds)
    {
        var all = new List<(string terrain, Race? race)>();
        var starts = new List<Race?>();
        for (var seed = 1; seed <= worlds; seed++)
        {
            var zm = new ZoneManager(seed);
            all.AddRange(zm.Villages.Select(v => (zm.TerrainAt(v.x, v.y), Races.OfVillage(zm, v.x, v.y))));
            var (sx, sy) = zm.Villages[0]; // 開局村是清單裡第一座
            starts.Add(Races.OfVillage(zm, sx, sy));
        }

        string Shares(IEnumerable<Race?> picked, int total) =>
            string.Join("、", Races.All.Select(r => (r, n: picked.Count(p => p?.Id == r.Id))).Select(c => $"{c.r.Name} {c.n}（{100.0 * c.n / total:0.0}%）")) + $"、沒有種族 {picked.Count(p => p == null)}（{100.0 * picked.Count(p => p == null) / total:0.0}%）";

        Console.WriteLine($"{worlds} 個世界，村莊 {all.Count} 座：{Shares(all.Select(a => a.race), all.Count)}");
        foreach (var g in all.GroupBy(a => a.terrain).OrderByDescending(g => g.Count()))
            Console.WriteLine($"  {g.Key}　{g.Count()} 座：{Shares(g.Select(a => a.race), g.Count())}");
        Console.WriteLine($"開局村 {starts.Count} 座：{Shares(starts, starts.Count)}");
    }
}
