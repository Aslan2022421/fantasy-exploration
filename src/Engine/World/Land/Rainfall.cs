namespace FantasyExploration.Engine;

using static LandNumbers;

// 每一格下多少雨：風由西往東帶著水氣，經過水面補水氣，在陸地上每過一格下一點；往高處爬時多下，翻過山就沒剩多少，背風面乾。
// 1 是水氣滿的時候一格平地的雨量
internal static class Rainfall
{
    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;

    public static double[,] Fall(double[,] height, Func<int, int, bool> isWater, Noise patches)
    {
        var rain = new double[W, H];
        var air = Enumerable.Repeat(1.0, H).ToArray();
        // 比 LiftFrom 低的起伏擋不住風
        double Top(int x, int y) => Math.Max(height[x, y], LiftFrom);
        for (var x = 0; x < W; x++)
        {
            // 風吹過來時跟上下兩列混一點，雨才不會一列一列斷開
            var before = air;
            air = Enumerable.Range(0, H).Select(y => (before[Math.Max(y - 1, 0)] + 2 * before[y] + before[Math.Min(y + 1, H - 1)]) / 4).ToArray();
            for (var y = 0; y < H; y++)
            {
                var climb = x == 0 ? 0 : Math.Max(0, Top(x, y) - Top(x - 1, y));
                var patch = 1 + RainPatches * patches.Fractal(x / PatchWave, y * RowHeight / PatchWave);
                var drop = air[y] * Math.Min(1, RainShare * patch + LiftShare * climb);
                rain[x, y] = drop / RainShare;
                air[y] -= drop;
                if (isWater(x, y)) air[y] += (1 - air[y]) * SeaRefill;
            }
        }
        return rain;
    }
}
