using GoRogue.MapGeneration;
using GoRogue.MapGeneration.ContextComponents;
using SadRogue.Primitives.GridViews;
using ShaiRandom.Generators;

namespace FantasyExploration.Engine;

// 六種格局，都是當場照亂數畫，不用畫好的圖樣。地下畫滿一整層，地表畫小的（Bounds 比較小）。
// 陵墓用 GoRogue 的 DungeonMazeMapSteps（房間加迷宮），其他五種 GoRogue 沒有對應的，自己畫
public static class RuinLayouts
{
    public static readonly (int X0, int Y0, int X1, int Y1) Whole = (2, 2, Zone.Width - 3, Zone.Height - 3);

    public static RuinPlan Draw(RuinKind kind, (int X0, int Y0, int X1, int Y1) bounds, Random rng)
    {
        var plan = new RuinPlan(bounds, rng) { ExtraDoorPercent = kind is RuinKind.Temple or RuinKind.Tomb ? 4 : 15 };
        switch (kind)
        {
            case RuinKind.Castle: Castle(plan, rng); break;
            case RuinKind.Tower: Tower(plan, rng); break;
            case RuinKind.Temple: Temple(plan, rng); break;
            case RuinKind.Tomb: Tomb(plan, rng); break;
            case RuinKind.Town: Town(plan, rng); break;
            default: Mine(plan, rng); break;
        }
        plan.OpenDoors();
        plan.Before = plan.Rooms();
        plan.Join();
        return plan;
    }

    // 一圈包一圈：外牆、內牆、中間的內堡；兩圈之間隔成一段一段
    private static void Castle(RuinPlan p, Random rng)
    {
        var (x0, y0, x1, y1) = p.Bounds;
        var big = y1 - y0 >= 16;
        (int gx, int gy) = big ? (rng.Next(7, 11), rng.Next(4, 6)) : (rng.Next(5, 8), 3);
        p.Room(x0, y0, x1, y1);
        Split(p, x0, y0, x1, y1, gx, gy, big ? rng.Next(3, 5) : 2, rng);
        (x0, y0, x1, y1) = (x0 + gx, y0 + gy, x1 - gx, y1 - gy);
        Ring(p, x0, y0, x1, y1);
        if (!big) return;
        int kx = rng.Next(12, 17), ky = 4;
        Split(p, x0, y0, x1, y1, kx, ky, 2, rng);
        (x0, y0, x1, y1) = (x0 + kx, y0 + ky, x1 - kx, y1 - ky);
        if (y1 - y0 < 3) (y0, y1) = (y0 - 1, y1 + 1);
        Ring(p, x0, y0, x1, y1);
        var middle = (x0 + x1) / 2 + rng.Next(-2, 3);
        for (var y = y0; y <= y1; y++) p.Cells[middle, y] = RuinCell.Wall;
    }

    private static void Ring(RuinPlan p, int x0, int y0, int x1, int y1)
    {
        for (var x = x0; x <= x1; x++) p.Cells[x, y0] = p.Cells[x, y1] = RuinCell.Wall;
        for (var y = y0; y <= y1; y++) p.Cells[x0, y] = p.Cells[x1, y] = RuinCell.Wall;
    }

    // 外圈與內圈之間（寬 gx、高 gy）：上下各砌幾道直牆，左右各一道橫牆
    private static void Split(RuinPlan p, int x0, int y0, int x1, int y1, int gx, int gy, int parts, Random rng)
    {
        foreach (var top in new[] { true, false })
            for (var i = 0; i <= parts; i++)
            {
                var x = x0 + gx + (x1 - x0 - 2 * gx) * i / parts + (i == 0 || i == parts ? 0 : rng.Next(-2, 3));
                for (var y = top ? y0 : y1 - gy; y <= (top ? y0 + gy : y1); y++) p.Cells[x, y] = RuinCell.Wall;
            }
        if (y1 - y0 - 2 * gy < 6) return;
        foreach (var from in new[] { x0, x1 - gx })
        {
            var y = (y0 + y1) / 2 + rng.Next(-1, 2);
            for (var x = from; x <= from + gx; x++) p.Cells[x, y] = RuinCell.Wall;
        }
    }

    // 一圓包一圓：房間繞著中間那一間；地下兩旁各有一座小的
    private static void Tower(RuinPlan p, Random rng)
    {
        var (x0, y0, x1, y1) = p.Bounds;
        double cx = (x0 + x1) / 2.0, cy = (y0 + y1) / 2.0, r = (y1 - y0) / 2.0;
        var big = r >= 8;
        Disc(p, cx, cy, r);
        if (big) Sectors(p, cx, cy, r, 0.58 * r, rng.Next(6, 9), rng);
        Disc(p, cx, cy, big ? 0.6 * r : 0.55 * r);
        if (!big) return;
        Sectors(p, cx, cy, 0.6 * r, 0.28 * r, rng.Next(3, 5), rng);
        Disc(p, cx, cy, 0.32 * r);
        foreach (var left in new[] { true, false })
        {
            var small = 3.5 + rng.NextDouble() * 1.5;
            var sx = left ? rng.Next(11, 16) : rng.Next(64, 69);
            Disc(p, sx, rng.Next(y0 + 6, y1 - 5), small);
        }
    }

    // 一格的高是寬的一倍半，橫的多算幾格看起來才圓
    private static double Far(double cx, double cy, int x, int y) => Math.Sqrt((x - cx) * (x - cx) / 2.25 + (y - cy) * (y - cy));

    // 圓裡面是地板，最外一圈是牆
    private static void Disc(RuinPlan p, double cx, double cy, double r)
    {
        // 多 0.3 格，最上面與最下面才不會只凸出一兩格
        bool In(int x, int y) => Far(cx, cy, x, y) <= r + 0.3;
        foreach (var (x, y) in RuinPlan.All)
            if (In(x, y)) p.Cells[x, y] = GameState.Neighbors(x, y).All(n => In(n.x, n.y)) ? RuinCell.Floor : RuinCell.Wall;
    }

    // 圓環照角度分成 n 間
    private static void Sectors(RuinPlan p, double cx, double cy, double outer, double inner, int n, Random rng)
    {
        var turn = rng.NextDouble() * Math.PI;
        int Of(int x, int y) => (int)((Math.Atan2(y - cy, (x - cx) / 1.5) + Math.PI + turn) / (2 * Math.PI) * n) % n;
        foreach (var (x, y) in RuinPlan.All)
            if (Far(cx, cy, x, y) <= outer && Far(cx, cy, x, y) > inner && p.Cells[x, y] == RuinCell.Floor
                && new[] { (1, 0), (0, 1), (1, 1) }.Any(d => Of(x + d.Item1, y + d.Item2) != Of(x, y))) p.Cells[x, y] = RuinCell.Wall;
    }

    // 中間一座長長的大廳立著兩排柱子，上下兩側是對稱的小間；兩頭是門廳與內殿
    private static void Temple(RuinPlan p, Random rng)
    {
        var (x0, y0, x1, y1) = p.Bounds;
        var middle = (y0 + y1) / 2;
        var half = y1 - y0 >= 16 ? rng.Next(4, 6) : 3;
        int end = y1 - y0 >= 16 ? rng.Next(9, 13) : 5, left = x0 + end, right = x1 - end;
        p.Room(left, middle - half, right, middle + half);
        for (var x = left + 3; x <= right - 3; x += 4)
            foreach (var y in new[] { middle - half + 2, middle + half - 2 }) p.Cells[x, y] = RuinCell.Wall;
        p.Room(x0, middle - half + 1, left, middle + half - 1);
        p.Room(right, middle - half + 1, x1, middle + half - 1);
        p.Cells[left, middle] = p.Cells[right, middle] = RuinCell.Door;
        // 小間多寬、門開在哪，上下兩排照同一份
        for (var x = left; x + 5 <= right;)
        {
            var width = Math.Min(rng.Next(6, 11), right - x);
            if (right - x - width < 5) width = right - x;
            var door = x + rng.Next(2, width - 1);
            // 避開柱子正後方
            if ((door - left - 3) % 4 == 0) door += door + 1 < x + width ? 1 : -1;
            p.Room(x, y0, x + width, middle - half);
            p.Room(x, middle + half, x + width, y1);
            p.Cells[door, middle - half] = p.Cells[door, middle + half] = RuinCell.Door;
            x += width;
        }
    }

    // 很多小墓室，用一格寬的迷宮相連（GoRogue）。它的尺寸要奇數
    private static void Tomb(RuinPlan p, Random rng)
    {
        var (x0, y0, x1, y1) = p.Bounds;
        int w = (x1 - x0) / 2 * 2 + 1, h = (y1 - y0) / 2 * 2 + 1;
        var dice = new MizuchiRandom((ulong)rng.Next());
        var many = w * h / 90;
        var made = new Generator(w, h).ConfigAndGenerateSafe(g => g.AddSteps(DefaultAlgorithms.DungeonMazeMapSteps(dice, many, many + 4, 3, 5, 1.4f, 1f,
            maxPlacementAttempts: 30, maxSidesToConnect: 2, cancelSideConnectionSelectChance: 80, cancelConnectionPlacementChance: 100, saveDeadEndChance: 15)));
        var open = made.Context.GetFirst<IGridView<bool>>("WallFloor");
        for (var x = 0; x < w; x++)
            for (var y = 0; y < h; y++) if (open[x, y]) p.Cells[x0 + x, y0 + y] = RuinCell.Floor;
        foreach (var (_, doors) in made.Context.GetFirst<DoorList>("Doors").DoorsPerRoom)
            foreach (var d in doors.Doors) p.Cells[x0 + d.X, y0 + d.Y] = RuinCell.Door;
        foreach (var (x, y) in RuinPlan.All)
            if (p.Cells[x, y] == RuinCell.Rock && GameState.Neighbors(x, y).Any(n => p.IsOpen(n.x, n.y))) p.Cells[x, y] = RuinCell.Wall;
    }

    // 一棟一棟分開的房子；地下是各家的地窖，用坑道相通（RuinPlan.Join）
    private static void Town(RuinPlan p, Random rng)
    {
        var (x0, y0, x1, y1) = p.Bounds;
        var built = new List<(int x0, int y0, int x1, int y1)>();
        var many = Math.Max(3, (x1 - x0) * (y1 - y0) / 125);
        for (var tries = 0; built.Count < many && tries < 500; tries++)
        {
            int w = rng.Next(7, 13), h = rng.Next(5, 8);
            if (x1 - w < x0 || y1 - h < y0) continue;
            int x = rng.Next(x0, x1 - w + 1), y = rng.Next(y0, y1 - h + 1);
            if (built.Any(b => x <= b.x1 + 3 && x + w >= b.x0 - 3 && y <= b.y1 + 2 && y + h >= b.y0 - 2)) continue;
            built.Add((x, y, x + w, y + h));
            p.Room(x, y, x + w, y + h);
            // 大的隔成兩間
            if (w >= 10 && rng.Next(2) == 0) for (var j = y; j <= y + h; j++) p.Cells[x + w / 2, j] = RuinCell.Wall;
        }
    }

    // 一條彎彎曲曲的主坑道，上下一直分岔，盡頭有的挖成小室。都是天然岩石，沒有砌牆
    private static void Mine(RuinPlan p, Random rng)
    {
        var (x0, y0, x1, y1) = p.Bounds;
        void Floor(int x, int y) { if (x >= x0 && x <= x1 && y >= y0 && y <= y1) p.Cells[x, y] = RuinCell.Floor; }
        var y = rng.Next(y0 + (y1 - y0) / 3, y1 - (y1 - y0) / 3);
        var next = x0 + rng.Next(3, 7);
        for (var x = x0; x <= x1; x++)
        {
            if (rng.Next(4) == 0) y = Math.Clamp(y + rng.Next(-1, 2), y0 + 2, y1 - 3);
            Floor(x, y);
            Floor(x, y + 1);
            if (x < next) continue;
            next = x + rng.Next(4, 8);
            Branch(x, rng.Next(2) == 0 ? -1 : 1, y);
            if (rng.Next(3) == 0) Branch(x, 1, y);
        }

        // 往上或往下挖幾格，再往左或往右
        void Branch(int x, int dy, int from)
        {
            var at = from;
            for (var i = rng.Next(4, 11); i > 0 && at + dy > y0 && at + dy < y1; i--) Floor(rng.Next(5) == 0 ? x += rng.Next(-1, 2) : x, at += dy);
            var dx = rng.Next(2) == 0 ? -1 : 1;
            for (var i = rng.Next(3, 10); i > 0 && x + dx > x0 && x + dx < x1; i--)
            {
                Floor(x += dx, at);
                if (rng.Next(6) == 0 && at + dy > y0 && at + dy < y1) Floor(x, at += dy);
            }
            if (rng.Next(3) != 0) return;
            for (var i = -1; i <= 1; i++) for (var j = -1; j <= 1; j++) Floor(x + i, at + j);
        }
    }
}
