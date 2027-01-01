using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// R22：聚落郊外放東西：田（照地形作物、屬於村子）、村民 0～4 個、大約六區一間房子；路與洞口走得到
public class OutskirtsTests : IClassFixture<OutskirtsTests.Shared>
{
    private readonly Shared shared;

    public OutskirtsTests(Shared shared) => this.shared = shared;

    // 幾個測試看同一批郊外，只生成一次，只讀不改；這一類跑完就放掉，不佔記憶體
    public sealed class Shared
    {
        public List<(ZoneManager zm, Settlement s, (int x, int y) p)> All { get; }

        public Shared()
        {
            TestData.Load();
            All = Sample(8);
        }
    }

    // 前幾個世界的郊外
    private List<(ZoneManager zm, Settlement s, (int x, int y) p)> Worlds(int count) => shared.All.Where(t => t.zm.WorldSeed <= count).ToList();

    private static List<(ZoneManager zm, Settlement s, (int x, int y) p)> Sample(int worlds)
    {
        var list = new List<(ZoneManager, Settlement, (int, int))>();
        foreach (var seed in Enumerable.Range(1, worlds))
        {
            var zm = new ZoneManager(seed);
            foreach (var v in zm.Villages.Skip(1).Take(10))
            {
                var s = zm.SettlementAt(v.x, v.y)!;
                foreach (var p in Enumerable.Range(-1, 3).SelectMany(dx => Enumerable.Range(-1, 3).Select(dy => (x: v.x + dx, y: v.y + dy))))
                    if (zm.SettlementAt(p.x, p.y) != null && zm.HomeOf(p.x, p.y) == null && zm.MarketHome(p.x, p.y) == null)
                        list.Add((zm, s, p));
            }
        }
        return list;
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 郊外田一到兩塊_用那個地形的作物_屬於村子且分散()
    {
        var zones = Worlds(4);
        Assert.NotEmpty(zones);
        var farmland = 0;
        var sizes = new List<(int w, int h)>();
        var (ripe, all) = (0, 0);
        foreach (var (zm, s, p) in zones)
        {
            var z = zm.GetZone(p.x, p.y, Zone.SurfaceZ);
            Assert.Equal(zm.TownName(p.x, p.y) + "郊外", z.Name);
            var plants = z.AllObjects().Where(o => o.Tags.ContainsKey("Field")).ToList();
            var wells = z.AllObjects().Where(o => o.Blueprint == "Well").ToList();
            if (plants.Count == 0) Assert.Empty(wells);
            else
            {
                var well = Assert.Single(wells);
                Assert.False(ZoneBuilder.IsRoad(z, well.X, well.Y));
                Assert.DoesNotContain(plants, o => o.X == well.X && o.Y == well.Y);
            }
            var land = zm.TerrainAt(p.x, p.y);
            var crops = Terrains.Tag(land, "Plant").Split(',', StringSplitOptions.RemoveEmptyEntries);
            if (crops.Length == 0) { Assert.Empty(plants); continue; }
            farmland++;
            (ripe, all) = (ripe + plants.Count(o => o.GetPart<Harvestable>()!.Ripe), all + plants.Count);
            var patches = plants.GroupBy(o => o.Tags["Field"]).ToList();
            Assert.InRange(patches.Count, 1, VillageOutskirts.MostFields);
            Assert.All(patches, g =>
            {
                Assert.Contains(g.First().Blueprint, crops);
                Assert.All(g, o =>
                {
                    Assert.Equal(Factions.OfVillage(s.Home.x, s.Home.y), o.Owner);
                    Assert.True(o.GetPart<Physics>()!.Takeable != true);
                });
                var xs = g.Select(o => o.X).ToList();
                var ys = g.Select(o => o.Y).ToList();
                sizes.Add((xs.Max() - xs.Min() + 1, ys.Max() - ys.Min() + 1));
                Assert.InRange(sizes[^1].w, VillageOutskirts.NarrowestField, VillageOutskirts.FieldWidth);
                Assert.InRange(sizes[^1].h, 2, VillageOutskirts.FieldHeight);
                // 不種在路上，也沒有跟野生的重疊
                Assert.All(g, o => Assert.False(ZoneBuilder.IsRoad(z, o.X, o.Y)));
                Assert.All(g, o => Assert.Single(z.ObjectsAt(o.X, o.Y), p => p.HasPart<Harvestable>()));
                Assert.Equal((xs.Max() - xs.Min() + 1) * (ys.Max() - ys.Min() + 1), g.Count());
            });
            // 兩塊田在不同的三分之一，不擠在同一邊
            var columns = patches.Select(g => g.Min(o => o.X) * 3 / Zone.Width).ToList();
            Assert.Equal(columns.Count, columns.Distinct().Count());
        }
        Assert.True(farmland > 0);
        // 一直有人在收：大約兩成是熟的
        Assert.InRange(ripe / (double)all, 0.17, 0.23);
        // R34：多半放得下 10×6
        Assert.Contains((VillageOutskirts.FieldWidth, VillageOutskirts.FieldHeight), sizes);
        Assert.True(sizes.Average(s => s.w * s.h) >= 30, $"平均 {sizes.Average(s => s.w * s.h):0} 格");
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 郊外村民零到四個_沒有商人與村長_都是村子的人()
    {
        var zones = Worlds(4);
        var seen = 0;
        foreach (var (zm, s, p) in zones)
        {
            var z = zm.GetZone(p.x, p.y, Zone.SurfaceZ);
            var folks = z.Creatures.Where(o => o.HasPart<Talker>()).ToList();
            Assert.InRange(folks.Count, 0, VillageOutskirts.MostVillagers);
            Assert.DoesNotContain(folks, o => o.Blueprint is "Merchant" or "VillageElder" or "Blacksmith" or "Apothecary" or "Butcher" or "Tanner" or "Carpenter");
            Assert.All(folks, o =>
            {
                Assert.Contains(o.Blueprint, new[] { "Villager", "Farmer", "Herbalist" });
                Assert.Equal(Factions.OfVillage(s.Home.x, s.Home.y), o.GetPart<Brain>()!.Faction);
                Assert.True(o.HasPart<Species>());
            });
            // 有田就有採那種田的人，一種一個；沒有田就沒有
            var jobs = z.AllObjects().Where(o => o.Tags.ContainsKey("Field")).Select(o => o.Blueprint == "ReedRootPlant" ? "Farmer" : "Herbalist").Distinct();
            Assert.Equal(jobs.OrderBy(j => j), folks.Where(o => o.Blueprint != "Villager").Select(o => o.Blueprint).OrderBy(j => j));
            seen += folks.Count;
        }
        Assert.True(seen > 0);
    }

    // R33：聚落那 9 區生成時沒有會攻擊人的生物；溫和的動物照舊
    [Fact]
    [Trait("Speed", "Slow")]
    public void 聚落九區都沒有敵人_溫和的動物還在()
    {
        var animals = 0;
        for (var seed = 1; seed <= 3; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages)
                for (var dx = -1; dx <= 1; dx++)
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        var z = g.World.GetZone(v.x + dx, v.y + dy, Zone.SurfaceZ);
                        Assert.DoesNotContain(z.Creatures, g.IsHostile);
                        if (g.World.HomeOf(z.WX, z.WY) == null) animals += z.Creatures.Count(o => !o.HasPart<Talker>() && o.Blueprint != "GroundBeetle");
                    }
        }
        Assert.True(animals > 0);
        Assert.True(GameState.StartsHostile("Wolf"));
        Assert.True(GameState.StartsHostile("Goblin"));
        Assert.False(GameState.StartsHostile("Deer"));
        Assert.False(GameState.StartsHostile("Villager"));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 郊外房子大約六區一間_門走得到_東西都是村子的()
    {
        var zones = Worlds(8);
        var houseZones = zones.Count(t => t.zm.GetZone(t.p.x, t.p.y, Zone.SurfaceZ).AllObjects().Any(o => o.Tags.ContainsKey("House")));
        Assert.InRange(houseZones, 1, zones.Count / 3 + 2);
        foreach (var z in zones.Select(t => t.zm.GetZone(t.p.x, t.p.y, Zone.SurfaceZ)).Where(z => z.AllObjects().Any(o => o.Tags.ContainsKey("House"))))
        {
            var objects = z.AllObjects().ToList();
            Assert.Equal(1, objects.Count(o => o.Tags.ContainsKey("House") && o.Blueprint == "Door"));
            Assert.Single(objects, o => o.Blueprint == "Bed");
            Assert.Single(objects, o => o.Blueprint == "Table");
            Assert.True(objects.Count(o => o.Tags.ContainsKey("House") && o.Blueprint == "HouseWall") >= 12);
            Assert.All(objects.Where(o => o.Tags.ContainsKey("House") && o.Blueprint is "HouseWall" or "Door" or "Bed" or "Table"), o => Assert.Equal(Factions.OfVillage((z.WX / 3 * 3 + 1), (z.WY / 3 * 3 + 1)), o.Owner));
            // R29：四個角與四邊的牆字接得起來
            var walls = objects.Where(o => o.Tags.ContainsKey("House") && o.Blueprint == "HouseWall").ToDictionary(o => (o.X, o.Y), o => o.GetPart<Render>()!.RenderString);
            var (left, right, top, bottom) = (walls.Keys.Min(p => p.X), walls.Keys.Max(p => p.X), walls.Keys.Min(p => p.Y), walls.Keys.Max(p => p.Y));
            Assert.Equal(("╔", "╗", "╚", "╝"), (walls[(left, top)], walls[(right, top)], walls[(left, bottom)], walls[(right, bottom)]));
            Assert.All(walls.Where(w => w.Key.X > left && w.Key.X < right), w => Assert.Equal("═", w.Value));
            Assert.All(walls.Where(w => w.Key.Y > top && w.Key.Y < bottom), w => Assert.Equal("║", w.Value));
            // 門外面那一格是空地，走得到
            var door = objects.Single(o => o.Tags.ContainsKey("House") && o.Blueprint == "Door");
            var outside = z.ObjectsAt(door.X, door.Y + 1);
            Assert.All(outside, o => Assert.True(o.HasTag("Floor")));
        }
    }
}

internal static class OutskirtTestTools
{
    // 郊外區的 Owner 是村子那一派（Zone.VillageFaction 由座標算）
    public static string HomeOrSelf(this Zone z) => Factions.OfVillage(z.WX, z.WY);
}
