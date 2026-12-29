namespace FantasyExploration.Engine;

using static LandNumbers;

public enum Heat { Cold, Mild, Hot }

// 冷熱：北冷南熱，越高越冷，再加一點起伏；每個世界整體偏冷或偏熱一些（做法照舊版 v0.1.7 的 climate.js）
internal sealed class Climate
{
    private readonly Noise patches;
    private readonly double lean;

    public Climate(int seed)
    {
        patches = new Noise(Geography.Seed(seed, 60));
        lean = (new Random(Geography.Seed(seed, 61)).NextDouble() * 2 - 1) * MostLean;
    }

    // 0 是中間，越大越熱
    public double At(int x, int y, double height) => lean
        + NorthSouth * (2 * (y + 0.5) / ZoneManager.MapHeight - 1)
        + HeatPatches * patches.Fractal(x / HeatWave, y * RowHeight / HeatWave)
        - ColdPerHeight * (Math.Max(height, Waterline) - MidHeight);

    public static Heat KindOf(double warmth) => warmth < ColdBelow ? Heat.Cold : warmth > HotAbove ? Heat.Hot : Heat.Mild;
}
