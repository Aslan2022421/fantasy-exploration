namespace FantasyExploration.Engine;

using static LandNumbers;

// 聚落蓋在世界地圖的哪一格：先給每一格打分數，越適合住人的越先蓋，彼此隔開一段距離。
// 分數照 Fantasy Map Simulator 的適居度（河口、海岸、港灣、湖、河的水量、太高、太乾）。它也看冷熱，這裡不看，冷的地方照樣有聚落。
// 挑法照 Azgaar 的 burgs-generator（MIT）：分數乘 0.5～1 的隨機數，從高到低放，放不滿就縮短距離重來
public static class SettlementSites
{
    // 開局村排第一個，再挑 count 座
    public static List<(int x, int y)> Pick(Terrains terrains, int count, Func<(int x, int y), bool> allowed, Random rng)
    {
        var land = terrains.Land;
        var score = Scores(land);
        var order = Geography.Cells.Where(p => land.IsLand(p.x, p.y) && allowed(p)).Select(p => (At: p, Score: score[p.x, p.y] * (0.5 + rng.NextDouble() / 2)))
            .OrderByDescending(p => p.Score).Select(p => p.At).ToList();
        for (var apart = Spacing(count); ; apart /= SpacingShrink)
        {
            var picked = new List<(int x, int y)> { terrains.Home };
            foreach (var p in order)
            {
                if (picked.Count > count) break;
                if (picked.All(q => Apart(p, q) >= apart)) picked.Add(p);
            }
            if (picked.Count > count) return picked;
        }
    }

    // 一開始隔多遠：Azgaar 的（寬＋高）÷150 ÷（座數的 0.7 次方 ÷66）
    private static double Spacing(int count) => (ZoneManager.MapWidth + ZoneManager.MapHeight * RowHeight) / 150 / (Math.Pow(count, 0.7) / 66);

    private static double Apart((int x, int y) a, (int x, int y) b)
    {
        var (dx, dy) = (a.x - b.x, (a.y - b.y) * RowHeight);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    // 每一格適不適合住人；水裡是 0
    public static double[,] Scores(Geography land)
    {
        var score = new double[ZoneManager.MapWidth, ZoneManager.MapHeight];
        var ground = Geography.Cells.Where(p => land.IsLand(p.x, p.y)).ToList();
        var lakes = land.Lakes.SelectMany(l => l.Cells.Select(c => (c, l))).ToDictionary(p => p.c, p => p.l);
        var (mean, most) = (ground.Average(p => land.Flow(p.x, p.y)), ground.Max(p => land.Flow(p.x, p.y)));
        foreach (var p in ground)
        {
            var (x, y) = p;
            var s = LivableByWetness[Math.Clamp((int)((land.Wetness(x, y) + 1) / 2 * LivableByWetness.Length), 0, LivableByWetness.Length - 1)];
            if (land.IsRiver(x, y)) s += FlowWorth * Math.Clamp((land.Flow(x, y) - mean) / (most - mean), 0, 1);
            s -= (land.Height(x, y) - LivableHeight) * HeightLoss;
            var shore = Geography.Beside(p).Where(n => !land.IsLand(n.x, n.y)).ToList();
            if (shore.Count > 0)
            {
                if (land.IsRiver(x, y)) s += EstuaryWorth;
                if (shore.Where(lakes.ContainsKey).Select(n => lakes[n]).FirstOrDefault() is { } lake)
                    s += lake.Outlet != null ? FreshLakeWorth : lake.Dry ? DryLakeWorth : SaltLakeWorth;
                else s += CoastWorth + (GameState.Neighbors(x, y).Count(n => land.IsSea(n.x, n.y)) == 1 ? HarborWorth : 0);
            }
            score[x, y] = Math.Max(s, 1);
        }
        return score;
    }
}
