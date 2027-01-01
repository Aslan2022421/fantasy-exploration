namespace FantasyExploration.Engine;

// 地圖底色（R9）：照 QudHack 的 Background.cs，色值直接用；中午照使用者的 Qud 白天截圖量到的（20, 60, 60）。地表照一天第幾回合在表上兩個時刻之間平均過渡；
// 地下用 Qud 原本的深綠（15, 59, 58），每深一層乘 0.88，最暗到 0.2 倍。
public static class MapBackground
{
    // （一天第幾回合，紅、綠、藍 0～1）
    private static readonly (int Turn, double R, double G, double B)[] Surface =
    {
        (0, 0.03, 0.07, 0.15), (260, 0.04, 0.08, 0.17), (325, 0.18, 0.13, 0.19), (400, 0.09, 0.23, 0.24),
        (650, 20 / 255.0, 60 / 255.0, 60 / 255.0), (860, 0.11, 0.23, 0.20), (950, 0.22, 0.13, 0.11), (1010, 0.13, 0.09, 0.18),
        (1080, 0.04, 0.07, 0.16), (1200, 0.03, 0.07, 0.15),
    };

    public const double DeepFactor = 0.88, DarkestFactor = 0.2;
    public const int DeepR = 15, DeepG = 59, DeepB = 58;

    // turnOfDay 是一天第幾回合（0～1199）；depth 是地表往下第幾層，0 是地表
    public static (int R, int G, int B) At(int turnOfDay, int depth)
    {
        if (depth > 0)
        {
            var f = Math.Max(DarkestFactor, Math.Pow(DeepFactor, depth));
            return (Byte(DeepR * f), Byte(DeepG * f), Byte(DeepB * f));
        }
        var turn = Math.Clamp(turnOfDay, 0, Surface[^1].Turn);
        for (var i = 0; i < Surface.Length - 1; i++)
        {
            var (a, b) = (Surface[i], Surface[i + 1]);
            if (turn > b.Turn) continue;
            var t = (turn - a.Turn) / (double)(b.Turn - a.Turn);
            return (Byte(255 * (a.R + (b.R - a.R) * t)), Byte(255 * (a.G + (b.G - a.G) * t)), Byte(255 * (a.B + (b.B - a.B) * t)));
        }
        var last = Surface[^1];
        return (Byte(255 * last.R), Byte(255 * last.G), Byte(255 * last.B));
    }

    private static int Byte(double v) => (int)Math.Round(v);
}
