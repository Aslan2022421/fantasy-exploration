using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 地形（Terrains、data/blueprints/WorldTerrain*.xml）：分布、階級、每種地形的一區都走得通、生物與特產
public class TerrainTests
{
    public TerrainTests() => TestData.Load();

    [Fact]
    public void 蘆葦沼只有採得到的蘆葦_沼澤的叫香蒲()
    {
        Assert.Equal(("", "Reeds", "Reeds"), (Terrains.Tag("WorldReedMarsh", "Cover"), Terrains.Tag("WorldMarsh", "Cover"), Terrains.Tag("WorldRiver", "Cover")));
        Assert.Equal(("香蒲", "蘆葦"), (GameObjectFactory.Create("Reeds").Name, GameObjectFactory.Get("ReedRootPlant").Parts.First(p => p.Name == "Render").Attrs["DisplayName"]));
    }

    public static TheoryData<string> KindData => new(Kinds.Except(new[] { TerrainFeatures.DeepSea, TerrainFeatures.Shoal }).ToArray());

    private static readonly string[] Kinds =
    {
        "WorldGrassland", "WorldCanyon", "WorldMarsh", "WorldHills", "WorldDesert", "WorldJungle", "WorldMountains",
        "WorldReedMarsh", "WorldCraters", "WorldRiver", "WorldRuins", "WorldBananaGrove", "WorldFungalForest", "WorldDeepJungle", "WorldGreatLake", "WorldCoralReef", "WorldAncientCity", "WorldCrystalLand",
        "WorldTaiga", "WorldTundra", "WorldIceField", "WorldLake", "WorldSea", "WorldDeepSea", "WorldShoal",
    };

    // 每個世界都有的：第 1 階的四種、山地、河、海，與散布的小塊
    private static readonly string[] Always =
    {
        "WorldGrassland", "WorldCanyon", "WorldMarsh", "WorldReedMarsh", "WorldMountains", "WorldRiver", "WorldSea", "WorldDeepSea", "WorldCraters", "WorldRuins", "WorldAncientCity",
    };

    // 從好幾個世界找：不是每種地形每個世界都有
    private static List<Zone> ZonesOf(string land, int count) => Enumerable.Range(40, 20).Select(s => new ZoneManager(s)).SelectMany(world =>
        from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
        where world.TerrainAt(x, y) == land && world.SettlementAt(x, y) == null select (world, x, y)).Take(count).Select(p => p.world.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();

    [Fact]
    public void 開局村周圍是草原_同一個種子一樣_地形夠多種()
    {
        var seen = new HashSet<string>();
        for (var seed = 0; seed < 40; seed++)
        {
            var (land, again) = (new Terrains(seed), new Terrains(seed));
            var cells = Cells.Select(p => land.At(p.x, p.y)).ToList();
            Assert.Equal(cells, Cells.Select(p => again.At(p.x, p.y)));
            Assert.Equal(land.Home, again.Home);
            Assert.Equal(land.RiverSources, again.RiverSources);
            seen.UnionWith(cells);
            Assert.All(Always, k => Assert.True(cells.Contains(k), $"種子 {seed} 沒有 {k}"));
            var home = land.Home;
            Assert.All(Around(home).Append(home), p => Assert.Equal(Terrains.Start, land.At(p.x, p.y)));
            var zm = new ZoneManager(seed);
            Assert.Equal(zm.Terrains.Home, (zm.Villages[0].x / 3, zm.Villages[0].y / 3));
        }
        // 淺灘很少用得到：兩千格的世界裡，大多的島不是太小就是涉水過得去
        Assert.Subset(Kinds.ToHashSet(), seen);
        Assert.Superset(Kinds.Except(new[] { TerrainFeatures.Shoal }).ToHashSet(), seen);
    }

    [Fact]
    public void 圈照走過去的路程由近到遠_六圈每個世界都有()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var land = new Terrains(seed);
            var reached = Cells.Where(p => land.CanReach(p.x, p.y)).ToList();
            Assert.Equal(new[] { 1, 2, 4, 5, 6, 8 }, reached.Where(p => land.Land.IsLand(p.x, p.y)).Select(p => land.TierAt(p.x, p.y)).Distinct().Order());
            var order = reached.OrderBy(p => land.FarFrom(p.x, p.y)).Select(p => land.TierAt(p.x, p.y)).ToList();
            Assert.Equal(order.Order(), order);
            // 路程不會比直線短：隔著海灣要繞過去
            Assert.All(reached, p => Assert.True(land.FarFrom(p.x, p.y) >= Math.Sqrt(Math.Pow(p.x - land.Home.x, 2) + Math.Pow(1.5 * (p.y - land.Home.y), 2)) - 1e-9));
            Assert.Equal(1, land.TierAt(land.Home.x, land.Home.y));
        }
    }

    [Fact]
    public void 開局村在地勢低的陸地上_附近沒有山_散在世界各處()
    {
        // 小的與隨機的大種子都看：.NET 的 Random 拿到相差固定值的種子會連動
        var big = new Random(1);
        foreach (var seeds in new[] { Enumerable.Range(0, 200).ToList(), Enumerable.Range(0, 200).Select(_ => big.Next()).ToList() })
        {
            var homes = seeds.Select(s =>
            {
                var land = new Terrains(s);
                var home = land.Home;
                Assert.Contains(home, land.Land.Landmasses()[0]);
                Assert.All(Around(home), p => Assert.True(land.Land.IsLand(p.x, p.y) && !land.Land.IsMountain(p.x, p.y)));
                return home;
            }).ToList();
            Assert.All(homes, h => Assert.True(h.x is >= 6 and < 74 && h.y is >= 3 and < 22));
            for (var third = 0; third < 3; third++)
            {
                Assert.InRange(homes.Count(h => h.x * 3 / 80 == third), 40, 100);
                Assert.InRange(homes.Count(h => h.y * 3 / 25 == third), 15, 150);
            }
        }
    }

    [Fact]
    public void 地形照冷熱與圈查表_山是山地()
    {
        var table = new Dictionary<(int, Heat), string>
        {
            [(2, Heat.Cold)] = "WorldTaiga", [(2, Heat.Mild)] = "WorldHills", [(2, Heat.Hot)] = "WorldDesert",
            [(4, Heat.Cold)] = "WorldTundra", [(4, Heat.Mild)] = "WorldHills", [(4, Heat.Hot)] = "WorldJungle",
            [(5, Heat.Cold)] = "WorldTundra", [(5, Heat.Mild)] = "WorldFungalForest", [(5, Heat.Hot)] = "WorldBananaGrove",
            [(6, Heat.Cold)] = "WorldIceField", [(6, Heat.Mild)] = "WorldCrystalLand", [(6, Heat.Hot)] = "WorldDeepJungle",
            [(8, Heat.Cold)] = "WorldIceField", [(8, Heat.Mild)] = "WorldCrystalLand", [(8, Heat.Hot)] = "WorldCrystalLand",
        };
        var small = new[] { "WorldCraters", "WorldRuins", "WorldAncientCity" };
        for (var seed = 0; seed < 20; seed++)
        {
            var land = new Terrains(seed);
            foreach (var (x, y) in Cells.Where(p => land.Land.IsLand(p.x, p.y) && !land.Land.IsRiver(p.x, p.y) && !small.Contains(land.At(p.x, p.y))))
                if (land.Land.IsMountain(x, y)) Assert.Equal(Terrains.Mountains, land.At(x, y));
                else if (land.TierAt(x, y) > 1) Assert.Equal(table[(land.TierAt(x, y), land.HeatAt(x, y))], land.At(x, y));
                else Assert.Contains(land.At(x, y), new[] { "WorldGrassland", "WorldCanyon", "WorldMarsh", "WorldReedMarsh" });
            // 北邊比南邊冷
            double Warm(Func<int, bool> rows) => Cells.Where(p => rows(p.y)).Average(p => land.Warmth(p.x, p.y));
            Assert.True(Warm(y => y < 8) < Warm(y => y > 16), $"種子 {seed}");
        }
    }

    [Fact]
    public void 近的水住著岸邊的生物_遠的才是大湖與河那一套_礁在溫和或熱的海岸()
    {
        var (near, far) = (0, 0);
        for (var seed = 0; seed < 20; seed++)
        {
            var land = new Terrains(seed);
            foreach (var (x, y) in Cells.Where(p => TerrainFeatures.IsWater(land.At(p.x, p.y))))
            {
                var (kind, wild, tier) = (land.At(x, y), land.WildAt(x, y), land.TierAt(x, y));
                if (kind == TerrainFeatures.River) Assert.Equal(tier >= 4, wild == TerrainFeatures.River);
                else if (kind == TerrainFeatures.Reef) Assert.True(tier >= 5 && land.HeatAt(x, y) != Heat.Cold && Beside((x, y)).Any(n => land.Land.IsLand(n.x, n.y)));
                else if (TerrainFeatures.IsSea(kind)) Assert.Equal(tier >= 5, wild == TerrainFeatures.Lake);
                else Assert.Equal(kind == TerrainFeatures.Lake, wild == TerrainFeatures.Lake);
                if (TerrainFeatures.IsWater(wild)) far++;
                else near++;
            }
            // 散布的小塊走得到
            foreach (var kind in new[] { "WorldRuins", "WorldCraters", "WorldAncientCity" })
                Assert.True(Patches(land, kind).All(s => s.Count <= 6 && s.All(p => land.CanReach(p.x, p.y))), $"種子 {seed} 的 {kind}");
        }
        Assert.True(near > 100 && far > 100);
    }

    // 村莊、據點、遺跡、各國麻煩的那群怪物：任務、傳聞與找地點都從這些裡面挑
    [Fact]
    public void 要玩家去的地方都走得到_不在海裡()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var zm = new ZoneManager(seed);
            var sites = zm.Cards.Nations.Select(c => c.Site).OfType<(int x, int y)>().Select(p => ("麻煩", p.x, p.y));
            foreach (var (kind, x, y) in Landmarks.AllOf(zm).Select(s => (s.Kind, s.WX, s.WY)).Concat(sites))
                Assert.True(zm.CanReach(x, y) && zm.TerrainAt(x, y) is not (TerrainFeatures.Sea or TerrainFeatures.DeepSea or TerrainFeatures.Shoal), $"種子 {seed} 的 {kind} {x}.{y} 在 {zm.TerrainAt(x, y)}");
            Assert.Equal(Ruins.Count, zm.Ruins.All.Count);
        }
    }

    // 深海整區都是深水，連邊緣也是：沒有樓梯、沒有走得到的地方；淺灘整區都走得過去
    [Fact]
    public void 深海沒有落腳的地方_淺灘走得過去()
    {
        var zm = new ZoneManager(5);
        var deep = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where zm.TerrainAt(x, y) == TerrainFeatures.DeepSea select (x, y)).ToList();
        Assert.All(deep, p => Assert.False(zm.HasStairsDown(p.x, p.y, Zone.SurfaceZ) || zm.CanReach(p.x, p.y)));
        var zone = zm.GetZone(deep[0].x, deep[0].y, Zone.SurfaceZ);
        Assert.All(from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) select (x, y), p => Assert.True(zone.IsDeep(p.x, p.y)));
        Assert.All(zone.Creatures, o => Assert.True(o.Swims));

        var shoal = Enumerable.Range(0, 600).Select(s => new ZoneManager(s)).SelectMany(w => Cells.Where(p => w.Terrains.At(p.x, p.y) == TerrainFeatures.Shoal).Select(p => (w, p))).First();
        var over = shoal.w.GetZone(shoal.p.x * 3 + 1, shoal.p.y * 3 + 1, Zone.SurfaceZ);
        Assert.True(shoal.w.CanReach(shoal.p.x * 3, shoal.p.y * 3));
        Assert.DoesNotContain(over.AllObjects(), o => o.Blueprint == SurfaceShapes.Deep);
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
        Assert.Equal(Kinds.Length, looks.Distinct().Count());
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
            Assert.Equal(z.World!.SurfaceTierAt(z.WX, z.WY), z.Tier);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 地下越深生物越強()
    {
        var world = new ZoneManager(4);
        var (hx, hy) = (world.Villages[0].x - 3, world.Villages[0].y - 2);
        double Mean(int z) => Enumerable.Range(0, 20).SelectMany(i => world.GetZone(hx + i % 5, hy + i / 5, z).Creatures).Average(o => o.Stat(Stats.Level));
        double a = Mean(12), b = Mean(18), c = Mean(24), d = Mean(46);
        Assert.True(a < b && b < c && c < d, $"{a} {b} {c} {d}");
        Assert.Contains(Enumerable.Range(0, 20).SelectMany(i => world.GetZone(hx + i % 5, hy + i / 5, 46).Creatures), o => o.Blueprint == "Troll");
    }
}
