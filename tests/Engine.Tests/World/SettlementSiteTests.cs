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
            // 蓋在隘口與渡口上的不管跟一般聚落隔多遠
            var usual = zm.Villages.Where(v => !zm.Strongholds.Built.Contains(v)).Select(v => (x: v.x / Side, y: v.y / Side)).ToList();
            Assert.All(usual, a => Assert.All(usual.Where(b => b != a), b => Assert.True(Math.Sqrt((a.x - b.x) * (a.x - b.x) + 2.25 * (a.y - b.y) * (a.y - b.y)) >= 3)));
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
    public void 要地與要塞蓋在隘口或渡口上_路接到正中央_總數不變()
    {
        var kinds = new HashSet<SettlementKind>();
        foreach (var zm in Worlds.Value)
        {
            var (built, p) = (zm.Strongholds.Built, zm.Passages);
            // 原本要放幾座：28 上下兩成，另加開局村
            Assert.Equal((int)Math.Round(28 * new Random(zm.ZoneSeed(0, 0, 0, 2)).Next(80, 121) / 100.0) + 1, zm.Villages.Count);
            Assert.Equal(zm.Villages.Count, zm.Villages.Distinct().Count());
            Assert.Equal(zm.Terrains.Home, (zm.Villages[0].x / Side, zm.Villages[0].y / Side));
            if (p.Spots.Count == 0) Assert.Empty(built);
            Assert.Equal(p.Spots.Count, built.Count + zm.Strongholds.Skipped.Count);
            foreach (var v in built)
            {
                var cell = (x: v.x / Side, y: v.y / Side);
                Assert.True(p.Passes.Contains(cell) || p.Fords.Contains(cell));
                Assert.True(zm.IsVillage(v.x, v.y) && zm.Roads.HasRoad(v.x, v.y) && zm.CanReach(v.x, v.y));
                Assert.All(built.Where(o => o != v), o => Assert.True(Math.Max(Math.Abs(o.x - v.x), Math.Abs(o.y - v.y)) >= Strongholds.Spacing * Side));
                var kind = zm.SettlementAt(v.x, v.y)!.Kind;
                Assert.True(kind is SettlementKind.Outpost or SettlementKind.Fortress);
                kinds.Add(kind);
            }
            var sizes = zm.Villages.Select(v => (At: v, zm.SettlementAt(v.x, v.y)!.Size)).ToLookup(s => s.Size, s => s.At);
            Assert.InRange(sizes[SettlementSize.Large].Count(), Settlements.FewestLarge, Settlements.MostLarge);
            Assert.Equal((int)Math.Round(zm.Villages.Count * Settlements.MediumPercent / 100.0), sizes[SettlementSize.Medium].Count());
            Assert.Equal(sizes[SettlementSize.Large].Count(), sizes[SettlementSize.Large].Select(v => zm.NationAt(v.x, v.y).Id).Distinct().Count());
        }
        Assert.Equal(2, kinds.Count);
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
                Assert.Equal(zm.TownName(v.x, v.y), zm.PlaceName(v.x, v.y));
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
                Assert.Equal(product, VillageTrades.ProductOf(zm, v.x, v.y, kind));
                Assert.Equal(trader, VillageTrades.TraderOf(kind));
                // 靠水的可能抽到捕魚，那時不賣這一種
                Assert.Equal(VillageTrades.LivelihoodOf(zm, v.x, v.y) == kind ? trader : "", VillageTrades.SellerOf(zm, v.x, v.y, product));
                Assert.True(GameObjectFactory.Has(product) && GameObjectFactory.Has(trader));
                seen.Add(land);
            }
        Assert.Contains("WorldTaiga", seen);
        Assert.Contains("WorldTundra", seen);
    }
}
