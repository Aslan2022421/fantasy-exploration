using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W7 洞穴形狀：出入口互通、同一種子一樣、三種形狀的空地比例、東西放在走得到的地方
public class CaveShapeTests
{
    public CaveShapeTests() => TestData.Load();

    // 兩百個區，不同的世界、位置與深度
    private static IEnumerable<(ZoneManager world, Zone zone)> Caves(int count)
    {
        var worlds = Enumerable.Range(1, 4).Select(s => new ZoneManager(s)).ToList();
        for (var i = 0; i < count; i++)
        {
            var world = worlds[i % worlds.Count];
            yield return (world, world.GetZone(i * 7 % ZoneManager.WorldWidth, i * 5 % ZoneManager.WorldHeight, 11 + i % 39));
        }
    }

    private static bool Solid(Zone z, int x, int y) => z.ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true);

    [Fact]
    [Trait("Speed", "Slow")]
    public void 兩百個區每個出入口互通_邊緣只有洞口是開的_東西都走得到()
    {
        foreach (var (world, z) in Caves(200))
        {
            var openings = world.CaveOpenings(z.WX, z.WY, z.Z);
            var reach = ZoneBuilder.Reachable(z, openings[0].x, openings[0].y);
            Assert.All(openings, o => Assert.True(reach[o.x, o.y], $"{z.Id} 的 {o} 不通"));
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                    if (x is 0 or Zone.Width - 1 || y is 0 or Zone.Height - 1) Assert.Equal(!openings.Contains((x, y)), Solid(z, x, y));
            Assert.All(z.AllObjects().Where(o => o.IsCreature || o.HasTag("Chest") || o.GetPart<Physics>()?.Takeable == true), o => Assert.True(reach[o.X, o.Y]));
            Assert.InRange(z.Creatures.Count, 1, 60);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 同一個種子結果一樣_兩種岩石混在一起()
    {
        static List<string> Dump(Zone z) => (from y in Enumerable.Range(0, Zone.Height) from x in Enumerable.Range(0, Zone.Width)
            select z.ObjectsAt(x, y).FirstOrDefault(o => o.HasTag("Wall"))?.Blueprint ?? "").ToList();
        var kinds = new List<int>();
        for (var i = 0; i < 12; i++)
        {
            var a = Dump(new ZoneManager(9).GetZone(20 + i, 30, 12));
            Assert.Equal(a, Dump(new ZoneManager(9).GetZone(20 + i, 30, 12)));
            // 礦岩長在岩石裡，不算岩石的種類
            kinds.Add(a.Distinct().Count(CaveShapes.Rocks.Contains));
        }
        Assert.All(kinds, k => Assert.InRange(k, 1, 2));
        Assert.Contains(2, kinds);
    }

    // 只看形狀本身，還沒挖通出入口
    [Theory]
    [InlineData("Shale", 0.05, 0.55)]
    [InlineData("Limestone", 0.10, 0.45)]
    [InlineData("Sandstone", 0.12, 0.40)]
    public void 三種形狀的空地比例(string rock, double low, double high)
    {
        var rng = new Random(7);
        var open = 0;
        const int runs = 300;
        for (var i = 0; i < runs; i++) open += CaveShapes.Shape(rock, rng).Cast<bool>().Count(solid => !solid);
        Assert.InRange(open / (double)(runs * Zone.Width * Zone.Height), low, high);
    }

    [Fact]
    public void 雜訊連續_範圍在正負一以內()
    {
        var n = new Noise(5);
        for (var i = 0; i < 5000; i++)
        {
            double x = i * 0.13, y = i * 0.07;
            Assert.InRange(n.At(x, y), -1, 1);
            Assert.InRange(Math.Abs(n.At(x, y) - n.At(x + 0.001, y)), 0, 0.02);
        }
    }
}
