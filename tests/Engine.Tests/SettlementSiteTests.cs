using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 聚落蓋在適合住人的地方、隘口與渡口、五種聚落、國界停在山與大河、冷地靠什麼維生
public class SettlementSiteTests
{
    private const int Side = ZoneManager.ZonesPerCell;

    public SettlementSiteTests() => TestData.Load();

    private static readonly Lazy<List<ZoneManager>> Worlds = new(() => Enumerable.Range(1, 40).Select(s => new ZoneManager(s)).ToList());

    private static IEnumerable<(int x, int y)> Cells(ZoneManager zm) => zm.Villages.Select(v => (v.x / Side, v.y / Side));

    [Fact]
    public void 聚落靠水的比隨便一格多很多_不擠在一起_都走得到()
    {
        static bool Wet(Geography g, (int x, int y) p) => g.IsRiver(p.x, p.y) || GameState.Neighbors(p.x, p.y).Any(n => (n.x == p.x || n.y == p.y) && (!g.IsLand(n.x, n.y) || g.IsRiver(n.x, n.y)));
        var (near, anywhere) = (0.0, 0.0);
        foreach (var zm in Worlds.Value)
        {
            var land = zm.Terrains.Land;
            var homes = Cells(zm).ToList();
            Assert.InRange(homes.Count, 23, 35);
            Assert.All(homes, p => Assert.True(land.IsLand(p.x, p.y) && zm.Terrains.CanReach(p.x, p.y)));
            Assert.All(homes, a => Assert.All(homes.Where(b => b != a), b => Assert.True(Math.Sqrt((a.x - b.x) * (a.x - b.x) + 2.25 * (a.y - b.y) * (a.y - b.y)) >= 3)));
            near += homes.Count(p => Wet(land, p)) / (double)homes.Count;
            var ground = Geography.Cells.Where(p => land.IsLand(p.x, p.y)).ToList();
            anywhere += ground.Count(p => Wet(land, p)) / (double)ground.Count;
        }
        Assert.True(near > anywhere * 1.5, $"{near} {anywhere}");
    }

    [Fact]
    public void 每個聚落都接得上路網的才有路_沒有斷頭路()
    {
        foreach (var zm in Worlds.Value.Take(15))
            for (var x = 0; x < ZoneManager.WorldWidth; x++)
                for (var y = 0; y < ZoneManager.WorldHeight; y++)
                {
                    var ways = Roads.Ways.Where(w => zm.Roads.At(x, y).HasFlag(w.Side)).ToList();
                    Assert.All(ways, w => Assert.True(zm.Roads.At(x + w.DX, y + w.DY).HasFlag(w.Back)));
                    if (ways.Count == 1) Assert.True(zm.IsVillage(x, y) || zm.Roads.Ends.Contains((x, y)));
                }
    }

    [Fact]
    public void 隘口兩側是山_渡口在大河上_都有路穿過去()
    {
        var (passes, fords) = (0, 0);
        foreach (var zm in Worlds.Value)
        {
            var land = zm.Terrains.Land;
            foreach (var (x, y) in zm.Passages.Passes)
            {
                passes++;
                Assert.False(land.IsMountain(x, y));
                Assert.True(GameState.Neighbors(x, y).Count(n => land.IsMountain(n.x, n.y)) >= 2);
                Assert.True(Roads.Ways.Count(w => zm.Roads.OnMap(x, y).HasFlag(w.Side)) >= 2);
            }
            foreach (var (x, y) in zm.Passages.Fords)
            {
                fords++;
                Assert.Equal(TerrainFeatures.River, zm.Terrains.At(x, y));
                Assert.True(land.IsBigRiver(x, y));
                Assert.Contains(Roads.Ways, w => zm.Roads.OnMap(x, y).HasFlag(w.Side) && !land.IsRiver(x + w.DX, y + w.DY));
            }
        }
        Assert.True(passes > 0 && fords > 0);
    }

    [Fact]
    public void 種類照大小與守不守著要地()
    {
        var seen = new HashSet<string>();
        foreach (var zm in Worlds.Value)
            foreach (var v in zm.Villages)
            {
                var s = zm.SettlementAt(v.x, v.y)!;
                Assert.Equal(zm.Passages.GuardedFrom(v.x / Side, v.y / Side) && v != zm.Villages[0], s.Guards && v != zm.Villages[0]);
                Assert.Equal((s.Size, s.Guards) switch
                {
                    (SettlementSize.Small, _) => "村莊", (SettlementSize.Medium, false) => "城鎮", (SettlementSize.Medium, true) => "要地", (_, false) => "城堡", _ => "要塞",
                }, s.KindName);
                Assert.Equal(s.KindName, zm.PlaceName(v.x, v.y));
                Assert.Equal(s.KindName == "村莊" ? "村子" : s.KindName, zm.SpokenKind(v.x, v.y));
                seen.Add(s.KindName);
            }
        Assert.Equal(5, seen.Count);
    }

    [Fact]
    public void 國界多半停在山與大河_比隨便劃的多很多()
    {
        var (border, held, pairs, heldAnywhere) = (0, 0, 0, 0);
        foreach (var zm in Worlds.Value)
        {
            var land = zm.Terrains.Land;
            bool Holds((int x, int y) p) => land.IsMountain(p.x, p.y) || land.IsBigRiver(p.x, p.y);
            foreach (var a in Geography.Cells.Where(p => land.IsLand(p.x, p.y)))
                foreach (var b in new[] { (x: a.x + 1, a.y), (a.x, y: a.y + 1) }.Where(b => b.x < ZoneManager.MapWidth && b.y < ZoneManager.MapHeight && land.IsLand(b.x, b.y)))
                {
                    var holds = Holds(a) || Holds(b);
                    pairs++;
                    if (holds) heldAnywhere++;
                    if (zm.Nations.At(a.x, a.y) == zm.Nations.At(b.x, b.y)) continue;
                    border++;
                    if (holds) held++;
                }
        }
        Assert.True((double)held / border > 1.6 * heldAnywhere / pairs, $"{held}/{border} {heldAnywhere}/{pairs}");
    }

    [Fact]
    public void 針葉林靠木材_凍原與冰原靠毛皮()
    {
        var seen = new HashSet<string>();
        foreach (var zm in Worlds.Value)
            foreach (var v in zm.Villages)
            {
                var land = zm.TerrainAt(v.x, v.y);
                if (land is not ("WorldTaiga" or "WorldTundra" or "WorldIceField")) continue;
                var (kind, product, trader) = land == "WorldTaiga" ? ("伐木", "SpruceWood", "Carpenter") : ("打獵", "WinterWolfPelt", "Tanner");
                Assert.Equal(kind, VillageTrades.Livelihoods(zm, v.x, v.y)[0]);
                Assert.Equal(product, VillageTrades.ProductsOf(zm, v.x, v.y)[0]);
                Assert.Equal(trader, VillageTrades.SellerOf(zm, v.x, v.y, product));
                Assert.True(GameObjectFactory.Has(product) && GameObjectFactory.Has(trader));
                seen.Add(land);
            }
        Assert.Contains("WorldTaiga", seen);
        Assert.Contains("WorldTundra", seen);
    }
}
