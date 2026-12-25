using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村莊的市集：哪些村子有、帳篷搭在哪、各種攤、說話交易、存讀檔（VillageMarket、MarketTent、MarketStalls）
public class MarketTests
{
    public MarketTests() => TestData.Load();

    private static readonly string[] Stalls =
        { "MarketFruit", "MarketBooks", "MarketApothecary", "MarketShoes", "MarketFish", "MarketHats", "MarketGloves", "MarketCloaks", "MarketArmor" };

    // 十二個世界裡有市集的村莊，只生成一次；測試只看不改
    private static readonly Lazy<List<(ZoneManager World, List<Zone> Zones)>> Markets = new(() => Enumerable.Range(1, 12).AsParallel().AsOrdered().Select(seed =>
    {
        var zm = new ZoneManager(seed);
        return (zm, zm.Villages.Where(v => VillageMarket.Held(zm, v.x, v.y)).Select(v => zm.GetZone(v.x, v.y, Zone.SurfaceZ)).ToList());
    }).ToList());

    private static List<GameObject> BagOf(GameObject o) => o.GetPart<Inventory>()!.Objects;
    private static bool Seller(GameObject o) => Stalls.Contains(o.Blueprint);

    // 整區畫成字，比對兩次生成一不一樣
    private static string Picture(Zone z) => string.Join("|", z.AllObjects().Select(o =>
        $"{o.X},{o.Y},{o.Blueprint},{o.GetPart<Render>()?.RenderString},{o.GetPart<Render>()?.DisplayName},{string.Join("+", o.GetPart<Inventory>()?.Objects.Select(i => i.Blueprint + i.Count) ?? Array.Empty<string>())}").Order());

    [Fact]
    public void 只有一部分村莊有市集_都是做買賣的村子()
    {
        var (all, held) = (Markets.Value.Sum(m => m.World.Villages.Count), Markets.Value.Sum(m => m.Zones.Count));
        Assert.InRange(held, 1, all / 2);
        foreach (var (world, _) in Markets.Value)
            foreach (var v in world.Villages.Take(6))
                Assert.Equal(VillageMarket.Held(world, v.x, v.y), world.GetZone(v.x, v.y, Zone.SurfaceZ).AllObjects().Any(o => o.Blueprint == VillageMarket.Canvas));
    }

    [Fact]
    public void 帳篷裡外都走得到_攤不重複_房子與村民照舊()
    {
        foreach (var (world, zones) in Markets.Value)
            foreach (var zone in zones)
            {
                Assert.Empty(VillageMarket.Unreached(zone, VillagePlan.Of(world, zone.WX, zone.WY).Square.Center));
                var sellers = zone.Creatures.Where(Seller).Select(o => o.Blueprint).ToList();
                Assert.InRange(sellers.Count, 1, VillageMarket.MostTents);
                Assert.Equal(sellers.Distinct(), sellers);
                // 攤商上下左右至少一邊沒有擺東西，不會關在自己的家具裡
                Assert.All(zone.Creatures.Where(Seller), o => Assert.Contains(Roads.Ways, w => zone.ObjectsAt(o.X + w.DX, o.Y + w.DY).All(t => t.IsCreature || t.GetPart<Physics>()?.Solid != true)));
                Assert.Single(zone.Creatures, o => o.Blueprint == "VillageElder");
                Assert.Contains(zone.Creatures, o => o.Blueprint == "Villager");
                Assert.Contains(zone.Creatures, o => o.Blueprint == "MarketTraveler");
            }
        Assert.True(Markets.Value.SelectMany(m => m.Zones).Average(z => z.Creatures.Count(Seller)) >= 2.5);
    }

    [Fact]
    public void 同一個種子每次一樣()
    {
        var (first, zones) = Markets.Value.First(m => m.Zones.Count > 0);
        var again = new ZoneManager(Markets.Value.FindIndex(m => m.World == first) + 1);
        Assert.Equal(Picture(zones[0]), Picture(again.GetZone(zones[0].WX, zones[0].WY, Zone.SurfaceZ)));
    }

    [Fact]
    public void 攤商與旅人有種族名字_是這個村子的人_帳篷裡的東西有主人()
    {
        foreach (var zone in Markets.Value.SelectMany(m => m.Zones))
        {
            var faction = Factions.OfVillage(zone.WX, zone.WY);
            Assert.All(zone.Creatures.Where(o => o.Blueprint.StartsWith("Market")), o =>
            {
                Assert.True(o.HasPart<Species>());
                Assert.NotEqual("", Person.Of(o).Name);
                Assert.Equal(faction, o.GetPart<Brain>()!.Faction);
                Assert.NotEmpty(BagOf(o));
            });
            Assert.All(zone.AllObjects().Where(o => o.Blueprint is "MarketChest" or "FishBasket" or VillageMarket.Canvas), o => Assert.Equal(faction, o.Owner));
        }
    }

    [Fact]
    public void 攤的比重照表()
    {
        var rng = new Random(9);
        var picks = Enumerable.Range(0, 35000).Select(_ => MarketStalls.Pick(rng)).GroupBy(s => s).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(Stalls.Order(), picks.Keys.Order());
        foreach (var (stall, count) in picks) Assert.InRange(count, (stall == "MarketApothecary" ? 3000 : 4000) * 0.9, (stall == "MarketApothecary" ? 3000 : 4000) * 1.1);
    }

    [Fact]
    public void 能說話能交易_旅人會走去攤子旁邊_存讀檔照舊()
    {
        var seed = Markets.Value.FindIndex(m => m.Zones.Count > 0) + 1;
        var g = new GameState(seed);
        TestData.NeverThirsty(g);
        var at = Markets.Value[seed - 1].Zones[0];
        g.GoTo(at.WX, at.WY);
        foreach (var blueprint in Stalls.Append("MarketTraveler"))
        {
            var o = GameObjectFactory.Create(blueprint, new Random(1), 2);
            o.GetPart<Brain>()!.Faction = Factions.OfVillage(at.WX, at.WY);
            var (dx, dy) = TestData.FreeDir(g);
            g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
            var talk = new Conversation(g, o);
            Assert.EndsWith($"{o.Name}）", talk.Title);
            if (blueprint != "MarketTraveler")
            {
                Assert.True(g.CanTrade(o, out _), blueprint);
                talk.Options.Single(p => p.Label == "這些東西是哪裡來的？").Do();
                Assert.Equal(blueprint is "MarketFruit" or "MarketFish" or "MarketApothecary", !talk.Text.Contains("到處收的"));
            }
            talk.Options.Single(p => p.Label == "最近怎麼樣？").Do();
            Assert.DoesNotContain("屋裡", talk.Text);
            talk.Options.Single(p => p.Label == "你是哪裡人？").Do();
            g.Zone.Remove(o);
        }
        var path = Path.Combine(Path.GetTempPath(), $"fe-market-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            static string People(GameState s) => string.Join("|", s.Zone.Creatures.Where(o => o.HasPart<Talker>())
                .Select(o => $"{o.X},{o.Y},{o.Name},{Person.Of(o).Name},{string.Join("+", o.GetPart<Inventory>()!.Objects.Select(i => i.Name))}").Order());
            Assert.Equal(People(g), People(SaveGame.Load(path)!));
        }
        finally { File.Delete(path); }
        var near = false;
        for (var i = 0; i < 600 && !near; i++)
        {
            g.Wait();
            near = g.Zone.Creatures.Where(o => o.Blueprint == "MarketTraveler").Any(s => g.Zone.Creatures.Any(o => o.IsTrader && Math.Max(Math.Abs(o.X - s.X), Math.Abs(o.Y - s.Y)) == 1));
        }
        Assert.True(near);
    }

    [Fact]
    public void 帳篷的形狀_圍得起來_只有一個口()
    {
        var rng = new Random(5);
        foreach (var side in Roads.Ways.Select(w => w.Side))
            for (var i = 0; i < 60; i++)
            {
                var plot = new Rect(5, 5, 5 + rng.Next(5, 20), 5 + rng.Next(5, 12));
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
