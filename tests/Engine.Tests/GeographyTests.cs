using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 世界本來的樣子（Geography）：海陸、山脈、湖、河、乾濕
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
    public void 河從山上一格一格往低處流_流到海或湖或別條河()
    {
        Assert.All(Worlds, w => Assert.All(w.World.Rivers, r =>
        {
            var g = w.World;
            Assert.True(g.IsMountain(r.Cells[0].x, r.Cells[0].y), $"種子 {w.Seed} 的河 {r.Cells[0]} 不是從山上流下來");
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
        Assert.All(Worlds, w => Assert.All(w.World.Lakes(), lake =>
        {
            Assert.InRange(lake.Count, 2, 50);
            Assert.DoesNotContain(lake.SelectMany(Beside), n => w.World.IsSea(n.x, n.y));
        }));
        Assert.Contains(Worlds, w => w.World.Lakes().Count > 0);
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
