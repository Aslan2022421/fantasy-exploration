using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 聚落蓋在哪、路、隘口與渡口、國界、據點合不合地形。只看世界地圖與路網，不生成區
internal static class SiteReport
{
    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight, Side = ZoneManager.ZonesPerCell;
    private static readonly int[] Tiers = { 1, 2, 4, 5, 6, 8 };

    private sealed record Row(int Seed, int Villages, Dictionary<string, int> Spots, Dictionary<string, double> Everywhere, double Nearest, Dictionary<int, int> Rings, int Lost, int Dead, int Seams, int Off, int Joined,
        double[] Flows, int Passes, int Fords, Dictionary<string, int> Kinds, int Guards, int Border, int Held, double HeldAnywhere, int Lairs, int LostLairs, int Alone, double Top, int[] Sizes, Strongholds.Reason[] Skipped, int Built);

    public static void Print(int seed, int worlds)
    {
        var rows = Enumerable.Range(seed, worlds).AsParallel().AsOrdered().Select(Look).ToList();
        string Of(Func<Row, double> value, string form = "0")
        {
            var all = rows.Select(value).Order().ToList();
            return $"{all[0].ToString(form)}／{all[all.Count / 2].ToString(form)}／{all[^1].ToString(form)}";
        }
        var total = (double)rows.Sum(r => r.Villages);
        Console.WriteLine($"選址：{worlds} 個世界，聚落（連開局村）{total:0} 座。每項是最少／中位／最多");
        Console.WriteLine($"　每個世界 {Of(r => r.Villages)} 座；兩座最近隔 {Of(r => r.Nearest, "0.0")} 格（一格的寬是 1，直的一格 1.5）");
        foreach (var spot in rows[0].Spots.Keys)
            Console.WriteLine($"　{spot}：{100 * rows.Sum(r => r.Spots[spot]) / total:0.0}%（隨便一格陸地 {100 * rows.Average(r => r.Everywhere[spot]):0.0}%）");
        foreach (var tier in Tiers) Console.WriteLine($"　第 {tier} 階的圈：{Of(r => r.Rings.GetValueOrDefault(tier))} 座，平均 {rows.Average(r => r.Rings.GetValueOrDefault(tier)):0.0}");
        Console.WriteLine($"　走不到的聚落 {rows.Sum(r => r.Lost)}、斷頭路 {rows.Sum(r => r.Dead)}、隔壁沒接上的路口 {rows.Sum(r => r.Seams)}、跟路網不相連的路 {rows.Sum(r => r.Off)}；有路的聚落 {100 * rows.Sum(r => r.Joined) / total:0}%");
        var flows = rows.SelectMany(r => r.Flows).Order().ToList();
        Console.WriteLine($"　河的水量（累計 25、50、67、75、90%）：{string.Join("、", new[] { 25, 50, 67, 75, 90 }.Select(p => $"{flows[flows.Count * p / 100]:0}"))}，最大 {flows[^1]:0}；最高的地方 {Of(r => r.Top, "0.00")}");
        Console.WriteLine($"　隘口 {Of(r => r.Passes)} 格，沒有的 {rows.Count(r => r.Passes == 0)} 個世界；大河渡口 {Of(r => r.Fords)} 格，沒有的 {rows.Count(r => r.Fords == 0)} 個世界；守著的聚落 {Of(r => r.Guards)} 座");
        foreach (var kind in rows.SelectMany(r => r.Kinds.Keys).Distinct().Order())
            Console.WriteLine($"　{kind}：{Of(r => r.Kinds.GetValueOrDefault(kind))} 座，共 {rows.Sum(r => r.Kinds.GetValueOrDefault(kind))}，沒有的 {rows.Count(r => r.Kinds.GetValueOrDefault(kind) == 0)} 個世界");
        foreach (var (name, i) in new[] { "小", "中", "大" }.Select((n, i) => (n, i))) Console.WriteLine($"　{name}的：{Of(r => r.Sizes[i])} 座，共 {rows.Sum(r => r.Sizes[i])}");
        int Forts(Row r) => r.Kinds.GetValueOrDefault("要地") + r.Kinds.GetValueOrDefault("要塞");
        Console.WriteLine($"　要地與要塞都沒有的 {rows.Count(r => Forts(r) == 0)} 個世界；其中有隘口或渡口的 {rows.Count(r => Forts(r) == 0 && r.Passes + r.Fords > 0)} 個（全部有隘口或渡口的 {rows.Count(r => r.Passes + r.Fords > 0)} 個）");
        Console.WriteLine($"　蓋在隘口或渡口上的 {Of(r => r.Built)} 座，共 {rows.Sum(r => r.Built)}；沒蓋成的地方：{Why(rows)}");
        Console.WriteLine($"　　兩種都沒有的世界裡，沒蓋成的地方：{Why(rows.Where(r => Forts(r) == 0))}");
        Console.WriteLine($"　國界落在山或大河上：{100.0 * rows.Sum(r => r.Held) / rows.Sum(r => r.Border):0.0}%（隨便兩格相鄰的陸地 {100 * rows.Average(r => r.HeldAnywhere):0.0}%）；每個世界 {Of(r => 100.0 * r.Held / Math.Max(1, r.Border))}%");
        Console.WriteLine($"　據點 {Of(r => r.Lairs)} 處，走不到的 {rows.Sum(r => r.LostLairs)}；沒有聚落的國家 {Of(r => r.Alone)}");
    }

    private static string Why(IEnumerable<Row> rows) => string.Join("、", rows.SelectMany(r => r.Skipped).GroupBy(r => r).OrderBy(g => g.Key).Select(g => $"{g.Key switch
    {
        Strongholds.Reason.Settled => "已經有一般聚落", Strongholds.Reason.Terrain => "不放聚落的地形或走不到", Strongholds.Reason.Close => "離另一座太近",
        Strongholds.Reason.Full => "名額滿了", _ => "沒有可以拿掉的聚落",
    }} {g.Count()}"));

    private static Row Look(int seed)
    {
        var zm = new ZoneManager(seed);
        var (t, land, roads) = (zm.Terrains, zm.Terrains.Land, zm.Roads);
        var homes = zm.Villages.Select(v => (x: v.x / Side, y: v.y / Side)).ToList();
        var ground = Geography.Cells.Where(p => land.IsLand(p.x, p.y) && t.CanReach(p.x, p.y)).ToList();
        IEnumerable<(int x, int y)> Beside((int x, int y) p) => Roads.Ways.Select(w => (x: p.x + w.DX, y: p.y + w.DY)).Where(n => n.x >= 0 && n.y >= 0 && n.x < W && n.y < H);
        bool OnSea((int x, int y) p) => Beside(p).Any(n => land.IsSea(n.x, n.y));
        bool OnLake((int x, int y) p) => Beside(p).Any(n => land.IsLake(n.x, n.y));
        bool OnRiver((int x, int y) p) => land.IsRiver(p.x, p.y) || Beside(p).Any(n => land.IsRiver(n.x, n.y));
        var spots = new Dictionary<string, Func<(int x, int y), bool>>
        {
            ["河口"] = p => land.IsRiver(p.x, p.y) && OnSea(p), ["湖邊"] = OnLake, ["海邊"] = OnSea, ["河邊（河上或隔壁是河）"] = OnRiver,
            ["以上任何一種"] = p => OnSea(p) || OnLake(p) || OnRiver(p), ["山上"] = p => land.IsMountain(p.x, p.y), ["很乾（乾濕 -0.3 以下）"] = p => land.Wetness(p.x, p.y) < -0.3,
        };
        double Apart((int x, int y) a, (int x, int y) b) => Math.Sqrt((a.x - b.x) * (a.x - b.x) + 2.25 * (a.y - b.y) * (a.y - b.y));

        var zones = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight) where roads.HasRoad(x, y) select (x, y)).ToList();
        var dead = zones.Count(p => Roads.Ways.Count(w => roads.At(p.x, p.y).HasFlag(w.Side)) == 1 && !zm.IsVillage(p.x, p.y) && !roads.Ends.Contains(p));
        var seams = zones.Sum(p => Roads.Ways.Count(w => roads.At(p.x, p.y).HasFlag(w.Side) && !roads.At(p.x + w.DX, p.y + w.DY).HasFlag(w.Back)));
        var net = RoadReport.Flood(zm.Villages[0], p => Roads.Ways.Where(w => roads.At(p.x, p.y).HasFlag(w.Side)).Select(w => (p.x + w.DX, p.y + w.DY))).Count;

        bool Holds((int x, int y) p) => land.IsMountain(p.x, p.y) || land.IsBigRiver(p.x, p.y);
        var pairs = ground.SelectMany(p => new[] { (A: p, B: (x: p.x + 1, y: p.y)), (A: p, B: (x: p.x, y: p.y + 1)) }).Where(e => e.B.x < W && e.B.y < H && land.IsLand(e.B.x, e.B.y)).ToList();
        var border = pairs.Where(e => zm.Nations.At(e.A.x, e.A.y) != zm.Nations.At(e.B.x, e.B.y)).ToList();
        var settled = zm.Villages.Select(v => zm.NationAt(v.x, v.y).Id).Distinct().Count();
        return new Row(seed, homes.Count, spots.ToDictionary(s => s.Key, s => homes.Count(s.Value)), spots.ToDictionary(s => s.Key, s => (double)ground.Count(s.Value) / ground.Count),
            homes.Min(a => homes.Where(b => b != a).Min(b => Apart(a, b))), homes.GroupBy(p => t.TierAt(p.x, p.y)).ToDictionary(g => g.Key, g => g.Count()),
            homes.Count(p => !t.CanReach(p.x, p.y)), dead, seams, zones.Count - net, zm.Villages.Count(v => roads.HasRoad(v.x, v.y)),
            ground.Where(p => land.IsRiver(p.x, p.y)).Select(p => land.Flow(p.x, p.y)).ToArray(), zm.Passages.Passes.Count, zm.Passages.Fords.Count,
            zm.Villages.GroupBy(v => KindOf(zm, v)).ToDictionary(g => g.Key, g => g.Count()),
            homes.Count(p => zm.Passages.GuardedFrom(p.x, p.y)),
            border.Count, border.Count(e => Holds(e.A) || Holds(e.B)), pairs.Count(e => Holds(e.A) || Holds(e.B)) / (double)pairs.Count,
            zm.Lairs.All.Count, zm.Lairs.All.Count(l => !zm.CanReach(l.WX, l.WY)), Nations.Count - settled, ground.Max(p => land.Height(p.x, p.y)),
            new[] { SettlementSize.Small, SettlementSize.Medium, SettlementSize.Large }.Select(s => zm.Villages.Count(v => zm.SettlementAt(v.x, v.y)!.Size == s)).ToArray(),
            zm.Strongholds.Skipped.ToArray(), zm.Strongholds.Built.Count);
    }

    private static string KindOf(ZoneManager zm, (int x, int y) v) => zm.KindName(v.x, v.y);
}
