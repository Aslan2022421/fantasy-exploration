using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 世界地圖（Terrains）：開局村落在哪、難度的圈各多大、各種地形的比例與幾個世界沒有；另外畫成圖
internal static class TerrainReport
{
    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;
    private static readonly int[] Tiers = { 1, 2, 4, 5, 6, 8 };

    // 圖上的顏色，也是圖例的順序
    private static readonly (string Land, (byte, byte, byte) Color)[] Colors =
    {
        ("WorldGrassland", (124, 178, 74)), ("WorldCanyon", (186, 96, 60)), ("WorldMarsh", (70, 120, 96)), ("WorldReedMarsh", (150, 170, 110)),
        ("WorldHills", (170, 150, 84)), ("WorldDesert", (232, 208, 120)), ("WorldTaiga", (44, 96, 84)),
        ("WorldJungle", (34, 130, 50)), ("WorldTundra", (170, 178, 160)), ("WorldFungalForest", (160, 84, 160)), ("WorldBananaGrove", (206, 190, 40)),
        ("WorldDeepJungle", (14, 84, 34)), ("WorldCrystalLand", (120, 220, 214)), ("WorldIceField", (240, 246, 250)), ("WorldMountains", (120, 104, 92)),
        ("WorldRiver", (60, 150, 240)), ("WorldLake", (90, 120, 230)), ("WorldGreatLake", (44, 60, 190)), ("WorldSea", (62, 110, 150)), ("WorldShoal", (150, 160, 150)),
        ("WorldDeepSea", (20, 40, 78)), ("WorldCoralReef", (240, 110, 110)), ("WorldCraters", (90, 90, 90)), ("WorldRuins", (60, 50, 60)), ("WorldAncientCity", (230, 130, 30)),
    };

    private static readonly (byte, byte, byte) Red = (255, 0, 0), White = (255, 255, 255);

    private sealed record Row(int Seed, WorldShape Shape, (int x, int y) Home, Dictionary<int, int> Rings, Dictionary<string, int> Lands, int Land, int Reached, int Shoals, double Farthest,
        double[] Far, Dictionary<Heat, int> Heats, bool NearMountain);

    public static void Print(int seed, int worlds)
    {
        var rows = Enumerable.Range(seed, worlds).AsParallel().AsOrdered().Select(Look).ToList();
        string Of(Func<Row, double> value)
        {
            var all = rows.Select(value).Order().ToList();
            return $"{all[0]:0}／{all[all.Count / 2]:0}／{all[^1]:0}";
        }
        Console.WriteLine($"世界地圖：{worlds} 個世界。每項是最少／中位／最多");
        Console.WriteLine($"　開局村走得到的陸地占全部陸地 {Of(r => 100.0 * r.Reached / r.Land)}%　淺灘 {Of(r => r.Shoals)} 格，有開的 {rows.Count(r => r.Shoals > 0)} 個世界　最遠要走 {Of(r => r.Farthest)}");
        Console.WriteLine($"　附近 2 格內有山的開局村 {rows.Count(r => r.NearMountain)} 個");
        foreach (var tier in Tiers)
            Console.WriteLine($"　第 {tier} 階的圈：走得到的陸地 {Of(r => r.Rings.GetValueOrDefault(tier))} 格，平均占走得到的陸地 {rows.Average(r => 100.0 * r.Rings.GetValueOrDefault(tier) / r.Reached):0}%，沒有的 {rows.Count(r => !r.Rings.ContainsKey(tier))} 個世界");
        var far = rows.SelectMany(r => r.Far).Order().ToList();
        Console.WriteLine($"　路程的分布（累計 15、32、52、68、84%）：{string.Join("、", new[] { 15, 32, 52, 68, 84 }.Select(p => $"{far[far.Count * p / 100]:0.0}"))}");
        Console.WriteLine($"　陸地冷熱：冷 {rows.Average(r => 100.0 * r.Heats.GetValueOrDefault(Heat.Cold) / r.Land):0}%、溫和 {rows.Average(r => 100.0 * r.Heats.GetValueOrDefault(Heat.Mild) / r.Land):0}%、熱 {rows.Average(r => 100.0 * r.Heats.GetValueOrDefault(Heat.Hot) / r.Land):0}%；冷 {Of(r => 100.0 * r.Heats.GetValueOrDefault(Heat.Cold) / r.Land)}%、熱 {Of(r => 100.0 * r.Heats.GetValueOrDefault(Heat.Hot) / r.Land)}%");
        foreach (var (land, _) in Colors)
            Console.WriteLine($"　{GameObjectFactory.NameOf(land)}：{Of(r => r.Lands.GetValueOrDefault(land))} 格，平均 {rows.Average(r => r.Lands.GetValueOrDefault(land)):0}，沒有的 {rows.Count(r => !r.Lands.ContainsKey(land))} 個世界");
        Console.WriteLine("　開局村落在哪（世界切成 8×5 塊，數字是幾個世界）：");
        for (var y = 0; y < 5; y++) Console.WriteLine("　　" + string.Join(" ", Enumerable.Range(0, 8).Select(x => $"{rows.Count(r => r.Home.x / 10 == x && r.Home.y / 5 == y),4}")));
        foreach (var (shape, name) in LandReport.Names)
            if (rows.Where(r => r.Shape == shape).ToList() is { Count: > 0 } same)
                Console.WriteLine($"　　{name}：平均在 ({same.Average(r => r.Home.x):0.0}, {same.Average(r => r.Home.y):0.0})，西、中、東三等分 {string.Join("、", Enumerable.Range(0, 3).Select(i => same.Count(r => r.Home.x * 3 / W == i)))}");
        // 照絕對的乾濕分會怎樣：全部世界第 1 階的乾濕照 20、40、20、20% 切，看開局村在東邊三分之一的世界
        var worldsNow = Enumerable.Range(seed, worlds).AsParallel().AsOrdered().Select(s => new ZoneManager(s).Terrains).ToList();
        List<double> Wet(Terrains t) => Geography.Cells.Where(p => t.TierAt(p.x, p.y) == 1 && t.Land.IsLand(p.x, p.y) && !t.Land.IsMountain(p.x, p.y)).Select(p => t.Land.Wetness(p.x, p.y)).ToList();
        var wets = worldsNow.Select(t => (t.Home, Wet: Wet(t))).ToList();
        var dry = wets.SelectMany(w => w.Wet).Order().ToList() is var all && all.Count > 0 ? all[all.Count / 5] : 0;
        var east = wets.Where(w => w.Home.x * 3 / W == 2).ToList();
        Console.WriteLine($"　如果第 1 階照絕對的乾濕分：開局村在東邊的 {east.Count} 個世界裡，一半以上是峽谷的有 {east.Count(w => w.Wet.Count(v => v < dry) * 2 > w.Wet.Count)} 個，整圈沒有沼澤與蘆葦沼的有 {east.Count(w => w.Wet.All(v => v < all[all.Count * 3 / 5]))} 個");
        var twice = rows.Take(20).All(r => Look(r.Seed).Home == r.Home);
        Console.WriteLine($"　同一個種子兩次開局村一樣：{twice}");
    }

    private static Row Look(int seed)
    {
        var t = new ZoneManager(seed).Terrains;
        var land = Geography.Cells.Where(p => t.Land.IsLand(p.x, p.y)).ToList();
        var reached = land.Where(p => t.CanReach(p.x, p.y)).ToList();
        return new Row(seed, t.Land.Shape, t.Home, reached.GroupBy(p => t.TierAt(p.x, p.y)).ToDictionary(g => g.Key, g => g.Count()),
            Geography.Cells.GroupBy(p => t.At(p.x, p.y)).ToDictionary(g => g.Key, g => g.Count()), land.Count, reached.Count,
            Geography.Cells.Count(p => t.At(p.x, p.y) == TerrainFeatures.Shoal), reached.Max(p => t.FarFrom(p.x, p.y)), reached.Select(p => t.FarFrom(p.x, p.y)).ToArray(),
            land.GroupBy(p => t.HeatAt(p.x, p.y)).ToDictionary(g => g.Key, g => g.Count()),
            land.Any(p => t.Land.IsMountain(p.x, p.y) && Math.Max(Math.Abs(p.x - t.Home.x), Math.Abs(p.y - t.Home.y)) <= 2));
    }

    // 每種形狀各畫幾個種子：最後的地形（標出開局村與圈的線）、冷熱、難度的圈，再加一張圖例
    public static void Draw(int seed, string folder, int each)
    {
        Directory.CreateDirectory(folder);
        foreach (var (shape, name) in LandReport.Names)
            foreach (var s in Enumerable.Range(seed, 1000).Where(s => new ZoneManager(s).Terrains.Land.Shape == shape).Take(each))
            {
                var t = new ZoneManager(s).Terrains;
                string Path(string what) => System.IO.Path.Combine(folder, $"{name}-種子{s}-{what}.png");
                bool Home(int x, int y) => (x, y) == t.Home;
                MapImage.Save(Path("地形"), W, H, (x, y) => Home(x, y) ? Red : Colors.First(c => c.Land == t.At(x, y)).Color, (x, y, ex, ey) => Line(t, x, y, ex, ey));
                MapImage.Save(Path("冷熱"), W, H, (x, y) => Home(x, y) ? White : t.Land.IsSea(x, y) ? ((byte)30, (byte)34, (byte)44) : HeatColor(t, x, y));
                MapImage.Save(Path("難度圈"), W, H, (x, y) => Home(x, y) ? White : RingColor(t, x, y));
            }
        File.WriteAllLines(System.IO.Path.Combine(folder, "圖例.txt"), Colors.Select(c => $"{c.Color.Item1},{c.Color.Item2},{c.Color.Item3}\t{GameObjectFactory.NameOf(c.Land)}"));
        Console.WriteLine($"圖存在 {folder}");
    }

    // 兩格的圈不同，中間畫黑線；海裡不畫
    private static bool Line(Terrains t, int x, int y, int ex, int ey) =>
        ex < W && ey < H && t.CanReach(x, y) && t.CanReach(ex, ey) && !t.Land.IsSea(x, y) && !t.Land.IsSea(ex, ey) && t.TierAt(x, y) != t.TierAt(ex, ey);

    // 冷藍、溫和黃綠、熱紅；深淺照多冷多熱
    private static (byte, byte, byte) HeatColor(Terrains t, int x, int y)
    {
        var w = t.Warmth(x, y);
        return t.HeatAt(x, y) switch
        {
            Heat.Cold => LandReport.Mix((150, 190, 240), (30, 70, 190), -w),
            Heat.Hot => LandReport.Mix((250, 190, 110), (200, 40, 30), w),
            _ => LandReport.Mix((130, 190, 130), (200, 210, 120), w * 3 + 0.5),
        };
    }

    private static (byte, byte, byte) RingColor(Terrains t, int x, int y) => t.At(x, y) == TerrainFeatures.DeepSea ? ((byte)20, (byte)24, (byte)34)
        : !t.CanReach(x, y) ? ((byte)70, (byte)70, (byte)76)
        : LandReport.Mix((90, 200, 110), (200, 40, 60), Array.IndexOf(Tiers, t.TierAt(x, y)) / 5.0) is var c && t.Land.IsSea(x, y) ? ((byte)(c.Item1 / 2), (byte)(c.Item2 / 2), (byte)(c.Item3 / 2)) : c;
}
