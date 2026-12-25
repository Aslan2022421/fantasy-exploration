using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 開局前填的空格：一個世界的各國各村，以及多個世界合起來每個選項出現的比例
internal static class CardReport
{
    public static void Print(int seed)
    {
        var world = new ZoneManager(seed);
        foreach (var c in world.Cards!.Nations)
        {
            Console.WriteLine($"{c.Nation.Name}（{c.Nation.Size} 格，鄰國 {c.Neighbor?.Name ?? "無"}）：{c.Found.Id}、{c.Danger.Id}、{c.Life.Id}；{c.Hope.Id} / {c.But.Id} ← {c.Cause.Id} {c.Foe} 村 {c.Village} 地點 {c.Site}");
            foreach (var f in world.History!.Of[c.Nation.Id]) Console.WriteLine($"    {f.Text}");
            foreach (var v in world.Villages.Where(v => world.NationAt(v.x, v.y) == c.Nation).Select(v => world.Cards.Village(v.x, v.y)!))
                Console.WriteLine($"    {(v.At == world.Villages[0] ? "＊" : "　")}{v.At}：{v.Where.Id}、{v.Place.Id}");
        }
    }

    public static void PrintMany(int worlds)
    {
        var all = Enumerable.Range(1, worlds).Select(s => new ZoneManager(s)).ToList();
        var nations = all.SelectMany(w => w.Cards!.Nations).ToList();
        var villages = all.SelectMany(w => w.Villages.Select(v => w.Cards!.Village(v.x, v.y)!)).ToList();
        foreach (var slot in WorldCards.Options.GroupBy(o => o.Slot))
        {
            double Share(CardOption o) => slot.Key is "where" or "place" ? villages.Count(v => v.Where == o || v.Place == o) * 100.0 / villages.Count
                : nations.Count(n => new[] { n.Found, n.Danger, n.Life, n.Hope, n.But, n.Cause }.Contains(o)) * 100.0 / nations.Count;
            Console.WriteLine($"{slot.Key}：{string.Join("、", slot.Select(o => $"{o.Id} {Share(o):0}%"))}");
        }
        Console.WriteLine($"{worlds} 個世界：有怪物的原因卻沒有地點的國家 {nations.Count(n => n.Foe != "" && n.Site == null)} 個；開局村所在國家的麻煩有 {all.Select(w => w.Cards!.At(w.Villages[0].x, w.Villages[0].y)).Select(n => (n.Hope, n.But, n.Cause)).Distinct().Count()} 種");
    }
}
