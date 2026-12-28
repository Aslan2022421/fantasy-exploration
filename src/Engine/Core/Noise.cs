namespace FantasyExploration.Engine;

// 平滑的雜訊（2D simplex）：相近的格子數值相近，範圍約 -1～1，同一個種子結果一樣。裝著的套件沒有這種雜訊
public sealed class Noise(int seed)
{
    private const double Skew = 0.36602540378443865, Unskew = 0.21132486540518712;
    private static readonly (int x, int y)[] Gradients = { (1, 1), (-1, 1), (1, -1), (-1, -1), (1, 0), (-1, 0), (0, 1), (0, -1) };

    public double At(double x, double y)
    {
        var s = (x + y) * Skew;
        int i = (int)Math.Floor(x + s), j = (int)Math.Floor(y + s);
        var t = (i + j) * Unskew;
        double x0 = x - (i - t), y0 = y - (j - t);
        var (i1, j1) = x0 > y0 ? (1, 0) : (0, 1);
        return 70 * (Corner(i, j, x0, y0) + Corner(i + i1, j + j1, x0 - i1 + Unskew, y0 - j1 + Unskew)
            + Corner(i + 1, j + 1, x0 - 1 + 2 * Unskew, y0 - 1 + 2 * Unskew));
    }

    // 三層疊起來，每一層細一倍、影響少一半（FastNoise 的 FBM，gain 0.5、lacunarity 2）
    public double Fractal(double x, double y) => (At(x, y) + At(2 * x, 2 * y) / 2 + At(4 * x, 4 * y) / 4) / 1.75;

    private double Corner(int i, int j, double x, double y)
    {
        var t = 0.5 - x * x - y * y;
        if (t <= 0) return 0;
        var h = unchecked((uint)(seed * 374761393 + i * 668265263 + j * 1274126177));
        h = unchecked((h ^ (h >> 13)) * 1274126177u);
        var (gx, gy) = Gradients[(h ^ (h >> 16)) & 7];
        return t * t * t * t * (gx * x + gy * y);
    }
}
