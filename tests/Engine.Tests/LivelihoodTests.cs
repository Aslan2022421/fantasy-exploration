using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// R23：小聚落照維生方式放商人；草原只抽種藥草（靠水加捕魚）；四種地形不放聚落
public class LivelihoodTests
{
    public LivelihoodTests() => TestData.Load();

    [Fact]
    public void 廢墟蘑菇林古城水晶地不放聚落_總數照舊()
    {
        string[] banned = { "WorldRuins", "WorldFungalForest", "WorldAncientCity", "WorldCrystalLand" };
        foreach (var seed in Enumerable.Range(1, 20))
        {
            var zm = new ZoneManager(seed);
            Assert.InRange(zm.Villages.Count, 23, 35);
            Assert.All(zm.Villages.Skip(1), v => Assert.DoesNotContain(zm.TerrainAt(v.x, v.y), banned));
        }
    }

    [Fact]
    public void 維生方式對應地形_草原只有種藥草_靠水加捕魚()
    {
        var sawGrass = 0;
        foreach (var seed in Enumerable.Range(1, 12))
        {
            var zm = new ZoneManager(seed);
            foreach (var v in zm.Villages)
            {
                var land = zm.TerrainAt(v.x, v.y);
                var kinds = VillageTrades.Livelihoods(zm, v.x, v.y);
                if (land is "WorldRuins" or "WorldFungalForest" or "WorldAncientCity" or "WorldCrystalLand") Assert.Empty(kinds);
                if (land == "WorldGrassland")
                {
                    sawGrass++;
                    Assert.Contains("種藥草", kinds);
                    Assert.DoesNotContain("種麥", kinds);
                    if (kinds.Count == 1) Assert.Single(kinds);
                    else Assert.Equal(2, kinds.Count);
                    if (kinds.Count == 2) Assert.Contains("捕魚", kinds);
                }
                if (land is TerrainFeatures.River or TerrainFeatures.Lake or TerrainFeatures.Reef)
                {
                    Assert.Equal(new[] { "捕魚" }, kinds.ToArray());
                    sawGrass++;
                }
                foreach (var k in kinds) Assert.NotEqual("種麥", k);
            }
        }
        Assert.True(sawGrass > 0);
    }

    [Fact]
    public void 小聚落中心有對應維生方式的商人()
    {
        var checkedSome = 0;
        foreach (var seed in Enumerable.Range(1, 3))
        {
            var zm = new ZoneManager(seed);
            foreach (var v in zm.Villages.Take(12))
            {
                var s = zm.SettlementAt(v.x, v.y)!;
                if (s.Size != SettlementSize.Small) continue;
                var expected = VillageTrades.LivelihoodTrader(zm, v.x, v.y);
                if (expected == null) continue;
                var z = zm.GetZone(v.x, v.y, Zone.SurfaceZ);
                Assert.Contains(z.Creatures, o => o.Blueprint == expected);
                checkedSome++;
            }
        }
        Assert.True(checkedSome > 0);
    }

    [Fact]
    public void 菜販賣現有的蘆葦根()
    {
        var grocer = GameObjectFactory.Create("Greengrocer", new Random(1), 1);
        Assert.Equal("蘆葦根", VillageTrades.SellsOf(grocer));
        Assert.NotNull(grocer.GetPart<Restocker>());
        Assert.Equal("Veg Wares", grocer.GetPart<Restocker>()!.Table);
        var stock = Populations.Create("Veg Wares", 1, new Random(2)).Select(o => o.Blueprint).ToList();
        Assert.Contains("ReedRoot", stock);
        Assert.All(stock, b => Assert.True(GameObjectFactory.Has(b), b));
    }
}
