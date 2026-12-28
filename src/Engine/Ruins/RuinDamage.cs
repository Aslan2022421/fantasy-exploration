namespace FantasyExploration.Engine;

// 毀滅留下的樣子（多寡都是自訂）：攻下是牆上的缺口與碎石、撞開的門；怪獸襲擊是一條撞穿的大洞；
// 死者爬起來時牆多半完好，墓從裡面打開；荒廢是塌得最多，長了植物
public static class RuinDamage
{
    // from 到 to 是怪獸撞穿的方向（往下的路）。surface 是地上的部分，風吹雨打塌得更多
    public static void Apply(RuinPlan plan, RuinFate fate, (int x, int y) from, (int x, int y) to, bool surface)
    {
        var rng = plan.Rng;
        switch (fate)
        {
            case RuinFate.Taken: Breach(plan, surface ? 4 : rng.Next(5, 9), rng); break;
            case RuinFate.Beast: Smash(plan, from, to, rng); break;
            case RuinFate.Abandoned: Collapse(plan, surface, rng); break;
        }
        if (surface) Weather(plan, fate switch { RuinFate.Abandoned => 45, RuinFate.Risen => 8, _ => 25 }, rng);
        plan.Join();
        plan.TidyDoors();
    }

    // 牆上打開幾個缺口，碎石散在兩邊；門一半給撞開
    private static void Breach(RuinPlan p, int holes, Random rng)
    {
        var walls = Ruins.Shuffled(RuinPlan.All.Where(c => p[c.x, c.y] == RuinCell.Wall && GameState.Neighbors(c.x, c.y).Count(n => p.IsOpen(n.x, n.y)) >= 5), rng);
        foreach (var (cx, cy) in walls.Take(holes)) Blast(p, cx, cy, 1.2, 45, rng);
        foreach (var (x, y) in RuinPlan.All.Where(c => p[c.x, c.y] == RuinCell.Door).ToList())
            if (rng.Next(2) == 0) p.Cells[x, y] = RuinCell.Rubble;
    }

    // 以 (cx, cy) 為中心，半徑 r 裡的牆與岩石打掉，旁邊一格的地板有 scatter% 是碎石
    private static void Blast(RuinPlan p, int cx, int cy, double r, int scatter, Random rng)
    {
        for (var x = cx - 4; x <= cx + 4; x++)
            for (var y = cy - 3; y <= cy + 3; y++)
            {
                if (x < 1 || y < 1 || x >= Zone.Width - 1 || y >= Zone.Height - 1) continue;
                var d = Math.Sqrt((x - cx) * (x - cx) / 1.5 + (y - cy) * (y - cy));
                if (d <= r) p.Cells[x, y] = rng.Next(100) < 60 ? RuinCell.Rubble : RuinCell.Floor;
                else if (d <= r + 1.5 && p.Cells[x, y] == RuinCell.Floor && rng.Next(100) < scatter) p.Cells[x, y] = RuinCell.Rubble;
            }
    }

    // 從 from 一路撞到 to，寬三到五格，稍微彎來彎去
    private static void Smash(RuinPlan p, (int x, int y) from, (int x, int y) to, Random rng)
    {
        double x = from.x, y = from.y, sway = 0;
        for (var i = 0; i < 200 && Math.Abs(to.x - x) + Math.Abs(to.y - y) > 1.5; i++)
        {
            var angle = Math.Atan2((to.y - y) * 1.5, to.x - x) + sway;
            sway = Math.Clamp(sway + (rng.NextDouble() - 0.5) * 0.5, -0.7, 0.7);
            (x, y) = (Math.Clamp(x + Math.Cos(angle), 2, Zone.Width - 3), Math.Clamp(y + Math.Sin(angle) * 0.67, 2, Zone.Height - 3));
            Blast(p, (int)Math.Round(x), (int)Math.Round(y), 1.5 + rng.NextDouble() * 0.7, 8, rng);
        }
    }

    // 一片一片塌下來：雜訊最高的 CollapsePercent 變回岩石，牆有一部分垮成碎石，濕氣重的地方長東西
    private const int CollapsePercent = 16, FallenWallPercent = 18, GrownPercent = 22;

    private static void Collapse(RuinPlan p, bool surface, Random rng)
    {
        var (fall, grow) = (new Noise(rng.Next()), new Noise(rng.Next()));
        var open = RuinPlan.All.Where(c => p.IsOpen(c.x, c.y)).ToList();
        foreach (var (x, y) in open.OrderByDescending(c => grow.Fractal(c.x * 0.1, c.y * 0.15)).Take(open.Count * GrownPercent / 100)) p.Overgrown[x, y] = true;
        foreach (var (x, y) in RuinPlan.All)
        {
            if (p[x, y] == RuinCell.Wall && rng.Next(100) < FallenWallPercent && GameState.Neighbors(x, y).Any(n => p.IsOpen(n.x, n.y))) p.Cells[x, y] = RuinCell.Rubble;
            else if (p[x, y] == RuinCell.Door && rng.Next(2) == 0) p.Cells[x, y] = RuinCell.Floor;
            else if (p[x, y] == RuinCell.Floor && rng.Next(12) == 0) p.Cells[x, y] = RuinCell.Rubble;
        }
        if (surface) return;
        foreach (var (x, y) in open.OrderByDescending(c => fall.Fractal(c.x * 0.12, c.y * 0.2)).Take(open.Count * CollapsePercent / 100)) p.Cells[x, y] = RuinCell.Rock;
    }

    // 地上的牆：每一格再有 percent% 塌掉
    private static void Weather(RuinPlan p, int percent, Random rng)
    {
        foreach (var (x, y) in RuinPlan.All)
            if (p[x, y] is RuinCell.Wall && rng.Next(100) < percent) p.Cells[x, y] = rng.Next(3) == 0 ? RuinCell.Floor : RuinCell.Rubble;
            else if (p[x, y] == RuinCell.Door) p.Cells[x, y] = RuinCell.Floor;
    }
}
