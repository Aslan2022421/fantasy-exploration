namespace FantasyExploration.Engine;

using static LandNumbers;

// 大陸、半島、內海
public enum WorldShape { Continent, Peninsula, InlandSea }

// 整個世界原本的高低，還沒有水：抽一種形狀，用幾團平滑的隆起疊出陸地，海岸用雜訊弄得不規則，靠近世界邊緣往下壓；
// 撒幾塊板塊，撞在一起的交界抬成山脈；最後加上陸地自己的起伏
internal sealed class RawLand
{
    public WorldShape Shape { get; }

    private readonly List<Blob> blobs;
    private readonly (double X, double Y)[] plates;
    private readonly bool[,] collide;
    private readonly Noise coast, warpX, warpY, bendX, bendY, hills;

    private const double Wide = ZoneManager.MapWidth, High = ZoneManager.MapHeight * RowHeight;

    // attempt：第幾次重抽。形狀不變，其他都重來
    public RawLand(int seed, int attempt)
    {
        // 形狀、山脈、各張雜訊各用各的亂數，改一樣不會動到別樣
        int Sub(int n) => unchecked((seed + attempt * 15485863) * 31 + n * 7919);
        var roll = new Random(unchecked(seed * 31)).Next(Templates.Sum(t => t.Weight));
        var template = Templates.First(t => (roll -= t.Weight) < 0);
        Shape = template.Shape;
        var rng = new Random(Sub(1));
        var (flipX, flipY) = (rng.Next(2) == 0, rng.Next(2) == 0);
        double Off() => (rng.NextDouble() * 2 - 1) * template.Jitter;
        blobs = template.Blobs.Select(b => new Blob((flipX ? 1 - b.X : b.X) + Off(), (flipY ? 1 - b.Y : b.Y) + Off(),
            b.R * (LeastRadius + rng.NextDouble() * (MostRadius - LeastRadius)), b.Rise)).ToList();

        var crust = new Random(Sub(2));
        plates = Enumerable.Range(0, Plates).Select(_ => (crust.NextDouble() * Wide, crust.NextDouble() * High)).ToArray();
        collide = new bool[Plates, Plates];
        for (var a = 0; a < Plates; a++)
            for (var b = 0; b < a; b++) collide[a, b] = collide[b, a] = crust.Next(100) < CollidePercent;
        (coast, bendX, bendY, hills, warpX, warpY) = (new(Sub(3)), new(Sub(4)), new(Sub(5)), new(Sub(6)), new(Sub(7)), new(Sub(8)));
    }

    public double At(int cellX, int cellY)
    {
        double x = cellX + 0.5, y = (cellY + 0.5) * RowHeight, rise = Rise(x, y);
        var ground = SeaFloor + (Plain - SeaFloor) * Smooth((rise - CoastLow) / (CoastHigh - CoastLow));
        // 海裡的交界只抬一點，陸地上才是完整的山脈
        var height = ground + Ridge(x, y) * Smooth(rise * 2) + HillSwing * hills.Fractal(x / HillWave, y / HillWave);
        return Geography.OnEdge(cellX, cellY) ? Math.Min(height, SeaFloor / 2) : height;
    }

    private double Rise(double x, double y)
    {
        var swing = coast.Fractal(x / CoastWave, y / CoastWave);
        var rise = CoastSwing * swing;
        double wx = x + WarpSwing * warpX.Fractal(x / WarpWave, y / WarpWave), wy = y + WarpSwing * warpY.Fractal(x / WarpWave, y / WarpWave);
        // 半徑一半以內是滿的，往外才慢慢降到 0
        foreach (var b in blobs) rise += b.Rise * Smooth(2 * (1 - Far(wx / Wide - b.X, wy / High - b.Y) / b.R));
        var edge = Math.Min(Math.Min(x, Wide - x), Math.Min(y, High - y));
        return rise - EdgeDrop * Smooth(1 - (edge + EdgeSwing * Math.Min(0, swing)) / EdgeWidth);
    }

    // 離最近兩塊板塊的交界多近；那兩塊有撞才抬升
    private double Ridge(double x, double y)
    {
        double bx = x + BendSwing * bendX.Fractal(x / BendWave, y / BendWave), by = y + BendSwing * bendY.Fractal(x / BendWave, y / BendWave);
        var (a, b, near, next) = (-1, -1, double.MaxValue, double.MaxValue);
        for (var i = 0; i < Plates; i++)
        {
            var d = Far(bx - plates[i].X, by - plates[i].Y);
            if (d < near) (a, b, near, next) = (i, a, d, near);
            else if (d < next) (b, next) = (i, d);
        }
        return collide[a, b] ? RidgeHeight * Smooth(1 - (next - near) / 2 / RidgeHalfWidth) : 0;
    }

    private static double Far(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);

    private static double Smooth(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
}
