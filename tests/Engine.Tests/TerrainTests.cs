using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 地形（Terrains、data/blueprints/WorldTerrain.xml）：分布、階級、每種地形的一區都走得通、生物與特產
public class TerrainTests
{
    public TerrainTests() => TestData.Load();

    public static TheoryData<string> Kinds => new("WorldGrassland", "WorldCanyon", "WorldMarsh", "WorldHills", "WorldDesert", "WorldJungle", "WorldMountains");

    private static List<Zone> ZonesOf(string land, int count)
    {
        var world = new ZoneManager(11);
        return (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where world.TerrainAt(x, y) == land && !world.IsVillage(x, y) select (x, y)).Take(count).Select(p => world.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();
    }

    [Fact]
    public void 每種地形每個世界都有_開局是草原_同一個種子一樣()
    {
        for (var seed = 0; seed < 12; seed++)
        {
            var world = new ZoneManager(seed);
            var cells = (from x in Enumerable.Range(0, ZoneManager.MapWidth) from y in Enumerable.Range(0, ZoneManager.MapHeight) select world.TerrainAt(x * 3, y * 3)).ToList();
            Assert.Equal(7, cells.Distinct().Count());
            Assert.All(cells.Distinct().Append("WorldJungle").Append("WorldDesert"), k => Assert.True(cells.Count(c => c == k) >= 10, $"種子 {seed} 的 {k} 只有 {cells.Count(c => c == k)} 格"));
            Assert.Equal(Terrains.Start, world.TerrainAt(world.Villages[0].x, world.Villages[0].y));
            Assert.Equal(cells[777], new ZoneManager(seed).TerrainAt(777 / ZoneManager.MapHeight * 3, 777 % ZoneManager.MapHeight * 3));
        }
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void 每一區邊緣走得通_沒有困住人的空洞_特產都在(string land)
    {
        var zones = ZonesOf(land, 12);
        Assert.Equal(12, zones.Count);
        foreach (var z in zones)
        {
            bool Solid(int x, int y) => z.ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true);
            var open = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where !Solid(x, y) select (x, y)).ToList();
            var reach = ZoneBuilder.Reachable(z, open[0].x, open[0].y);
            Assert.All(open, p => Assert.True(reach[p.x, p.y], $"{z.Id} 的 {p} 走不到"));
            Assert.Contains(open, p => p.x == 0);
            Assert.Contains(open, p => p.x == Zone.Width - 1);
            Assert.Contains(open, p => p.y == 0);
            Assert.Contains(open, p => p.y == Zone.Height - 1);
            Assert.Contains(z.AllObjects(), o => o.Blueprint == Terrains.Tag(land, "Special"));
            Assert.Equal(Terrains.Number(land, "Tier"), z.Tier);
        }
    }

    [Fact]
    public void 地下越深生物越強()
    {
        var world = new ZoneManager(4);
        double Mean(int z) => Enumerable.Range(0, 20).SelectMany(i => world.GetZone(118 + i % 5, 35 + i / 5, z).Creatures).Average(o => o.Stat(Stats.Level));
        double a = Mean(12), b = Mean(18), c = Mean(24), d = Mean(46);
        Assert.True(a < b && b < c && c < d, $"{a} {b} {c} {d}");
        Assert.Contains(Enumerable.Range(0, 20).SelectMany(i => world.GetZone(118 + i % 5, 35 + i / 5, 46).Creatures), o => o.Blueprint == "Troll");
    }
}
