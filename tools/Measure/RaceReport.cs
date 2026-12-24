using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 種族與國家：一個世界的地圖與各國比例，以及多個世界合起來各族占多少地、國家大小、有幾族。只算世界地圖，不生成區
internal static class RaceReport
{
    public static void Print(int seed)
    {
        var n = new ZoneManager(seed).Nations;
        for (var y = 0; y < ZoneManager.MapHeight; y++) Console.WriteLine(string.Concat(Enumerable.Range(0, ZoneManager.MapWidth).Select(x => n.RaceAt(x, y).Glyph)));
        Console.WriteLine();
        for (var y = 0; y < ZoneManager.MapHeight; y++) Console.WriteLine(string.Concat(Enumerable.Range(0, ZoneManager.MapWidth).Select(x => (char)('A' + n.At(x, y).Id))));
        foreach (var a in n.All) Console.WriteLine($"{(char)('A' + a.Id)}　國土 {a.Size} 格：{Shares(a.Land, a.Size)}");
    }

    public static void PrintMany(int worlds)
    {
        var all = Enumerable.Range(1, worlds).Select(s => new ZoneManager(s)).ToList();
        var nations = all.SelectMany(w => w.Nations.All).ToList();
        var starts = all.Select(w => w.NationAt(w.Villages[0].x, w.Villages[0].y)).ToList();
        Dictionary<string, int> Sum(IEnumerable<Nation> of) => of.SelectMany(a => a.Land).GroupBy(l => l.Key).ToDictionary(g => g.Key, g => g.Sum(l => l.Value));
        Console.WriteLine($"{worlds} 個世界，國家 {nations.Count} 個，國土 {nations.Min(a => a.Size)}～{nations.Max(a => a.Size)} 格");
        Console.WriteLine($"各族占的地：{Shares(Sum(nations), nations.Sum(a => a.Size))}");
        Console.WriteLine($"有這一族的世界：{string.Join("、", Races.All.Select(r => $"{r.Name} {100 * all.Count(w => w.Nations.All.Any(a => a.Land.ContainsKey(r.Id))) / worlds}%"))}");
        Console.WriteLine($"開局村所在的國家：{Shares(Sum(starts), starts.Sum(a => a.Size))}");
        Console.WriteLine($"一國有幾族：{string.Join("、", nations.GroupBy(a => a.Land.Count).OrderBy(g => g.Key).Select(g => $"{g.Key} 族 {100.0 * g.Count() / nations.Count:0}%"))}");
        // 有村莊的國家才算：兩邊都另外抽而且不同族的機率
        var mixed = all.SelectMany(w => w.Villages.Select(v => w.NationAt(v.x, v.y))).Select(a => Nation.OtherParentPercent * (1 - a.Land.Values.Sum(c => (double)c * c) / ((double)a.Size * a.Size))).Order().ToList();
        Console.WriteLine($"混血的村民：平均 {mixed.Average():0.0}%，最雜的村莊 {mixed[^1]:0}%，沒有混血的村莊 {100.0 * mixed.Count(m => m == 0) / mixed.Count:0}%");
        Console.WriteLine($"沒有村莊的國家：平均每個世界 {all.Average(w => Nations.Count - w.Villages.Select(v => w.NationAt(v.x, v.y).Id).Distinct().Count()):0.0} 個");
    }

    private static string Shares(IReadOnlyDictionary<string, int> land, int total) =>
        string.Join("、", Races.All.Select(r => $"{r.Name} {100.0 * land.GetValueOrDefault(r.Id) / total:0}%"));
}
