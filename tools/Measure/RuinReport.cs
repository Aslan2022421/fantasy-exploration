using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 遺跡：八階各一座、名字、年份順序、種類與毀法的分布、離開局村多遠、村民講不講得出來
internal static class RuinReport
{
    public static void Print(ZoneManager zm, bool story)
    {
        var all = zm.Ruins.All.OrderBy(r => r.Tier).ToList();
        var home = zm.Villages[0];
        int Cells(Ruin r, (int x, int y) v) => Math.Max(Math.Abs(r.WX / 3 - v.x / 3), Math.Abs(r.WY / 3 - v.y / 3));
        var wrongTier = all.Count(r => zm.SurfaceTierAt(r.WX, r.WY) != r.Tier);
        var clash = all.Count(r => zm.IsVillage(r.WX, r.WY) || zm.Lairs.At(r.WX, r.WY) != null || zm.Roads.HasRoad(r.WX, r.WY));
        var badYears = all.Count(r => !(r.Kingdom.Founded <= r.Founded && r.Founded < r.Famed && r.Famed < r.Destroyed && r.Destroyed < Calendar.FirstYear && r.Kingdom.Peak <= r.Destroyed));
        Console.WriteLine($"遺跡：{all.Count} 座，階級 {string.Join(" ", all.Select(r => r.Tier))}；古國 {zm.Ruins.Kingdoms.Count} 個、首都 {all.Count(r => r.Capital)} 座");
        Console.WriteLine($"　　地形的階級不對 {wrongTier}、跟村莊據點道路撞在一起 {clash}、名字重複 {all.Count - all.Select(r => r.Name).Distinct().Count()}、年份順序不對 {badYears}；第 1 階離開局村 {Cells(all[0], home)} 格；講得出遺跡的村莊 {zm.Villages.Count(v => all.Any(r => Cells(r, v) <= GameState.RuinGossipCells))}／{zm.Villages.Count}");
        foreach (var r in all)
            Console.WriteLine($"　　{r.Tier} 階 {r.Name}（{r.Id}，{GameObjectFactory.NameOf(zm.TerrainAt(r.WX, r.WY))}，{r.Kingdom.Name}{(r.Capital ? "首都" : "")}）{r.Fate} {r.EnemyName}，往下 {r.Below.Count} 層，{r.RelicName}（{GameObjectFactory.NameOf(r.Relic)}）");
        if (!story) return;
        foreach (var f in zm.Ruins.Facts) Console.WriteLine($"　　　[{f.Group}] {f.Text}");
    }

    // 很多個世界合起來的分布，以及上面那幾項有沒有哪個世界出錯
    public static void PrintMany(int worlds)
    {
        var all = Enumerable.Range(0, worlds).AsParallel().Select(s => new ZoneManager(s).Ruins).SelectMany(r => r.All).ToList();
        string Tally<T>(Func<Ruin, T> of) where T : notnull => string.Join("、", all.GroupBy(of).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {100.0 * g.Count() / all.Count:0}%"));
        Console.WriteLine($"{worlds} 個世界 {all.Count} 座：{Tally(r => r.Kind)}；{Tally(r => r.Fate)}");
        Console.WriteLine($"　　佔著的：{Tally(r => r.EnemyName)}");
    }
}
