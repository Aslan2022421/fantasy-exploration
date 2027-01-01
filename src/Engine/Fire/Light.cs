namespace FantasyExploration.Engine;

// 亮度（照 Qud 的 LightLevel）：同一格有好幾種時取最亮的；高過 None 才看得清
public enum LightLevel : byte { Blackout = 0, None = 1, Dim = 15, Safe = 30, Darkvision = 50, Light = 200, Omniscient = 255 }

// 光源（照 Qud 的 LightSource）：半徑幾格的圓，擋視線的東西會擋光；放在地上、生物帶在身上都照。
// Radius 9999 是整區。Darkvision 是夜視：只有冒險者自己身上的才算，別人看不到
public sealed class LightSource : Part
{
    public const int WholeZone = 9999;

    public int Radius { get; set; } = 5;
    public bool Lit { get; set; } = true;
    public bool Darkvision { get; set; }
}

// 一區每一格多亮（照 Qud 的 Zone.AddLight、MixLight）
public static class Lighting
{
    // 看得清的最遠幾格（Qud 的 PlayerVisibilityRadius）
    public const int SightRadius = 80;

    // 著火的生物照亮幾格
    public const int BurningRadius = 3;

    // 沒有光時，身邊幾格照樣記成看過（Qud 的 Daylight）
    public const int FeelRadius = 3;

    // 月光：夜裡地表至少看得清幾格（使用者定；Qud 夜裡沒有光）
    public const int MoonRadius = 10;

    // 日光：以冒險者為中心 radius 格，超過一區的寬就是整區。牆會不會擋不用算：看不看得到本來就要視線通
    public static void AddDaylight(LightLevel[,] map, GameObject viewer, int radius)
    {
        if (radius <= 0) return;
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                int dx = x - viewer.X, dy = y - viewer.Y;
                if (map[x, y] < LightLevel.Light && (radius > Zone.Width || dx * dx + dy * dy <= radius * radius)) map[x, y] = LightLevel.Light;
            }
    }

    // ambient 是整區都有的光；viewer 是冒險者，只有他的夜視算數
    public static LightLevel[,] Compute(Zone zone, GameObject? viewer, LightLevel ambient = LightLevel.None)
    {
        var map = new LightLevel[Zone.Width, Zone.Height];
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++) map[x, y] = ambient;
        foreach (var o in zone.AllObjects())
        {
            Add(o, o);
            // 著火的生物也照亮 3 格
            if (o.HasEffect<BurningEffect>()) Shine(o, BurningRadius, LightLevel.Light);
            // 聚落裡拿著火把的人
            if (o.HasEffect<TorchInHandEffect>()) Shine(o, TorchInHandEffect.Radius, LightLevel.Light);
            if (o.GetPart<Body>() is not { } body) continue;
            foreach (var worn in body.Equipped.Values.Distinct()) Add(worn, o);
        }
        return map;

        void Add(GameObject source, GameObject at)
        {
            if (source.GetPart<LightSource>() is not { Lit: true } light || (light.Darkvision && at != viewer)) return;
            Shine(at, light.Radius, light.Darkvision ? LightLevel.Darkvision : LightLevel.Light);
        }

        void Shine(GameObject at, int radius, LightLevel level)
        {
            var reach = radius == LightSource.WholeZone ? null : Fov.Compute(zone, at.X, at.Y, radius);
            var (x0, x1, y0, y1) = reach == null ? (0, Zone.Width - 1, 0, Zone.Height - 1)
                : (Math.Max(0, at.X - radius), Math.Min(Zone.Width - 1, at.X + radius), Math.Max(0, at.Y - radius), Math.Min(Zone.Height - 1, at.Y + radius));
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                {
                    int dx = x - at.X, dy = y - at.Y;
                    if (map[x, y] >= level || (reach != null && (!reach[x, y] || dx * dx + dy * dy > radius * radius))) continue;
                    map[x, y] = level;
                }
        }
    }
}
