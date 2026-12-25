using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 世界簡介卡：印出幾張，加上一千張裡每個選項出現的比例
internal static class CardReport
{
    public static void Print(int seed, int count)
    {
        for (var s = seed; s < seed + count; s++)
        {
            var c = WorldCard.Fill(s);
            Console.WriteLine($"【{s}】\n{c.Text}\n（原因：{c.Truth}）\n");
        }
        var all = Enumerable.Range(1, 1000).Select(WorldCard.Fill).ToList();
        foreach (var slot in WorldCard.Options.Where(o => o.Slot != "hook").GroupBy(o => o.Slot))
            Console.WriteLine($"{slot.Key}：{string.Join("、", slot.Select(o => $"{o.Id} {all.Count(c => new[] { c.Where, c.Place, c.Found, c.Danger, c.Life, c.Hope, c.But, c.Cause }.Contains(o)) / 10.0:0}%"))}");
        Console.WriteLine($"一千張裡不同的有 {all.Select(c => c.Text + c.Truth).Distinct().Count()} 張；不同的「希望、但是、原因」有 {all.Select(c => (c.Hope, c.But, c.Cause)).Distinct().Count()} 組");
    }
}
