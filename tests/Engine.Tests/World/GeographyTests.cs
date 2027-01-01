using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 世界本來的樣子（Geography）：海陸、山脈、雨、湖、河、乾濕
public class GeographyTests
{
    private static readonly List<(int Seed, Geography World)> Worlds = Enumerable.Range(0, 60).Select(s => (s, new Geography(s))).ToList();

    private static IEnumerable<(int x, int y)> Beside((int x, int y) p) =>
        new[] { (p.x, p.y - 1), (p.x + 1, p.y), (p.x, p.y + 1), (p.x - 1, p.y) }
        .Where(n => n.Item1 is >= 0 and < ZoneManager.MapWidth && n.Item2 is >= 0 and < ZoneManager.MapHeight);

    [Fact]
    public void 同一個種子每次一樣_不同種子不一樣()
    {
        static string Draw(Geography g) => g.Shape + string.Concat(Geography.Cells.Select(p => $"{g.Height(p.x, p.y):R},{g.Wetness(p.x, p.y):R},{g.IsSea(p.x, p.y)},{g.IsLake(p.x, p.y)},{g.IsRiver(p.x, p.y)};"));
        var drawn = Worlds.Take(10).Select(w => Draw(w.World)).ToList();
        Assert.Equal(drawn, Enumerable.Range(0, 10).Select(s => Draw(new Geography(s))));
        Assert.Equal(10, drawn.Distinct().Count());
    }

    [Fact]
    public void 三種形狀都抽得到() => Assert.Equal(3, Worlds.Select(w => w.World.Shape).Distinct().Count());

    // 只抽形狀與翻面，不算後面的雨和河（RawLand 是引擎內部的，所以用反射）。陸地太小會重抽，這裡看的是第一次抽到的
    private static (WorldShape Shape, bool X, bool Y) FirstDraw(int seed)
    {
        var land = Activator.CreateInstance(RawLand, seed, 0)!;
        return ((WorldShape)RawLand.GetProperty("Shape")!.GetValue(land)!, (bool)RawLand.GetProperty("FlipX")!.GetValue(land)!, (bool)RawLand.GetProperty("FlipY")!.GetValue(land)!);
    }

    private static readonly Type RawLand = typeof(Geography).Assembly.GetType("FantasyExploration.Engine.RawLand", throwOnError: true)!;

    // .NET 的 Random 拿到相差固定值的種子，抽出來的也差不多相差固定值；沒打散時，抽到半島就幾乎都不翻面
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 每種形狀左右上下翻面都接近一半(bool big)
    {
        var rng = new Random(7);
        var worlds = Enumerable.Range(0, 1500).Select(s => FirstDraw(big ? rng.Next() : s)).ToList();
        foreach (var shape in Enum.GetValues<WorldShape>())
        {
            var some = worlds.Where(w => w.Shape == shape).ToList();
            Assert.InRange(some.Count(w => w.X) / (double)some.Count, 0.4, 0.6);
            Assert.InRange(some.Count(w => w.Y) / (double)some.Count, 0.4, 0.6);
        }
    }

    // 重抽時形狀不變，只有翻面重來
    [Fact]
    public void 做好的世界用的是抽到的形狀_翻面兩種都有()
    {
        Assert.All(Worlds, w => Assert.Equal(FirstDraw(w.Seed).Shape, w.World.Shape));
        Assert.Equal(2, Worlds.Select(w => w.World.Flipped.X).Distinct().Count());
        Assert.Equal(2, Worlds.Select(w => w.World.Flipped.Y).Distinct().Count());
    }

    [Fact]
    public void 世界邊緣都是海() => Assert.All(Worlds, w =>
        Assert.All(Geography.Cells.Where(p => p.x is 0 or ZoneManager.MapWidth - 1 || p.y is 0 or ZoneManager.MapHeight - 1), p => Assert.True(w.World.IsSea(p.x, p.y), $"種子 {w.Seed} 的 {p}")));

    // 四分之一個世界
    [Fact]
    public void 每個世界有一塊夠大的陸地()
    {
        for (var seed = 0; seed < 200; seed++)
            Assert.True(new Geography(seed).Landmasses()[0].Count >= 500, $"種子 {seed}");
    }

    [Fact]
    public void 河一格一格往低處流_流到海或湖或別條河()
    {
        Assert.All(Worlds, w => Assert.All(w.World.Rivers, r =>
        {
            var g = w.World;
            Assert.True(r.Cells.Count >= 4);
            var course = r.Cells.Append(r.Mouth).ToList();
            for (var i = 1; i < course.Count; i++)
            {
                var (from, to) = (course[i - 1], course[i]);
                Assert.True(g.IsLand(from.x, from.y) && g.IsRiver(from.x, from.y));
                Assert.Equal(1, Math.Abs(from.x - to.x) + Math.Abs(from.y - to.y));
                Assert.True(g.Height(to.x, to.y) < g.Height(from.x, from.y), $"種子 {w.Seed} 的河在 {from} 往高處流");
            }
            Assert.True(!g.IsLand(r.Mouth.x, r.Mouth.y) || g.IsRiver(r.Mouth.x, r.Mouth.y), $"種子 {w.Seed} 的河斷在 {r.Mouth}");
        }));
        Assert.True(Worlds.Select(w => w.World.Rivers.Count).Distinct().Count() > 3, "每局的河數量都差不多");
    }

    // 區裡的河會流進旁邊的河（RiverShape.Flows），並排的會整片接在一起
    [Fact]
    public void 相鄰的兩格河一定是上下游() => Assert.All(Worlds, w =>
    {
        var next = w.World.Rivers.SelectMany(r => r.Cells.Zip(r.Cells.Skip(1).Append(r.Mouth))).ToDictionary(p => p.First, p => p.Second);
        foreach (var at in next.Keys)
            Assert.All(Beside(at).Where(next.ContainsKey), n => Assert.True(next[at] == n || next[n] == at, $"種子 {w.Seed} 的 {at} 與 {n}"));
    });

    [Fact]
    public void 湖在陸地裡_不貼著海_大小有限()
    {
        Assert.All(Worlds, w => Assert.All(w.World.Lakes, lake =>
        {
            Assert.InRange(lake.Cells.Count, 2, 50);
            Assert.DoesNotContain(lake.Cells.SelectMany(Beside), n => w.World.IsSea(n.x, n.y));
        }));
    }

    // 出口在湖岸，比湖面低；有的湖收到的水不夠，沒有出口
    [Fact]
    public void 湖從最低的岸流出去_也有沒有出口的()
    {
        var lakes = Worlds.SelectMany(w => w.World.Lakes.Select(l => (g: w.World, l))).ToList();
        Assert.Contains(lakes, a => a.l.Outlet == null);
        var open = lakes.Where(a => a.l.Outlet != null).ToList();
        Assert.NotEmpty(open);
        Assert.All(open, a =>
        {
            var (g, at) = (a.g, a.l.Outlet!.Value);
            Assert.True(g.IsLand(at.x, at.y));
            Assert.Contains(at, a.l.Cells.SelectMany(Beside));
            Assert.All(a.l.Cells, p => Assert.True(g.Height(p.x, p.y) > g.Height(at.x, at.y)));
            Assert.All(a.l.Cells.SelectMany(Beside).Where(p => !g.IsLake(p.x, p.y)), p => Assert.True(g.Height(p.x, p.y) >= g.Height(at.x, at.y)));
        });
    }

    // 山迎著西風的那一邊雨多，翻過去就少
    [Fact]
    public void 山的西坡雨多_背風面雨少()
    {
        var ridges = Worlds.SelectMany(w => Geography.Cells.Where(p => p.x is > 3 and < ZoneManager.MapWidth - 4 && w.World.IsMountain(p.x, p.y)
            && Enumerable.Range(1, 3).All(i => w.World.IsLand(p.x - i, p.y) && w.World.IsLand(p.x + i, p.y))
            && !w.World.IsMountain(p.x - 3, p.y) && !w.World.IsMountain(p.x + 3, p.y)).Select(p => (w.World, p))).ToList();
        double Rain(int dx) => ridges.Average(r => r.World.Rain(r.p.x + dx, r.p.y));
        Assert.True(Rain(-1) > 1.5 * Rain(3), $"西坡 {Rain(-1):0.00}，背風面 {Rain(3):0.00}");
        Assert.True(Rain(-3) > 1.2 * Rain(3), $"山前 {Rain(-3):0.00}，背風面 {Rain(3):0.00}");
    }

    [Fact]
    public void 離水近的比較濕_山的東邊比較乾()
    {
        double Average(Func<Geography, (int x, int y), bool> of) =>
            Worlds.SelectMany(w => Geography.Cells.Where(p => w.World.IsLand(p.x, p.y) && of(w.World, p)).Select(p => w.World.Wetness(p.x, p.y))).Average();
        Assert.True(Average((g, p) => Beside(p).Any(n => !g.IsLand(n.x, n.y))) > Average((g, p) => Beside(p).All(n => g.IsLand(n.x, n.y))) + 0.05);
        static bool Low(Geography g, (int x, int y) p) => g.Height(p.x, p.y) < 0.2;
        Assert.True(Average((g, p) => Low(g, p) && g.IsMountain(p.x - 2, p.y)) < Average((g, p) => Low(g, p) && g.IsMountain(p.x + 2, p.y)) - 0.1);
    }
}
