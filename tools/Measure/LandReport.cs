using System.Diagnostics;
using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 世界本來的樣子（Geography）：陸地、山地、河、湖各多少，三種形狀分開看；另外畫成圖
internal static class LandReport
{
    private const int W = ZoneManager.MapWidth, H = ZoneManager.MapHeight;

    internal static readonly Dictionary<WorldShape, string> Names = new()
    {
        [WorldShape.Continent] = "大陸", [WorldShape.Peninsula] = "半島", [WorldShape.InlandSea] = "內海",
    };

    private sealed record Row(int Seed, WorldShape Shape, double Land, double Mountain, double Main, int Islands, int Rivers, int ShortestRiver, double RiverLength, int LongestRiver,
        int Uphill, int Cut, int Lakes, double LakeSize, int BiggestLake, double Dry, double Wet, int EdgeLand, int Abreast, int OpenLakes, int LakeRivers, double Rain, int RiverLand, bool FlipX, bool FlipY);

    public static void Print(int seed, int worlds)
    {
        var rows = Enumerable.Range(seed, worlds).AsParallel().AsOrdered().Select(Look).ToList();
        Console.WriteLine($"世界的樣子：{worlds} 個世界，{string.Join("、", Names.Select(n => $"{n.Value} {rows.Count(r => r.Shape == n.Key)}"))}。每項是最少／中位／最多");
        foreach (var (name, some) in Names.Select(n => (n.Value, rows.Where(r => r.Shape == n.Key).ToList())).Append(("全部", rows)))
        {
            if (some.Count == 0) continue;
            string Of(Func<Row, double> value, string format = "0")
            {
                var all = some.Select(value).Order().ToList();
                return $"{all[0].ToString(format)}／{all[all.Count / 2].ToString(format)}／{all[^1].ToString(format)}";
            }
            Console.WriteLine($"　{name}：陸地占世界 {Of(r => r.Land)}%　山地占陸地 {Of(r => r.Mountain)}%　最大那塊占陸地 {Of(r => r.Main)}%　另外幾塊陸地 {Of(r => r.Islands)}");
            Console.WriteLine($"　　河 {Of(r => r.Rivers)} 條，平均長 {Of(r => r.RiverLength, "0.0")} 格，最長 {Of(r => r.LongestRiver)} 格　湖 {Of(r => r.Lakes)} 座，平均 {Of(r => r.LakeSize, "0.0")} 格，最大 {Of(r => r.BiggestLake)} 格，有出口的 {Of(r => r.OpenLakes)} 座、流出來夠大成河的 {Of(r => r.LakeRivers)} 座　河共 {Of(r => r.RiverLand)} 格　平均雨量 {Of(r => r.Rain, "0.00")}　陸地乾濕：最乾 {Of(r => r.Dry, "0.00")}，最濕 {Of(r => r.Wet, "0.00")}");
        }
        void Bad(string what, Func<Row, bool> of) =>
            Console.WriteLine($"　{what}：{rows.Count(of)} 個世界{string.Concat(rows.Where(of).Take(5).Select(r => $"（種子 {r.Seed}）"))}");
        Bad("世界邊緣有陸地", r => r.EdgeLand > 0);
        Bad("河往高處流", r => r.Uphill > 0);
        Bad("河斷在半路", r => r.Cut > 0);
        Bad("最大那塊陸地不到世界的 25%", r => r.Land * r.Main / 100 < 25);
        Bad("有的河不到 4 格", r => r.ShortestRiver < 4);
        Bad("有河並排", r => r.Abreast > 0);
        Console.WriteLine($"　　並排的格子共 {rows.Sum(r => r.Abreast)} 對");
        Bad("沒有山地", r => r.Mountain == 0);
        Bad("沒有河", r => r.Rivers == 0);
        Bad("沒有湖", r => r.Lakes == 0);
        var quarter = rows.Count / 4;
        Console.WriteLine($"　平均 {rows.Average(r => r.Rivers):0.0} 條河；雨最少的四分之一平均 {rows.OrderBy(r => r.Rain * r.Land).Take(quarter).Average(r => r.Rivers):0.0} 條，最多的四分之一 {rows.OrderByDescending(r => r.Rain * r.Land).Take(quarter).Average(r => r.Rivers):0.0} 條");
        foreach (var (shape, name) in Names)
            if (rows.Where(r => r.Shape == shape).ToList() is { Count: > 0 } same)
                Console.WriteLine($"　{name}左右翻面 {100 * same.Count(r => r.FlipX) / same.Count}%、上下翻面 {100 * same.Count(r => r.FlipY) / same.Count}%");
        Time("海陸到河湖（Geography）", s => new Geography(s));
        Time("整張世界地圖（Terrains）", s => new Terrains(s));
    }

    private static void Time(string name, Func<int, object> build)
    {
        for (var s = 0; s < 50; s++) build(s);
        var all = Enumerable.Range(100, 100).Select(s =>
        {
            var watch = Stopwatch.StartNew();
            build(s);
            return watch.Elapsed.TotalMilliseconds;
        }).Order().ToList();
        Console.WriteLine($"　建一次{name}：中位數 {all[50]:0.0} 毫秒，最久 {all[^1]:0.0} 毫秒");
    }

    private static Row Look(int seed)
    {
        var g = new Geography(seed);
        var land = Geography.Cells.Where(p => g.IsLand(p.x, p.y)).ToList();
        var (masses, lakes, rivers) = (g.Landmasses(), g.Lakes, g.Rivers);
        var wet = land.Select(p => g.Wetness(p.x, p.y)).ToList();
        int Uphill(RiverCourse r)
        {
            var all = r.Cells.Append(r.Mouth).ToList();
            return Enumerable.Range(1, all.Count - 1).Count(i => g.Height(all[i].x, all[i].y) >= g.Height(all[i - 1].x, all[i - 1].y));
        }
        return new Row(seed, g.Shape, 100.0 * land.Count / (W * H), 100.0 * land.Count(p => g.IsMountain(p.x, p.y)) / land.Count, 100.0 * masses[0].Count / land.Count, masses.Count - 1,
            rivers.Count, rivers.Select(r => r.Cells.Count).DefaultIfEmpty(int.MaxValue).Min(), rivers.Select(r => (double)r.Cells.Count).DefaultIfEmpty().Average(), rivers.Select(r => r.Cells.Count).DefaultIfEmpty().Max(),
            rivers.Sum(Uphill), rivers.Count(r => g.IsLand(r.Mouth.x, r.Mouth.y) && !g.IsRiver(r.Mouth.x, r.Mouth.y)),
            lakes.Count, lakes.Select(l => (double)l.Cells.Count).DefaultIfEmpty().Average(), lakes.Select(l => l.Cells.Count).DefaultIfEmpty().Max(), wet.Min(), wet.Max(),
            land.Count(p => p.x is 0 or W - 1 || p.y is 0 or H - 1), Abreast(g), lakes.Count(l => l.Outlet != null), lakes.Count(l => l.Outlet is { } o && g.IsRiver(o.x, o.y)),
            land.Average(p => g.Rain(p.x, p.y)), land.Count(p => g.IsRiver(p.x, p.y)), g.Flipped.X, g.Flipped.Y);
    }

    // 兩格河靠在一起，卻不是上下游：河並排，或自己繞回來貼著自己
    private static int Abreast(Geography g)
    {
        var next = g.Rivers.SelectMany(r => r.Cells.Zip(r.Cells.Skip(1).Append(r.Mouth))).ToDictionary(p => p.First, p => p.Second);
        return next.Keys.Sum(p => new[] { (p.x + 1, p.y), (p.x, p.y + 1) }.Count(n => next.TryGetValue(n, out var down) && down != p && next[p] != n));
    }

    // 每種形狀各畫幾個種子：一張看高低與水，一張看乾濕
    public static void Draw(int seed, string folder, int each)
    {
        Directory.CreateDirectory(folder);
        foreach (var (shape, name) in Names)
            foreach (var s in Enumerable.Range(seed, 1000).Where(s => new Geography(s).Shape == shape).Take(each))
            {
                var g = new Geography(s);
                MapImage.Save(Path.Combine(folder, $"{name}-種子{s}.png"), W, H, (x, y) => Ground(g, x, y));
                MapImage.Save(Path.Combine(folder, $"{name}-種子{s}-乾濕.png"), W, H, (x, y) => Wetness(g, x, y));
            }
        Console.WriteLine($"圖存在 {folder}");
    }

    internal static (byte, byte, byte) Mix((int R, int G, int B) a, (int R, int G, int B) b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return ((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    }

    // 海越深越暗，湖是紫藍，河是亮青；平地越低越綠、越高越黃；山地由褐到白
    private static (byte, byte, byte) Ground(Geography g, int x, int y)
    {
        var h = g.Height(x, y);
        if (g.IsSea(x, y)) return Mix((58, 104, 150), (18, 36, 72), (-0.34 - h) / 0.7);
        if (g.IsLake(x, y)) return (120, 130, 240);
        if (g.IsRiver(x, y)) return (40, 210, 235);
        if (g.IsMountain(x, y)) return Mix((128, 92, 68), (240, 236, 232), (h - 0.42) / 0.5);
        return Mix((72, 132, 68), (196, 184, 112), (h + 0.34) / 0.76);
    }

    // 乾是黃褐，濕是深綠
    private static (byte, byte, byte) Wetness(Geography g, int x, int y) => !g.IsLand(x, y) ? ((byte)30, (byte)50, (byte)90)
        : g.IsRiver(x, y) ? ((byte)40, (byte)210, (byte)235) : Mix((214, 178, 96), (16, 92, 60), (g.Wetness(x, y) + 0.8) / 1.6);
}
