namespace FantasyExploration.Engine;

public enum SettlementSize { Small, Medium, Large }

// 哪一種聚落：小的是村莊；中的是城鎮，守著隘口或大河渡口的是要地；大的是城堡，守著的是要塞
public enum SettlementKind { Village, Town, Outpost, Castle, Fortress }

// 一個聚落：占世界地圖一格（3×3 區）。Zones 是有建築的區，中心排第一；Markets 是其中有哪幾區是市集（小的一次也沒有，中的一區，大的 1～2 區）。其他的區是郊外
public sealed record Settlement((int x, int y) Home, SettlementSize Size, IReadOnlyList<(int x, int y)> Zones, IReadOnlyList<(int x, int y)> Markets)
{
    // 守著隘口或大河渡口
    public bool Guards { get; init; }

    public SettlementKind Kind => (Size, Guards) switch
    {
        (SettlementSize.Small, _) => SettlementKind.Village,
        (SettlementSize.Medium, false) => SettlementKind.Town,
        (SettlementSize.Medium, true) => SettlementKind.Outpost,
        (_, false) => SettlementKind.Castle,
        _ => SettlementKind.Fortress,
    };

    public string KindName => Kind switch
    {
        SettlementKind.Village => "村莊", SettlementKind.Town => "城鎮", SettlementKind.Outpost => "要地", SettlementKind.Castle => "城堡", _ => "要塞",
    };

    // 接在聚落名字後面的字
    public string Suffix => Kind switch
    {
        SettlementKind.Village => "村", SettlementKind.Town => "鎮", _ => KindName,
    };

    // 首領怎麼稱呼（使用者定）；住在哪裡在 Leaders
    public string Leader => Kind switch
    {
        SettlementKind.Village => "村長", SettlementKind.Town => "市長", SettlementKind.Castle => "國王", _ => "指揮官",
    };

    // 第一個市集；沒有市集是 null（舊程式只問一個市集時用）
    public (int x, int y)? Market => Markets.Count > 0 ? Markets[0] : null;

    public static Settlement Small((int x, int y) home) => new(home, SettlementSize.Small, new[] { home }, Array.Empty<(int x, int y)>());
}

// 每個聚落多大、建築占哪幾區（design/PLAN.md 的「聚落大小與市集」）。由世界種子決定，不用存檔。
// R21：有建築的區數改成範圍：小 1～2（開局的聚落固定 1）、中 2～4、大 4～9；市集中 1 區、大 1～2 區，占在非中心的建築區裡。
// 從中心那一區開始，一區一區往上、下、左、右接（不斜接），不排固定正方形
public sealed class Settlements
{
    // 用自己的亂數：誰大誰小、各聚落怎麼排
    private const int SizeSalt = 44, LayoutSalt = 45;

    // 大的 3～4 個，中的是總數的 15%，其他都是小的
    public const int FewestLarge = 3, MostLarge = 4, MediumPercent = 15;

    // 有建築的區數範圍
    public const int SmallFewest = 1, SmallMost = 2, MediumFewest = 2, MediumMost = 4, LargeFewest = 4, LargeMost = 9;

    // 這麼多座聚落（連開局村）裡，大的與中的各幾座
    public static (int Large, int Medium) SlotsFor(int count, Random rng) => (rng.Next(FewestLarge, MostLarge + 1), (int)Math.Round(count * MediumPercent / 100.0));

    private readonly Dictionary<(int x, int y), Settlement> all = new();

    public Settlement Of((int x, int y) home) => all[home];

    public Settlements(ZoneManager zm)
    {
        var rng = new Random(zm.ZoneSeed(0, 0, 0, SizeSalt));
        var (built, slots) = (zm.Strongholds.Built, zm.Strongholds.Slots);
        // 開局的聚落是小的，不參加；固定 1 區有建築（R28）
        all[zm.Villages[0]] = Settlement.Small(zm.Villages[0]);
        var order = Ruins.Shuffled(zm.Villages.Skip(1), rng);
        // 大的各在不同的國家
        int Nation((int x, int y) v) => zm.NationAt(v.x, v.y).Id;
        // 蓋在隘口與渡口上的先占名額：名額混在一起抽，抽到大的有幾座就挑幾座；中的放不下的一定是大的
        var forts = order.Where(built.Contains).ToList();
        var drawn = Ruins.Shuffled(Enumerable.Range(0, slots.Large + slots.Medium), rng).Take(forts.Count).Count(i => i < slots.Large);
        var large = forts.DistinctBy(Nation).Take(Math.Max(drawn, forts.Count - slots.Medium)).ToHashSet();
        // 剩下的名額給一般的聚落
        var taken = large.Select(Nation).ToHashSet();
        var others = order.Where(v => !built.Contains(v)).ToList();
        large.UnionWith(others.Where(v => !taken.Contains(Nation(v))).DistinctBy(Nation).Take(slots.Large - large.Count).ToList());
        var medium = forts.Concat(others).Where(v => !large.Contains(v)).Take(slots.Medium).ToHashSet();
        foreach (var v in order)
            all[v] = LayOut(v, large.Contains(v) ? SettlementSize.Large : medium.Contains(v) ? SettlementSize.Medium : SettlementSize.Small,
                new Random(zm.ZoneSeed(v.x, v.y, Zone.SurfaceZ, LayoutSalt))) with { Guards = zm.Passages.GuardedFrom(v.x / ZoneManager.ZonesPerCell, v.y / ZoneManager.ZonesPerCell) };
    }

    // 從中心一區一區往上下左右長到這一種大小的範圍裡抽的數目。
    // 市集從中心以外的建築區挑：中的 1 區，大的 1～2 區；小的沒有市集
    private static Settlement LayOut((int x, int y) v, SettlementSize size, Random rng)
    {
        var (fewest, most) = size switch
        {
            SettlementSize.Small => (SmallFewest, SmallMost),
            SettlementSize.Medium => (MediumFewest, MediumMost),
            _ => (LargeFewest, LargeMost),
        };
        var want = rng.Next(fewest, most + 1);
        var zones = new List<(int x, int y)> { v };
        while (zones.Count < want)
        {
            // 候選：在 3×3 裡、跟已經有的某一區共邊、不在裡面
            var frontier = zones.SelectMany(z => Roads.Ways.Select(w => (x: z.x + w.DX, y: z.y + w.DY)))
                .Where(p => Math.Abs(p.x - v.x) <= 1 && Math.Abs(p.y - v.y) <= 1 && !zones.Contains(p))
                .Distinct().OrderBy(_ => rng.Next()).ToList();
            zones.Add(frontier[0]);
        }
        var markets = new List<(int x, int y)>();
        if (size != SettlementSize.Small && zones.Count > 1)
        {
            var extra = zones.Skip(1).OrderBy(_ => rng.Next()).ToList();
            var count = size == SettlementSize.Medium ? 1 : Math.Min(extra.Count, 1 + rng.Next(2));
            markets.AddRange(extra.Take(count));
        }
        return new Settlement(v, size, zones, markets);
    }
}
