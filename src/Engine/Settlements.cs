namespace FantasyExploration.Engine;

public enum SettlementSize { Small, Medium, Large }

// 一個聚落：占世界地圖一格（3×3 區）。Zones 是有建築的區，中心排第一；Market 是其中哪一區是市集。其他的區是郊外
public sealed record Settlement((int x, int y) Home, SettlementSize Size, IReadOnlyList<(int x, int y)> Zones, (int x, int y)? Market)
{
    public static Settlement Small((int x, int y) home) => new(home, SettlementSize.Small, new[] { home }, null);
}

// 每個聚落多大、建築占哪幾區（design/PLAN.md 的「聚落大小與市集」）。由世界種子決定，不用存檔
public sealed class Settlements
{
    // 用自己的亂數：誰大誰小、各聚落怎麼排
    private const int SizeSalt = 44, LayoutSalt = 45;

    // 大的 3～4 個，中的是總數的 15%，其他都是小的
    public const int FewestLarge = 3, MostLarge = 4, MediumPercent = 15;

    private readonly Dictionary<(int x, int y), Settlement> all = new();

    public Settlement Of((int x, int y) home) => all[home];

    // blocked 是不能蓋的區（舊存檔已經生成過的）
    public Settlements(ZoneManager zm, Func<(int x, int y), bool> blocked)
    {
        var rng = new Random(zm.ZoneSeed(0, 0, 0, SizeSalt));
        // 開局的聚落是小的，不參加
        var order = Ruins.Shuffled(zm.Villages.Skip(1), rng);
        // 大的各在不同的國家
        var large = order.DistinctBy(v => zm.NationAt(v.x, v.y).Id).Take(rng.Next(FewestLarge, MostLarge + 1)).ToHashSet();
        var medium = order.Where(v => !large.Contains(v)).Take((int)Math.Round(zm.Villages.Count * MediumPercent / 100.0)).ToHashSet();
        foreach (var v in zm.Villages)
            all[v] = large.Contains(v) || medium.Contains(v)
                ? LayOut(v, large.Contains(v), new Random(zm.ZoneSeed(v.x, v.y, Zone.SurfaceZ, LayoutSalt)), blocked) : Settlement.Small(v);
    }

    // 中的往上、下、左、右其中一邊多一區，那一區是市集。大的是 2×2 的正方形，中心在其中一角，斜角那一區靠另外兩區接過去；
    // 多出來的三區裡一區是市集。每一種排法都有不能蓋的區時，維持小的
    private static Settlement LayOut((int x, int y) v, bool large, Random rng, Func<(int x, int y), bool> blocked)
    {
        var ways = large
            ? from dx in new[] { -1, 1 } from dy in new[] { -1, 1 } select new[] { (x: v.x + dx, y: v.y), (x: v.x, y: v.y + dy), (x: v.x + dx, y: v.y + dy) }
            : Roads.Ways.Select(w => new[] { (x: v.x + w.DX, y: v.y + w.DY) });
        if (Ruins.Shuffled(ways, rng).FirstOrDefault(zones => !zones.Any(blocked)) is not { } more) return Settlement.Small(v);
        return new Settlement(v, large ? SettlementSize.Large : SettlementSize.Medium, more.Prepend(v).ToList(), more[rng.Next(more.Length)]);
    }
}
