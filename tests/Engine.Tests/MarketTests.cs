using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 市集的位置、九區怎麼排、各種攤（Market、MarketBuilder、MarketStalls）
public class MarketTests
{
    public MarketTests() => TestData.Load();

    private static readonly string[] Stalls =
        { "MarketFruit", "MarketBooks", "MarketApothecary", "MarketShoes", "MarketFish", "MarketHats", "MarketGloves", "MarketCloaks", "MarketArmor" };

    // 十二個世界的市集，只生成一次；測試只看不改
    private static readonly Lazy<List<(ZoneManager World, List<Zone> Zones)>> Markets = new(() => Enumerable.Range(1, 12).AsParallel().AsOrdered().Select(seed =>
    {
        var zm = new ZoneManager(seed);
        return (zm, zm.Market!.Zones.Select(p => zm.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList());
    }).ToList());

    private static List<GameObject> BagOf(GameObject o) => o.GetPart<Inventory>()!.Objects;

    // 整區畫成字，比對兩次生成一不一樣
    private static string Picture(Zone z) => string.Join("|", z.AllObjects().Select(o =>
        $"{o.X},{o.Y},{o.Blueprint},{o.GetPart<Render>()?.RenderString},{o.GetPart<Render>()?.DisplayName},{string.Join("+", o.GetPart<Inventory>()?.Objects.Select(i => i.Blueprint + i.Count) ?? Array.Empty<string>())}").Order());

    [Fact]
    public void 每個世界一座_在沙漠_離開局村約二十格_不碰到別的地方()
    {
        var away = Enumerable.Range(100, 30).AsParallel().Select(seed =>
        {
            var zm = new ZoneManager(seed);
            var market = zm.Market;
            Assert.NotNull(market);
            Assert.Equal(9, market.Zones.Distinct().Count());
            foreach (var (x, y) in market.Zones)
            {
                Assert.True(market.Contains(x, y));
                Assert.Equal(Market.Terrain, zm.TerrainAt(x, y));
                Assert.Equal(Market.Name, zm.PlaceName(x, y));
                Assert.False(zm.IsVillage(x, y) || zm.IsVillageCave(x, y) || zm.HasStairsDown(x, y, Zone.SurfaceZ));
                Assert.Null(zm.Lairs.At(x, y));
                Assert.Null(zm.Ruins.At(x, y));
                // 路只接到落地的那一區
                Assert.True((x, y) == market.Landing || !zm.Roads.HasRoad(x, y));
            }
            var home = zm.Villages[0];
            return Math.Max(Math.Abs(home.x / 3 - market.Cell.x), Math.Abs(home.y / 3 - market.Cell.y));
        }).ToList();
        Assert.All(away, a => Assert.InRange(a, 12, 28));
    }

    [Fact]
    public void 有了市集_村莊據點遺跡都照舊()
    {
        for (var seed = 1; seed <= 3; seed++)
        {
            var (with, without) = (new ZoneManager(seed), new ZoneManager(seed) { NoMarket = true });
            Assert.NotNull(with.Market);
            Assert.Null(without.Market);
            Assert.Equal(without.Villages, with.Villages);
            Assert.Equal(without.Lairs.All.Select(l => l.Id), with.Lairs.All.Select(l => l.Id));
            Assert.Equal(without.Ruins.All.Select(r => r.Id), with.Ruins.All.Select(r => r.Id));
        }
    }

    [Fact]
    public void 同一個種子每次一樣_先去哪一區都一樣()
    {
        var (first, zones) = Markets.Value[0];
        var again = new ZoneManager(1);
        Assert.Equal(first.Market!.Cell, again.Market!.Cell);
        foreach (var p in again.Market.Zones.Reverse()) again.GetZone(p.x, p.y, Zone.SurfaceZ);
        foreach (var z in zones) Assert.Equal(Picture(z), Picture(again.GetZone(z.WX, z.WY, z.Z)));
    }

    [Fact]
    public void 有路接到的世界_路通到落地的地方()
    {
        var joined = Enumerable.Range(1, 80).AsParallel().Select(s => new ZoneManager(s)).Where(zm => zm.Market is { } m && zm.Roads.HasRoad(m.Landing.x, m.Landing.y)).ToList();
        Assert.InRange(joined.Count, 1, 14);
        var zm = joined[0];
        var zone = zm.GetZone(zm.Market!.Landing.x, zm.Market.Landing.y, Zone.SurfaceZ);
        var mouth = Assert.Single(RoadShape.Mouths(zm, zone.WX, zone.WY));
        Assert.Equal(Zone.Height - 1, mouth.y);
        Assert.True(ZoneBuilder.IsRoad(zone, mouth.x, mouth.y));
        Assert.True(zm.Roads.HasRoad(zone.WX, zone.WY + 1));
    }

    [Fact]
    public void 八區都有帳篷與路_門和攤商都走得到_中間是空地()
    {
        foreach (var (world, zones) in Markets.Value)
            foreach (var zone in zones)
            {
                var roads = zone.AllObjects().Where(o => o.Blueprint == RoadShape.Road).ToList();
                Assert.NotEmpty(roads);
                Assert.Empty(MarketBuilder.Unreached(zone, (roads[0].X, roads[0].Y)));
                // 沒有野外的生物
                Assert.All(zone.Creatures, o => Assert.True(o.HasPart<Talker>() || o.Blueprint == "Goat", o.Name));
                if ((zone.WX, zone.WY) == world.Market!.Center)
                {
                    Assert.All(zone.AllObjects(), o => Assert.True(o.HasTag("Floor")));
                    continue;
                }
                Assert.True(zone.AllObjects().Count(o => o.Blueprint == MarketBuilder.Canvas) >= 20);
            }
    }

    [Fact]
    public void 路在區與區之間接得起來()
    {
        foreach (var (world, zones) in Markets.Value)
            foreach (var zone in zones)
            {
                var east = zones.FirstOrDefault(z => (z.WX, z.WY) == (zone.WX + 1, zone.WY));
                var south = zones.FirstOrDefault(z => (z.WX, z.WY) == (zone.WX, zone.WY + 1));
                // 南邊那一區進到中間的路不只一條，中間只有一條接著
                if (east != null && zone.WY != world.Market!.Center.y)
                    Assert.Contains(Enumerable.Range(0, Zone.Height), y => ZoneBuilder.IsRoad(zone, Zone.Width - 1, y) && ZoneBuilder.IsRoad(east, 0, y));
                if (south != null && !(zone.WX == world.Market!.Center.x && zone.WY < world.Market.Center.y))
                    Assert.Contains(Enumerable.Range(0, Zone.Width), x => ZoneBuilder.IsRoad(zone, x, Zone.Height - 1) && ZoneBuilder.IsRoad(south, x, 0));
            }
    }

    [Fact]
    public void 帳篷的形狀_圍得起來_只有一個口()
    {
        var rng = new Random(5);
        foreach (var side in Roads.Ways.Select(w => w.Side))
            for (var i = 0; i < 60; i++)
            {
                var plot = new Plot(5, 5, 5 + rng.Next(5, 20), 5 + rng.Next(5, 12));
                var tent = new MarketTent(plot, side, rng);
                var (_, _, dx, dy) = Roads.Ways.First(w => w.Side == side);
                Assert.True(tent.Inside.Count >= 8, $"{plot} {side}");
                Assert.DoesNotContain(tent.Door, tent.Walls);
                Assert.Contains((tent.Door.x - dx, tent.Door.y - dy), tent.Inside);
                // 裡面的格子連斜的一起，外圈不是裡面、牆就是口
                Assert.All(tent.Inside, p => Assert.All(from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 } select (p.x + dx, p.y + dy), n => Assert.True(tent.Inside.Contains(n) || tent.Walls.Contains(n) || n == tent.Door)));
                Assert.NotEmpty(tent.Middle());
                Assert.All(tent.Spots(TentSpot.OutsideDoor), p => Assert.False(plot.Contains(p.x, p.y)));
            }
    }

    [Fact]
    public void 攤的比重照表_東南那一區固定有藥師與魚販()
    {
        var rng = new Random(9);
        const int times = 39000;
        var picks = Enumerable.Range(0, times).Select(_ => MarketStalls.Pick(false, 0, rng)).GroupBy(s => s).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(Stalls.Append(MarketStalls.Empty).Order(), picks.Keys.Order());
        foreach (var (stall, count) in picks) Assert.InRange(count, (stall == MarketStalls.Apothecary ? 3000 : 4000) * 0.9, (stall == MarketStalls.Apothecary ? 3000 : 4000) * 1.1);
        foreach (var (world, zones) in Markets.Value)
        {
            var southeast = zones.Single(z => (z.WX, z.WY) == (world.Market!.Center.x + 1, world.Market.Center.y + 1));
            Assert.Contains(southeast.Creatures, o => o.Blueprint == MarketStalls.Apothecary);
            Assert.Contains(southeast.Creatures, o => o.Blueprint == MarketStalls.Fish);
        }
    }

    [Fact]
    public void 攤商有種族名字_都是市集的人_帳篷裡的東西有主人()
    {
        var people = Markets.Value.SelectMany(m => m.Zones).SelectMany(z => z.Creatures).Where(o => o.HasPart<Talker>()).ToList();
        Assert.True(people.Count > 200);
        Assert.All(people, o =>
        {
            Assert.True(o.HasPart<Species>());
            Assert.NotEqual("", Person.Of(o).Name);
            Assert.Equal(Market.Faction, o.GetPart<Brain>()!.Faction);
            Assert.NotEmpty(BagOf(o));
        });
        Assert.Contains(people, o => o.Blueprint == "MarketTraveler");
        Assert.Contains(people, o => o.Blueprint == "MarketHerder");
        var things = Markets.Value.SelectMany(m => m.Zones).SelectMany(z => z.AllObjects()).Where(o => o.Blueprint is "MarketChest" or "FishBasket" or "TorchSconce").ToList();
        Assert.NotEmpty(things);
        Assert.All(things, o => Assert.Equal(Market.Faction, o.Owner));
        Assert.Equal(0, Factions.Get(Market.Faction)!.StartReputation);
    }

    [Fact]
    public void 每種攤的件數照Qud()
    {
        for (var seed = 1; seed <= 15; seed++)
        {
            List<GameObject> Stock(string stall) => BagOf(GameObjectFactory.Create(stall, new Random(seed), 2)).Where(o => !o.HasTag("Currency")).ToList();
            int Worn(string stall, string where) => Stock(stall).Where(o => o.GetPart<Armor>()?.WornOn == where).Sum(o => o.Count);
            Assert.InRange(Stock("MarketFruit").Sum(o => o.Count), 3, 5);
            Assert.InRange(Stock("MarketBooks").Where(o => o.HasPart<Book>()).Sum(o => o.Count), 3, 4);
            Assert.InRange(Stock("MarketFish").Sum(o => o.Count), 30, 40);
            Assert.InRange(Worn("MarketShoes", "Feet"), 8, 10);
            Assert.InRange(Worn("MarketHats", "Head"), 9, 11);
            Assert.InRange(Worn("MarketGloves", "Hands"), 6, 7);
            Assert.InRange(Worn("MarketCloaks", "Back"), 9, 11);
            Assert.InRange(Worn("MarketArmor", "Body"), 9, 11);
            var healer = Stock("MarketApothecary");
            Assert.InRange(healer.Where(o => o.Blueprint == "Bandage").Sum(o => o.Count), 5, 8);
            Assert.InRange(healer.Where(o => o.Category == "草藥").Sum(o => o.Count), 4, 8);
            Assert.Contains(healer, o => o.HasPart<Tonic>());
        }
    }
}
