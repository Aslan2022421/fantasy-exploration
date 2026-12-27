using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 地形（Terrains、data/blueprints/WorldTerrain*.xml）：分布、階級、每種地形的一區都走得通、生物與特產
public class TerrainTests
{
    public TerrainTests() => TestData.Load();

    public static TheoryData<string> KindData => new(Kinds);

    private static readonly string[] Kinds =
    {
        "WorldGrassland", "WorldCanyon", "WorldMarsh", "WorldHills", "WorldDesert", "WorldJungle", "WorldMountains",
        "WorldReedMarsh", "WorldCraters", "WorldRiver", "WorldRuins", "WorldBananaGrove", "WorldFungalForest", "WorldDeepJungle", "WorldGreatLake", "WorldCoralReef", "WorldAncientCity", "WorldCrystalLand",
    };

    private static List<Zone> ZonesOf(string land, int count)
    {
        var world = new ZoneManager(11);
        return (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where world.TerrainAt(x, y) == land && !world.IsVillage(x, y) select (x, y)).Take(count).Select(p => world.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();
    }

    [Fact]
    public void 每種地形每個世界至少六格_開局村周圍是草原_同一個種子一樣()
    {
        for (var seed = 0; seed < 12; seed++)
        {
            var (land, again) = (new Terrains(seed), new Terrains(seed));
            var cells = Cells.Select(p => land.At(p.x, p.y)).ToList();
            Assert.Equal(cells, Cells.Select(p => again.At(p.x, p.y)));
            Assert.Equal(Kinds.Length, cells.Distinct().Count());
            Assert.All(Kinds, k => Assert.True(cells.Count(c => c == k) >= 6, $"種子 {seed} 的 {k} 只有 {cells.Count(c => c == k)} 格"));
            var village = new ZoneManager(seed).Villages[0];
            Assert.Equal((40, 12), (village.x / 3, village.y / 3));
            Assert.All(Around((40, 12)).Append((x: 40, y: 12)), p => Assert.Equal(Terrains.Start, land.At(p.Item1, p.Item2)));
        }
    }

    [Fact]
    public void 階級由開局村往外變高_河流到湖或地圖邊_礁在湖邊_湖是一片()
    {
        for (var seed = 0; seed < 12; seed++)
        {
            var land = new Terrains(seed);
            double Far(int tier) => Cells.Where(p => Terrains.Number(land.At(p.x, p.y), "Tier") == tier && land.At(p.x, p.y) != "WorldRiver")
                .Average(p => Math.Sqrt(Math.Pow((p.x - 40) / 40.0, 2) + Math.Pow((p.y - 12) / 12.0, 2)));
            Assert.True(Far(1) < Far(2) && Far(2) < Far(4) && Far(4) < Far(5) && Far(5) < Far(6) && Far(6) < Far(8), $"種子 {seed}");

            Assert.Single(Patches(land, "WorldGreatLake"));
            var rivers = Patches(land, "WorldRiver");
            Assert.True(rivers.Count >= 2, $"種子 {seed} 只有 {rivers.Count} 條河");
            Assert.All(rivers, r =>
            {
                Assert.True(r.Count >= 6, $"種子 {seed} 有一條河只有 {r.Count} 格");
                Assert.Contains(r, p => p.x is 0 or 79 || p.y is 0 or 24 || Beside(p).Any(n => land.At(n.x, n.y) == "WorldGreatLake"));
            });
            Assert.All(Cells.Where(p => land.At(p.x, p.y) == "WorldCoralReef"), p => Assert.Contains(Around(p), n => land.At(n.x, n.y) == "WorldGreatLake"));
            // 散布的小塊
            foreach (var kind in new[] { "WorldRuins", "WorldCraters", "WorldAncientCity" })
                Assert.True(Patches(land, kind) is { Count: >= 3 } small && small.All(s => s.Count <= 6), $"種子 {seed} 的 {kind}");
        }
    }

    private static IEnumerable<(int x, int y)> Cells => from x in Enumerable.Range(0, ZoneManager.MapWidth) from y in Enumerable.Range(0, ZoneManager.MapHeight) select (x, y);

    private static IEnumerable<(int x, int y)> Around((int x, int y) p) =>
        from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 } where (dx, dy) != (0, 0) && Zone.Inside(p.x + dx, p.y + dy) select (p.x + dx, p.y + dy);

    private static IEnumerable<(int x, int y)> Beside((int x, int y) p) => Around(p).Where(n => n.x == p.x || n.y == p.y);

    // 上下左右連在一起的同一種地形算一塊
    private static List<List<(int x, int y)>> Patches(Terrains land, string kind)
    {
        var left = Cells.Where(p => land.At(p.x, p.y) == kind).ToHashSet();
        var patches = new List<List<(int x, int y)>>();
        while (left.Count > 0)
        {
            var patch = new List<(int x, int y)> { left.First() };
            left.Remove(patch[0]);
            for (var i = 0; i < patch.Count; i++)
                foreach (var n in Beside(patch[i]).Where(left.Remove).ToList()) patch.Add(n);
            patches.Add(patch);
        }
        return patches;
    }

    [Fact]
    public void 世界地圖上每種地形的字加顏色都不一樣_去過變亮也不會撞()
    {
        var looks = Kinds.Select(k => GameObjectFactory.Get(k).Parts.First(p => p.Name == "Render").Attrs)
            .Select(r => (r["RenderString"], Color: Enum.Parse<DfColor>(r["Color"]))).ToList();
        Assert.Equal(18, looks.Distinct().Count());
        // 去過的格子亮一階，所以本來只能用暗的
        Assert.All(looks, l => Assert.InRange((int)l.Color, 1, 7));
    }

    [Theory]
    [MemberData(nameof(KindData))]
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
            if (Terrains.Tag(land, "Special") is { Length: > 0 } special) Assert.Contains(z.AllObjects(), o => o.Blueprint == special);
            Assert.Equal(Terrains.Number(land, "Tier"), z.Tier);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 地下越深生物越強()
    {
        var world = new ZoneManager(4);
        double Mean(int z) => Enumerable.Range(0, 20).SelectMany(i => world.GetZone(118 + i % 5, 35 + i / 5, z).Creatures).Average(o => o.Stat(Stats.Level));
        double a = Mean(12), b = Mean(18), c = Mean(24), d = Mean(46);
        Assert.True(a < b && b < c && c < d, $"{a} {b} {c} {d}");
        Assert.Contains(Enumerable.Range(0, 20).SelectMany(i => world.GetZone(118 + i % 5, 35 + i / 5, 46).Creatures), o => o.Blueprint == "Troll");
    }
}
