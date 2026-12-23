namespace FantasyExploration.Engine;

// 世界地圖每一格是哪種地形。種類與每種的樣子寫在 data/blueprints/WorldTerrain.xml，這裡只決定擺在哪。
// 自訂：Qud 的世界地圖是畫好的，我們照世界種子生；離開局村越遠階級越高，乾濕相近的地形連成一片
public sealed class Terrains
{
    public const string Start = "WorldGrassland";

    // 每一階由乾到濕
    private static readonly string[][] ByTier =
    {
        new[] { "WorldCanyon", "WorldGrassland", "WorldMarsh" },
        new[] { "WorldDesert", "WorldHills", "WorldHills" },
        new[] { "WorldMountains", "WorldMountains", "WorldJungle" },
    };

    private readonly string[,] cells = new string[ZoneManager.MapWidth, ZoneManager.MapHeight];

    public Terrains(int seed)
    {
        var (wet, rough) = (new Noise(seed), new Noise(unchecked(seed * 31 + 7)));
        for (var x = 0; x < ZoneManager.MapWidth; x++)
            for (var y = 0; y < ZoneManager.MapHeight; y++)
            {
                double dx = (x - ZoneManager.MapWidth / 2) / (ZoneManager.MapWidth / 2.0), dy = (y - ZoneManager.MapHeight / 2) / (ZoneManager.MapHeight / 2.0);
                var far = Math.Sqrt(dx * dx + dy * dy);
                if (far < 0.1) { cells[x, y] = Start; continue; }
                far += rough.Fractal(x * 0.08, y * 0.08) * 0.25;
                var w = wet.Fractal(x * 0.05, y * 0.07);
                cells[x, y] = ByTier[far < 0.42 ? 0 : far < 0.78 ? 1 : 2][w < -0.18 ? 0 : w < 0.18 ? 1 : 2];
            }
    }

    // 世界地圖第 (x, y) 格的地形（藍圖名）
    public string At(int x, int y) => cells[x, y];

    public static string Tag(string terrain, string tag, string fallback = "") => GameObjectFactory.Get(terrain).Tags.GetValueOrDefault(tag) ?? fallback;
    public static int Number(string terrain, string tag) => int.Parse(Tag(terrain, tag, "0"));
}
