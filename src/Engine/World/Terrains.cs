namespace FantasyExploration.Engine;

// 世界地圖每一格是哪種地形。種類與每種的樣子寫在 data/blueprints/WorldTerrain*.xml，這裡只決定擺在哪。
// 自訂：Qud 的世界地圖是畫好的，我們照世界種子生。離開局村由近到遠分成幾圈，越外圈階級越高；同一圈照乾濕分，乾濕相近的連成一片。
// 圈與乾濕都照名次分，不照數值，所以每個世界每種地形的份量差不多。湖、河、散布的小塊在 TerrainFeatures
public sealed class Terrains
{
    public const string Start = "WorldGrassland";

    // 一圈佔全世界多少（%），裡面由乾到濕的地形各佔這一圈多少（%）。Tier 是這一圈的階級，給 TerrainFeatures 挑地方用
    private sealed record Ring(int Tier, int Share, params (string Land, int Share)[] Lands);

    private static readonly Ring[] Rings =
    {
        new(1, 15, ("WorldCanyon", 20), (Start, 40), ("WorldMarsh", 20), ("WorldReedMarsh", 20)),
        new(2, 17, ("WorldDesert", 45), ("WorldHills", 55)),
        new(4, 20, ("WorldMountains", 50), ("WorldJungle", 50)),
        new(5, 16, ("WorldFungalForest", 50), ("WorldBananaGrove", 50)),
        new(6, 16, ("WorldDeepJungle", 100)),
        new(8, 16, ("WorldCrystalLand", 100)),
    };

    // 每條河從世界地圖的哪一格流出來
    public IReadOnlyList<(int x, int y)> RiverSources { get; }

    private readonly string[,] cells = new string[ZoneManager.MapWidth, ZoneManager.MapHeight];

    public Terrains(int seed)
    {
        var (wet, rough) = (new Noise(seed), new Noise(unchecked(seed * 31 + 7)));
        var tiers = new int[ZoneManager.MapWidth, ZoneManager.MapHeight];
        var outward = (from x in Enumerable.Range(0, ZoneManager.MapWidth) from y in Enumerable.Range(0, ZoneManager.MapHeight)
            orderby FromStart(x, y) + rough.Fractal(x * 0.06, y * 0.08) * 0.22, x, y select (x, y)).ToList();
        foreach (var (ring, inRing) in Split(outward, Rings, r => r.Share))
        {
            var dryToWet = inRing.OrderBy(p => wet.Fractal(p.x * 0.04, p.y * 0.06)).ThenBy(p => p).ToList();
            foreach (var (land, part) in Split(dryToWet, ring.Lands, l => l.Share))
                foreach (var (x, y) in part) (cells[x, y], tiers[x, y]) = (land.Land, ring.Tier);
        }
        // 開局村那一格與周圍一圈以上
        foreach (var (x, y) in outward.Where(p => FromStart(p.x, p.y) < 0.1)) (cells[x, y], tiers[x, y]) = (Start, 1);
        var features = new TerrainFeatures(cells, tiers, new Random(unchecked(seed * 17 + 3)), rough);
        features.Place();
        RiverSources = features.Springs;
    }

    // 離世界正中央多遠：到上下左右的邊都是 1
    private static double FromStart(int x, int y)
    {
        double dx = (x - ZoneManager.MapWidth / 2) / (ZoneManager.MapWidth / 2.0), dy = (y - ZoneManager.MapHeight / 2) / (ZoneManager.MapHeight / 2.0);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    // 排好的格子照份量切成幾段
    private static IEnumerable<(T Part, List<(int x, int y)> Cells)> Split<T>(List<(int x, int y)> sorted, T[] parts, Func<T, int> share)
    {
        var (from, total) = (0, 0);
        foreach (var part in parts)
        {
            total += share(part);
            var to = sorted.Count * total / 100;
            yield return (part, sorted.GetRange(from, to - from));
            from = to;
        }
    }

    // 世界地圖第 (x, y) 格的地形（藍圖名）
    public string At(int x, int y) => cells[x, y];

    public static string Tag(string terrain, string tag, string fallback = "") => GameObjectFactory.Get(terrain).Tags.GetValueOrDefault(tag) ?? fallback;
    public static int Number(string terrain, string tag) => int.Parse(Tag(terrain, tag, "0"));
}
