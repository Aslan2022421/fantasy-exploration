namespace FantasyExploration.Engine;

// 地表一區裡岩石、水、隕坑、房間的形狀，照地形的標籤（說明在 data/blueprints/WorldTerrain2.xml）。大小與多寡都是自訂。
// 擋路的東西都離邊緣兩格以上：外圍一圈走得通，隔壁區才走得過來，水也不會把一區切成兩半
public static class SurfaceShapes
{
    public const string Shallow = "ShallowWater", Deep = "Water";
    private const int Margin = 2;

    public static void Fill(ZoneManager zm, int wx, int wy, string land, string?[,] solid, bool[,] wet, Random rng)
    {
        if (Terrains.Number(land, "River") > 0) RiverShape.Carve(zm, wx, wy, solid, wet, rng);
        else Water(land, solid, wet, rng);
        if (Terrains.Number(land, "Craters") is > 0 and var craters) Craters(Terrains.Tag(land, "Rock"), craters, solid, rng);
        else if (Terrains.Number(land, "Rooms") == 0) Rock(land, solid, rng);
    }

    private static List<(int x, int y)> Inner() =>
        (from x in Enumerable.Range(Margin, Zone.Width - 2 * Margin) from y in Enumerable.Range(Margin, Zone.Height - 2 * Margin) select (x, y)).ToList();

    public static bool IsInner(int x, int y) => x >= Margin && y >= Margin && x < Zone.Width - Margin && y < Zone.Height - Margin;

    // 岩石：照平滑的雜訊成片。RockGrain 越大，塊越小越碎
    private static void Rock(string land, string?[,] solid, Random rng)
    {
        var percent = Terrains.Number(land, "RockPercent");
        if (percent == 0) return;
        var noise = new Noise(rng.Next());
        var grain = Math.Max(1, Terrains.Number(land, "RockGrain"));
        var cells = Inner().OrderByDescending(p => noise.Fractal(p.x * 0.06 * grain, p.y * 0.12 * grain)).ToList();
        foreach (var (x, y) in cells.Take(cells.Count * percent / 100)) solid[x, y] = Terrains.Tag(land, "Rock");
    }

    // 水塘、湖、海：雜訊最高的 WaterPercent 是水，其中最高的 DeepPercent（佔整區）是深水，所以深水外面都圍著淺水。
    // DeepPercent 是 100 的（深海）連邊緣都是深水
    private static void Water(string land, string?[,] solid, bool[,] wet, Random rng)
    {
        var percent = Terrains.Number(land, "WaterPercent");
        if (percent == 0) return;
        var noise = new Noise(rng.Next());
        var cells = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) select (x, y))
            .OrderByDescending(p => noise.Fractal(p.x * 0.05, p.y * 0.1)).ToList();
        foreach (var (x, y) in cells.Take(cells.Count * percent / 100)) wet[x, y] = true;
        var deep = Terrains.Number(land, "DeepPercent");
        foreach (var (x, y) in cells.Take(cells.Count * deep / 100))
            if (deep == 100 || IsInner(x, y)) solid[x, y] = Deep;
    }

    // 隕坑：一圈一圈隆起的岩石，每一圈有缺口走得進去
    private static void Craters(string rock, int count, string?[,] solid, Random rng)
    {
        for (; count > 0; count--)
        {
            var r = rng.Next(4, 10);
            int cx = rng.Next(6, Zone.Width - 6), cy = rng.Next(4, Zone.Height - 4);
            var noise = new Noise(rng.Next());
            foreach (var (x, y) in Inner())
            {
                // 一格的高是寬的一倍半，橫的多算幾格看起來才圓
                double dx = (x - cx) / 1.5, dy = y - cy, d = Math.Sqrt(dx * dx + dy * dy);
                if (d < r - 0.9) solid[x, y] = null;
                else if (d < r + 0.6 && noise.At(dx / r * 1.6, dy / r * 1.6) > -0.35) solid[x, y] = rock;
            }
        }
    }

    // 廢墟與古城：Rooms 間長方形的房間，牆每一格有 GapPercent 的機率塌掉，另外一定留兩個門口。屋裡沒有樹
    public static void Rooms(string land, string?[,] solid, Random rng)
    {
        var (count, gap, rock) = (Terrains.Number(land, "Rooms"), Terrains.Number(land, "GapPercent"), Terrains.Tag(land, "Rock"));
        var built = new List<(int x0, int y0, int x1, int y1)>();
        for (var tries = 0; built.Count < count && tries < 400; tries++)
        {
            int w = rng.Next(7, 17), h = rng.Next(5, 10), x0 = rng.Next(Margin, Zone.Width - Margin - w), y0 = rng.Next(Margin, Zone.Height - Margin - h);
            int x1 = x0 + w - 1, y1 = y0 + h - 1;
            // 房間之間至少隔一格，當作巷子
            if (built.Any(b => x0 <= b.x1 + 1 && x1 >= b.x0 - 1 && y0 <= b.y1 + 1 && y1 >= b.y0 - 1)) continue;
            built.Add((x0, y0, x1, y1));
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                    solid[x, y] = (x == x0 || x == x1 || y == y0 || y == y1) && rng.Next(100) >= gap ? rock : null;
            solid[rng.Next(x0 + 1, x1), rng.Next(2) == 0 ? y0 : y1] = null;
            solid[rng.Next(2) == 0 ? x0 : x1, rng.Next(y0 + 1, y1)] = null;
        }
    }

    // 房間的牆照旁邊接著哪幾面牆換字（跟村莊的房子一樣的雙線）；不是房間也不是遺跡的牆是 null
    private const string Joints = "═║═╚║║╔╠═╝═╩╗╣╦╬";

    public static string? WallGlyph(string land, string?[,] solid, int x, int y)
    {
        if (solid[x, y] != RuinBuilder.Wall && (Terrains.Number(land, "Rooms") == 0 || solid[x, y] != Terrains.Tag(land, "Rock"))) return null;
        var glyph = Joint((dx, dy) => Zone.Inside(x + dx, y + dy) && solid[x + dx, y + dy] == solid[x, y]);
        // 地表上單獨的一格是塌剩的一截牆，不是柱子
        return glyph == Pillar ? "═" : glyph;
    }

    // 四邊都沒接著牆的，是一根柱子
    public const string Pillar = "▓";

    // wall 是旁邊那一格接不接得上
    public static string Joint(Func<int, int, bool> wall)
    {
        var sides = (wall(0, -1) ? 1 : 0) + (wall(1, 0) ? 2 : 0) + (wall(0, 1) ? 4 : 0) + (wall(-1, 0) ? 8 : 0);
        return sides == 0 ? Pillar : Joints[sides].ToString();
    }
}
