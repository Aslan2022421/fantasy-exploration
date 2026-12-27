using System.Reflection;
using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 聚落分大中小：各幾個、占哪幾區、郊外沒有據點與遺跡、多出來的區是誰的、去過哪一區都算去過、舊存檔（Settlements、ZoneManager.Settlements）
public class SettlementTests
{
    public SettlementTests() => TestData.Load();

    private static readonly Lazy<List<ZoneManager>> Worlds = new(() => Enumerable.Range(1, 30).Select(s => new ZoneManager(s)).ToList());

    private static List<Settlement> AllOf(ZoneManager zm) => zm.Villages.Select(v => zm.SettlementAt(v.x, v.y)!).ToList();
    private static IEnumerable<(int x, int y)> Cell((int x, int y) v) => from x in Enumerable.Range(v.x - 1, 3) from y in Enumerable.Range(v.y - 1, 3) select (x, y);
    private static Settlement First(ZoneManager zm, SettlementSize size) => AllOf(zm).First(s => s.Size == size);
    private static Zone Surface(ZoneManager zm, (int x, int y) p) => zm.GetZone(p.x, p.y, Zone.SurfaceZ);
    private static string Look(Zone z) => string.Join("|", z.AllObjects().Select(o => $"{o.X},{o.Y},{o.Blueprint},{o.GetPart<Render>()?.DisplayName}").Order(StringComparer.Ordinal));

    [Fact]
    public void 大的三到四個各在不同的國家_中的占一成五_開局村是小的()
    {
        foreach (var zm in Worlds.Value)
        {
            var all = AllOf(zm);
            var large = all.Where(s => s.Size == SettlementSize.Large).ToList();
            Assert.InRange(large.Count, 3, 4);
            Assert.Equal(large.Count, large.Select(s => zm.NationAt(s.Home.x, s.Home.y).Id).Distinct().Count());
            Assert.Equal((int)Math.Round(all.Count * 0.15), all.Count(s => s.Size == SettlementSize.Medium));
            Assert.Equal(SettlementSize.Small, all[0].Size);
            // R28：開局村只有中心那一區有建築
            Assert.Equal(zm.Villages[0], Assert.Single(all[0].Zones));
        }
        Assert.Equal(2, Worlds.Value.Select(zm => AllOf(zm).Count(s => s.Size == SettlementSize.Large)).Distinct().Count());
    }

    // R21：有建築的區數小 1～2、中 2～4、大 4～9；從中心往上下左右接，不斜接；市集中 1 區、大 1～2 區，占在非中心的建築區裡
    [Fact]
    public void 有建築的區數照大小_從中心上下左右接_市集在裡面()
    {
        var all = Worlds.Value.SelectMany(AllOf).ToList();
        foreach (var s in all)
        {
            Assert.Equal(s.Home, s.Zones[0]);
            Assert.Equal(s.Zones.Count, s.Zones.Distinct().Count());
            Assert.InRange(s.Zones.Count, s.Size switch { SettlementSize.Small => 1, SettlementSize.Medium => 2, _ => 4 },
                s.Size switch { SettlementSize.Small => 2, SettlementSize.Medium => 4, _ => 9 });
            Assert.All(s.Zones, z => Assert.InRange(Math.Max(Math.Abs(z.x - s.Home.x), Math.Abs(z.y - s.Home.y)), 0, 1));
            // 每一區除了中心以外都跟另一區共邊（不靠斜角接），而且從中心一共邊的路線走得到
            Assert.All(s.Zones.Skip(1), z => Assert.Contains(Roads.Ways, w => s.Zones.Contains((z.x + w.DX, z.y + w.DY))));
            var seen = new HashSet<(int x, int y)> { s.Home };
            var queue = new Queue<(int x, int y)>(seen);
            while (queue.TryDequeue(out var at))
                foreach (var w in Roads.Ways)
                    if (s.Zones.Contains((at.x + w.DX, at.y + w.DY)) && seen.Add((at.x + w.DX, at.y + w.DY))) queue.Enqueue((at.x + w.DX, at.y + w.DY));
            Assert.Equal(s.Zones.Count, seen.Count);
            // 市集
            Assert.Equal(s.Markets.Count, s.Markets.Distinct().Count());
            if (s.Size == SettlementSize.Small) Assert.Empty(s.Markets);
            else
            {
                Assert.InRange(s.Markets.Count, 1, s.Size == SettlementSize.Medium ? 1 : 2);
                Assert.All(s.Markets, m => Assert.Contains(m, s.Zones.Skip(1)));
                Assert.Equal(s.Markets.Count, s.Markets.Count(m => zm_MarketHome(s, m)));
            }
        }
        bool zm_MarketHome(Settlement s, (int x, int y) m) => m != s.Home;
        // 各種大小的區數、大小市集的區數都出現過
        Assert.Contains(all, s => s.Size == SettlementSize.Small && s.Zones.Count == 2);
        Assert.Contains(all, s => s.Size == SettlementSize.Medium && s.Zones.Count is 2 or 3 or 4);
        Assert.Contains(all, s => s.Size == SettlementSize.Large && s.Zones.Count >= 4);
        Assert.Contains(all, s => s.Size == SettlementSize.Large && s.Markets.Count == 2);
        Assert.Contains(all, s => s.Size == SettlementSize.Large && s.Zones.Count == 9);
    }

    // R21：9 區都有建築的大聚落沒有郊外、沒有洞口、沒有往下的樓梯
    [Fact]
    public void 九區都有建築時沒有郊外也沒有洞口()
    {
        ZoneManager? found = null;
        Settlement? full = null;
        foreach (var zm in Worlds.Value)
            if (AllOf(zm).FirstOrDefault(s => s.Zones.Count == 9) is { } s) { found = zm; full = s; break; }
        Assert.NotNull(found);
        var home = full!.Home;
        Assert.All(Cell(home), p => Assert.Contains(p, full.Zones));
        Assert.Null(found!.VillageCave(home.x, home.y));
        foreach (var (x, y) in Cell(home))
        {
            var name = found.PlaceName(x, y);
            Assert.NotEqual(ZoneManager.OutskirtsName, name);
            Assert.True(name is ZoneManager.VillageName or ZoneManager.MarketName, name);
            Assert.False(found.HasStairsDown(x, y, Zone.SurfaceZ));
            if (full.Markets.Contains((x, y))) Assert.Equal(home, found.MarketHome(x, y));
            else Assert.True(found.HasHouses(x, y));
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 郊外沒有據點與遺跡_國家的麻煩也不在裡面_洞口在郊外()
    {
        foreach (var zm in Worlds.Value.Take(12))
        {
            Assert.All(zm.Lairs.All, l => Assert.Null(zm.SettlementAt(l.WX, l.WY)));
            Assert.All(zm.Ruins.All, r => Assert.Null(zm.SettlementAt(r.WX, r.WY)));
            Assert.All(zm.Cards!.Nations.Where(c => c.Site != null), c => Assert.Null(zm.SettlementAt(c.Site!.Value.x, c.Site.Value.y)));
        }
        foreach (var zm in Worlds.Value.Take(3))
            foreach (var s in AllOf(zm))
            {
                var cave = zm.VillageCave(s.Home.x, s.Home.y);
                if (s.Zones.Count == 9) Assert.Null(cave);
                else
                {
                    Assert.NotNull(cave);
                    Assert.Same(s, zm.SettlementAt(cave!.Value.x, cave.Value.y));
                }
                foreach (var (x, y) in Cell(s.Home))
                {
                    var built = s.Zones.Contains((x, y));
                    Assert.Equal(built ? s.Home : null, zm.HomeOf(x, y));
                    if (built) Assert.False(zm.HasStairsDown(x, y, Zone.SurfaceZ));
                    Assert.Equal(!built ? ZoneManager.OutskirtsName : s.Markets.Contains((x, y)) ? ZoneManager.MarketName : ZoneManager.VillageName, zm.PlaceName(x, y));
                }
            }
        Assert.Null(Worlds.Value[0].SettlementAt(-1, -1));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 大聚落多出來的區有房子與村民_都是同一個聚落的_村長與開店的只在中心()
    {
        string[] onlyCenter = { "VillageElder", "Merchant", "Blacksmith", "Apothecary", "Butcher", "Tanner", "Carpenter", "Chest" };
        for (var seed = 1; seed <= 3; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var s in AllOf(zm).Where(s => s.Size == SettlementSize.Large))
            {
                Assert.Single(Surface(zm, s.Home).AllObjects(), o => o.Blueprint == "VillageElder");
                Assert.Single(Surface(zm, s.Home).AllObjects(), o => o.Blueprint == "Chest");
                var more = s.Zones.Skip(1).Where(z => !s.Markets.Contains(z)).ToList();
                Assert.NotEmpty(more);
                Assert.Equal(s.Zones.Count - 1 - s.Markets.Count, more.Count);
                foreach (var zone in more.Select(p => Surface(zm, p)))
                {
                    Assert.True(zm.HasHouses(zone.WX, zone.WY));
                    Assert.InRange(VillageBuilder.Rooms(zone, elders: true).Count, VillagePlan.FewestHouses, VillagePlan.MostHouses);
                    Assert.DoesNotContain(zone.AllObjects(), o => onlyCenter.Contains(o.Blueprint));
                    Assert.DoesNotContain(zone.AllObjects(), o => o.Blueprint == "Well");
                    Assert.InRange(zone.Creatures.Count(o => o.Blueprint == "Villager"), VillageBuilder.FewestFolk, VillageBuilder.MostFolk);
                    Assert.All(zone.Creatures.Where(o => o.HasPart<Talker>()), o =>
                    {
                        Assert.Equal(Factions.OfVillage(s.Home.x, s.Home.y), o.GetPart<Brain>()!.Faction);
                        Assert.True(o.HasPart<Species>());
                        Assert.NotEmpty(o.GetPart<Inventory>()!.Objects);
                    });
                    Assert.All(zone.AllObjects().Where(o => o.Blueprint is "Bed" or "TorchSconce" or "HouseWall"), o => Assert.Equal(Factions.OfVillage(s.Home.x, s.Home.y), o.Owner));
                }
            }
        }
    }

    [Fact]
    public void 同一個種子每次一樣_先去哪一區都一樣()
    {
        var (a, b) = (new ZoneManager(2), new ZoneManager(2));
        var s = First(a, SettlementSize.Large);
        foreach (var p in s.Zones) Surface(a, p);
        foreach (var p in s.Zones.Reverse()) Assert.Equal(Look(Surface(a, p)), Look(Surface(b, p)));
    }

    [Fact]
    public void 只去過其中一區也算去過那個聚落_問別的村子不會講到自己()
    {
        var g = new GameState(2);
        var s = First(g.World, SettlementSize.Large);
        var more = s.Zones.Skip(1).First(z => z != s.Market);
        Assert.False(g.KnowsVillage(s.Home.x, s.Home.y));
        g.GoTo(more.x, more.y);
        Assert.False(g.VisitedZone(s.Home.x, s.Home.y));
        Assert.True(g.KnowsVillage(s.Home.x, s.Home.y));
        Assert.True(g.KnownPlaces().Single(p => p.Category == "村莊" && (p.WX, p.WY) == s.Home).Been);
        g.RefreshWorldMap();
        var look = g.World.WorldMap.ObjectsAt(s.Home.x / 3, s.Home.y / 3).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!;
        Assert.Equal(("=", DfColor.Yellow), (look.RenderString, look.Color));
        Assert.NotEqual(s.Home, g.UnheardVillage);
    }

    [Fact]
    public void 麻煩與替村長做的事_在多出來的區說的跟中心一樣()
    {
        var (seed, s) = Enumerable.Range(1, 60).SelectMany(n =>
        {
            var zm = new ZoneManager(n);
            return AllOf(zm).Where(s => s.Size == SettlementSize.Large && zm.Cards!.Village(s.Home.x, s.Home.y)!.Nation.Village == s.Home).Select(s => (n, s));
        }).First();
        var g = new GameState(seed);
        TestData.NeverThirsty(g);
        g.GoTo(s.Home.x, s.Home.y);
        var trouble = g.TroubleHere;
        Assert.NotNull(trouble);
        var more = s.Zones.Skip(1).First(z => z != s.Market);
        g.GoTo(more.x, more.y);
        Assert.Same(trouble, g.TroubleHere);
        g.Deeds.Add(new Deed { Kind = DeedKind.Slay, WX = s.Home.x, WY = s.Home.y, Turn = (int)g.Actions.Turns, Foe = "狼" });
        g.Actions.PassAlone(g.Player, GameState.NewsTurnsPerZone + 1, ActionManager.SegmentsPerTurn * g.Player.Stat(Stats.Speed, 100));
        var me = Person.Of(g.Zone.Creatures.First(o => o.Blueprint == "Villager"));
        Assert.Equal("seen", g.NewsFor(me).Single().How);
    }

    // 第 48 版的世界：聚落都只有中心一區，據點只避開開局村那一格；做買賣的村子外圍各區是市集（markets 是要當市集的）
    private static ZoneManager AsVersion48(ZoneManager zm, params (int x, int y)[] markets)
    {
        typeof(ZoneManager).GetProperty(nameof(ZoneManager.OldLairSpots))!.SetValue(zm, true);
        zm.OldMarkets.UnionWith(markets.Select(p => $"{p.x}.{p.y}"));
        zm.OldWilds.UnionWith(zm.Villages.SelectMany(v => Cell(v).Where(p => p != v)).Except(markets).Select(p => $"{p.x}.{p.y}"));
        return zm;
    }

    // 據點一開局就算好，所以先存成第 48 版再讀回來，才是照舊的規則
    private static GameState Version48(int seed, params (int x, int y)[] markets)
    {
        var g = Reload(new GameState(seed), downgrade: true);
        AsVersion48(g.World, markets);
        g.World.ForgetForTest();
        return g;
    }

    private static GameState Reload(GameState g, bool downgrade)
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe-settlement-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            if (downgrade)
            {
                var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                root["FormatVersion"] = 48;
                root["OldWilds"] = new JsonArray();
                root.Remove("OldMarkets");
                root.Remove("OldLairSpots");
                File.WriteAllText(path, root.ToJsonString());
            }
            return SaveGame.Load(path)!;
        }
        finally { File.Delete(path); }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 舊存檔_去過的區不變_據點與洞口還在原位_沒去過的照大小蓋()
    {
        const int seed = 3;
        var g = Version48(seed);
        var fresh = new ZoneManager(seed);
        var (large, medium) = (First(fresh, SettlementSize.Large), First(fresh, SettlementSize.Medium));
        // 大的那一座，新規則要蓋的區去過一區地表、另一區只去過地下；做買賣的村子去過一區市集
        var trader = g.World.Villages.First(v => v != large.Home && v != medium.Home && g.World.Cards!.Village(v.x, v.y)!.Place.Id == "market");
        var market = Cell(trader).First(p => p != trader && g.World.Lairs.At(p.x, p.y) == null && g.World.VillageCave(trader.x, trader.y) != p);
        g.World.OldWilds.Remove($"{market.x}.{market.y}");
        g.World.OldMarkets.Add($"{market.x}.{market.y}");
        g.World.ForgetForTest();
        var (seen, under) = (large.Zones[1], large.Zones[2]);
        g.GoTo(seen.x, seen.y);
        g.GoTo(market.x, market.y);
        g.World.GetZone(under.x, under.y, Zone.SurfaceZ + 1);
        var stairs = g.World.HasStairsDown(under.x, under.y, Zone.SurfaceZ);
        var before = g.World.Zones.Values.Where(z => !z.IsWorldMap).ToDictionary(z => z.Id, Look);
        string LairsOf(ZoneManager zm) => string.Join(" ", zm.Lairs.All.Select(l => $"{l.Id}{l.Owner}"));
        var (lairs, caves) = (LairsOf(g.World), g.World.Villages.Select(v => g.World.VillageCave(v.x, v.y)).ToList());
        Assert.NotEqual(lairs, LairsOf(fresh));

        var old = Reload(g, downgrade: true);
        for (var again = 0; again < 2; again++)
        {
            var zm = old.World;
            Assert.Equal(before, zm.Zones.Values.Where(z => !z.IsWorldMap).ToDictionary(z => z.Id, Look));
            Assert.Equal(lairs, LairsOf(zm));
            Assert.Equal(caves, zm.Villages.Select(v => zm.VillageCave(v.x, v.y)).ToList());
            // 去過的野外不會變成聚落，去過的市集還是市集
            Assert.Null(zm.HomeOf(seen.x, seen.y));
            Assert.Null(zm.HomeOf(under.x, under.y));
            Assert.Equal(stairs, zm.HasStairsDown(under.x, under.y, Zone.SurfaceZ));
            Assert.Equal(trader, zm.MarketHome(market.x, market.y));
            Assert.False(zm.HasStairsDown(market.x, market.y, Zone.SurfaceZ));
            // 有據點、洞口的區不蓋
            foreach (var s in AllOf(zm))
                Assert.All(s.Zones.Skip(1), z => Assert.True(zm.Lairs.At(z.x, z.y) == null && zm.Ruins.At(z.x, z.y) == null && !zm.IsVillageCave(z.x, z.y)));
            // 沒去過的聚落照樣有大有中
            Assert.Contains(AllOf(zm), s => s.Size == SettlementSize.Large);
            Assert.Contains(AllOf(zm), s => s.Size == SettlementSize.Medium);
            old = Reload(old, downgrade: false);
        }
        // 每一區的樓梯上下對得起來
        foreach (var s in AllOf(old.World).Where(s => s.Home == large.Home || s.Home == medium.Home || s.Home == trader))
            foreach (var (x, y) in Cell(s.Home))
                Assert.Equal(old.World.GetZone(x, y, Zone.SurfaceZ).AllObjects().Any(o => o.HasPart<StairsDown>()),
                    old.World.GetZone(x, y, Zone.SurfaceZ + 1).AllObjects().Any(o => o.HasPart<StairsUp>()));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 舊存檔沒去過的市集外圍_只去過地下的還是市集()
    {
        var (seed, trader, spot) = Enumerable.Range(1, 40).SelectMany(n =>
        {
            var zm = AsVersion48(new ZoneManager(n));
            return zm.Villages.Skip(1).Where(v => zm.Cards!.Village(v.x, v.y)!.Place.Id == "market")
                // 當成野外時有往下的樓梯，才看得出差別
                .SelectMany(v => Cell(v).Where(p => p != v && zm.VillageCave(v.x, v.y) != p && zm.Lairs.At(p.x, p.y) == null && zm.HasStairsDown(p.x, p.y, Zone.SurfaceZ)).Select(p => (n, v, p)));
        }).First();
        var g = Version48(seed, spot);
        var below = g.World.GetZone(spot.x, spot.y, Zone.SurfaceZ + 1);
        Assert.DoesNotContain(below.AllObjects(), o => o.HasPart<StairsUp>());
        var old = Reload(g, downgrade: true);
        Assert.Equal(trader, old.World.MarketHome(spot.x, spot.y));
        Assert.False(old.World.HasStairsDown(spot.x, spot.y, Zone.SurfaceZ));
        Assert.Empty(MarketBuilder.Unreached(old.World.GetZone(spot.x, spot.y, Zone.SurfaceZ)));
    }
}

internal static class SettlementTestTools
{
    // 改過 OldWilds、OldMarkets 之後重算（只有引擎內部叫得到）
    public static void ForgetForTest(this ZoneManager zm) =>
        typeof(ZoneManager).GetMethod("ForgetSettlements", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(zm, null);
}
