using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 市集：哪些區是、每區怎麼排、各種攤、說話交易、存讀檔（ZoneManager.Market、MarketBuilder、MarketTent、MarketStalls）
public class MarketTests
{
    public MarketTests() => TestData.Load();

    private static readonly string[] Stalls =
        { "MarketFruit", "MarketBooks", "MarketApothecary", "MarketShoes", "MarketFish", "MarketHats", "MarketGloves", "MarketCloaks", "MarketArmor" };

    private sealed record Ground(ZoneManager World, (int x, int y) Home, List<Zone> Zones);

    private static IEnumerable<(int x, int y)> Around((int x, int y) v) =>
        from x in Enumerable.Range(v.x - 1, 3) from y in Enumerable.Range(v.y - 1, 3) where (x, y) != v select (x, y);

    // 三個世界的每一座市集，只生成一次；測試只看不改
    private static readonly Lazy<List<Ground>> Markets = new(() => Enumerable.Range(1, 3).AsParallel().AsOrdered().SelectMany(seed =>
    {
        var zm = new ZoneManager(seed);
        return zm.Villages.Where(v => zm.HoldsMarket(v.x, v.y)).Select(v => new Ground(zm, v, Around(v).Where(p => zm.MarketHome(p.x, p.y) != null).Select(p => zm.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList())).ToList();
    }).ToList());

    private static IEnumerable<Zone> AllZones => Markets.Value.SelectMany(m => m.Zones);
    private static List<GameObject> BagOf(GameObject o) => o.GetPart<Inventory>()!.Objects;

    // 整區畫成字，比對兩次生成一不一樣
    private static string Picture(Zone z) => string.Join("|", z.AllObjects().Select(o =>
        $"{o.X},{o.Y},{o.Blueprint},{o.GetPart<Render>()?.RenderString},{o.GetPart<Render>()?.DisplayName},{string.Join("+", o.GetPart<Inventory>()?.Objects.Select(i => i.Blueprint + i.Count) ?? Array.Empty<string>())}").Order());

    [Fact]
    public void 做買賣的聚落外圍才有_洞口據點遺跡那幾區照舊是野外()
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var v in zm.Villages)
            {
                Assert.Null(zm.MarketHome(v.x, v.y));
                Assert.Equal("村莊", zm.PlaceName(v.x, v.y));
                foreach (var (x, y) in Around(v))
                {
                    var market = zm.HoldsMarket(v.x, v.y) && !zm.IsVillageCave(x, y) && zm.Lairs.At(x, y) == null && zm.Ruins.At(x, y) == null;
                    Assert.Equal(market ? v : null, zm.MarketHome(x, y));
                    Assert.Equal(market, zm.PlaceName(x, y) == ZoneManager.MarketName);
                    if (market) Assert.False(zm.HasStairsDown(x, y, Zone.SurfaceZ));
                }
            }
        }
        Assert.NotEmpty(Markets.Value);
        Assert.All(Markets.Value, m => Assert.InRange(m.Zones.Count, 5, 7));
    }

    [Fact]
    public void 聚落中間那一區沒有帳篷與市集的人()
    {
        foreach (var m in Markets.Value)
            Assert.DoesNotContain(m.World.GetZone(m.Home.x, m.Home.y, Zone.SurfaceZ).AllObjects(), o => o.Blueprint.StartsWith("Market") || o.Blueprint == MarketBuilder.Canvas);
    }

    [Fact]
    public void 每區都有帳篷與路_走得到_沒有野外的生物與樓梯()
    {
        foreach (var zone in AllZones)
        {
            Assert.Empty(MarketBuilder.Unreached(zone));
            Assert.All(zone.Creatures, o => Assert.True(o.HasPart<Talker>() || o.Blueprint == "Goat", o.Name));
            Assert.DoesNotContain(zone.AllObjects(), o => o.HasTag("Stairs") || o.IsWater);
            Assert.True(zone.AllObjects().Count(o => o.Blueprint == MarketBuilder.Canvas) >= 20);
            // 攤商上下左右至少一邊沒有擺東西，不會關在自己的家具裡
            Assert.All(zone.Creatures.Where(o => Stalls.Contains(o.Blueprint)), o => Assert.Contains(Roads.Ways, w => zone.ObjectsAt(o.X + w.DX, o.Y + w.DY).All(t => t.IsCreature || t.GetPart<Physics>()?.Solid != true)));
        }
    }

    [Fact]
    public void 路在區與區之間接得起來_世界的路也接進來()
    {
        foreach (var m in Markets.Value)
            foreach (var zone in m.Zones)
            {
                var east = m.Zones.FirstOrDefault(z => (z.WX, z.WY) == (zone.WX + 1, zone.WY));
                var south = m.Zones.FirstOrDefault(z => (z.WX, z.WY) == (zone.WX, zone.WY + 1));
                if (east != null) Assert.Contains(Enumerable.Range(0, Zone.Height), y => ZoneBuilder.IsRoad(zone, Zone.Width - 1, y) && ZoneBuilder.IsRoad(east, 0, y));
                if (south != null) Assert.Contains(Enumerable.Range(0, Zone.Width), x => ZoneBuilder.IsRoad(zone, x, Zone.Height - 1) && ZoneBuilder.IsRoad(south, x, 0));
                Assert.All(RoadShape.Mouths(m.World, zone.WX, zone.WY), p => Assert.True(ZoneBuilder.IsRoad(zone, p.x, p.y)));
            }
    }

    [Fact]
    public void 同一個種子每次一樣_先去哪一區都一樣()
    {
        var first = Markets.Value[0];
        var again = new ZoneManager(first.World.WorldSeed);
        foreach (var z in Enumerable.Reverse(first.Zones)) Assert.Equal(Picture(z), Picture(again.GetZone(z.WX, z.WY, z.Z)));
    }

    [Fact]
    public void 攤的比重照表_東南那一區固定有藥師與魚販()
    {
        var rng = new Random(9);
        var picks = Enumerable.Range(0, 39000).Select(_ => MarketStalls.Pick(false, 0, rng)).GroupBy(s => s).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(Stalls.Append(MarketStalls.Empty).Order(), picks.Keys.Order());
        foreach (var (stall, count) in picks) Assert.InRange(count, (stall == MarketStalls.Apothecary ? 3000 : 4000) * 0.9, (stall == MarketStalls.Apothecary ? 3000 : 4000) * 1.1);
        var southeast = Markets.Value.SelectMany(m => m.Zones.Where(z => (z.WX, z.WY) == (m.Home.x + 1, m.Home.y + 1))).ToList();
        Assert.NotEmpty(southeast);
        Assert.All(southeast, z =>
        {
            Assert.Contains(z.Creatures, o => o.Blueprint == MarketStalls.Apothecary);
            Assert.Contains(z.Creatures, o => o.Blueprint == MarketStalls.Fish);
        });
    }

    [Fact]
    public void 市集的人有種族名字_人與東西都是那個聚落的()
    {
        foreach (var m in Markets.Value)
        {
            var faction = Factions.OfVillage(m.Home.x, m.Home.y);
            var things = m.Zones.SelectMany(z => z.AllObjects()).ToList();
            Assert.All(things.Where(o => o.HasPart<Talker>()), o =>
            {
                Assert.True(o.HasPart<Species>());
                Assert.NotEqual("", Person.Of(o).Name);
                Assert.Equal(faction, o.GetPart<Brain>()!.Faction);
                Assert.NotEmpty(BagOf(o));
            });
            Assert.All(things.Where(o => o.Blueprint is "MarketChest" or "FishBasket" or "TorchSconce" or MarketBuilder.Canvas or MarketBuilder.Fence), o => Assert.Equal(faction, o.Owner));
        }
        Assert.Contains(AllZones.SelectMany(z => z.Creatures), o => o.Blueprint == "MarketTraveler");
        Assert.Contains(AllZones.SelectMany(z => z.Creatures), o => o.Blueprint == "MarketHerder");
    }

    [Fact]
    public void 能說話能交易_旅人會走去攤子旁邊_存讀檔照舊()
    {
        var m = Markets.Value[0];
        var g = new GameState(m.World.WorldSeed);
        TestData.NeverThirsty(g);
        g.GoTo(m.Zones[0].WX, m.Zones[0].WY);
        Assert.Equal(ZoneManager.MarketName, g.Zone.Name);
        GameObject Beside(string blueprint)
        {
            var o = GameObjectFactory.Create(blueprint, new Random(1), 2);
            o.GetPart<Brain>()!.Faction = Factions.OfVillage(m.Home.x, m.Home.y);
            var (dx, dy) = TestData.FreeDir(g);
            g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
            return o;
        }
        foreach (var blueprint in Stalls.Append("MarketHerder").Append("MarketTraveler"))
        {
            var o = Beside(blueprint);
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
            Assert.Equal(Picture(g.Zone), Picture(SaveGame.Load(path)!.Zone));
        }
        finally { File.Delete(path); }
        var shopper = Beside("MarketTraveler");
        var near = false;
        for (var i = 0; i < 600 && !near; i++)
        {
            g.Wait();
            near = g.Zone.Creatures.Any(o => o.IsTrader && Math.Max(Math.Abs(o.X - shopper.X), Math.Abs(o.Y - shopper.Y)) == 1);
        }
        Assert.True(near);
    }

    [Fact]
    public void 打怪的任務不在市集裡_市集的人不把自己的村子當成別的村子()
    {
        var hunts = 0;
        foreach (var m in Markets.Value)
        {
            var g = new GameState(m.World.WorldSeed);
            g.GoTo(m.Home.x, m.Home.y);
            for (var i = 0; i < 12; i++)
            {
                var q = g.OfferQuest();
                if (q.Kind == QuestKind.Slay)
                {
                    var at = q.HuntZone.Split('.').Select(int.Parse).ToArray();
                    Assert.Null(g.World.MarketHome(at[0], at[1]));
                    hunts++;
                }
                q.TurnedIn = true;
                g.Quests.Add(q);
            }
            g.GoTo(m.Zones[0].WX, m.Zones[0].WY);
            Assert.NotEqual(m.Home, g.UnheardVillage);
        }
        Assert.True(hunts > 20, $"{hunts}");
    }

    [Fact]
    public void 舊存檔去過的外圍區維持野外_樓梯上得來_獨立市集的那一格換回沙漠()
    {
        // 找一區：是市集，當成野外時有往下的樓梯
        var (seed, at) = Enumerable.Range(1, 40).SelectMany(s =>
        {
            var zm = new ZoneManager(s);
            return zm.Villages.Where(v => zm.HoldsMarket(v.x, v.y)).SelectMany(Around).Where(p =>
            {
                if (zm.MarketHome(p.x, p.y) == null) return false;
                zm.OldWilds.Add($"{p.x}.{p.y}");
                return zm.HasStairsDown(p.x, p.y, Zone.SurfaceZ);
            }).Select(p => (s, p));
        }).First();
        var g = new GameState(seed);
        g.World.OldWilds.Add($"{at.x}.{at.y}");
        g.GoTo(at.x, at.y);
        g.RefreshWorldMap();
        var path = Path.Combine(Path.GetTempPath(), $"fe-market-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 47;
            root.Remove("OldWilds");
            var map = root["Zones"]!.AsArray().First(z => (int)z!["Z"]! == Zone.WorldMapZ)!;
            var cell = map["Objects"]!.AsArray().First(o => (string)o!["Blueprint"]! == "WorldDesert")!;
            cell["Blueprint"] = "WorldMarket";
            File.WriteAllText(path, root.ToJsonString());
            var old = SaveGame.Load(path)!;
            for (var again = 0; again < 2; again++)
            {
                Assert.Null(old.World.MarketHome(at.x, at.y));
                Assert.True(old.World.HasStairsDown(at.x, at.y, Zone.SurfaceZ));
                old.RefreshWorldMap();
                Assert.Equal("WorldDesert", old.World.WorldMap.ObjectsAt((int)cell["X"]!, (int)cell["Y"]!).Single(o => o.HasPart<TerrainTravel>()).Blueprint);
                SaveGame.Save(old, path);
                old = SaveGame.Load(path)!;
            }
            Assert.Contains(old.World.GetZone(at.x, at.y, Zone.SurfaceZ + 1).AllObjects(), o => o.HasPart<StairsUp>());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 柵門關著也看得過去_一般的門不行()
    {
        foreach (var (blueprint, blocks) in new[] { (MarketBuilder.Gate, false), ("Door", true) })
        {
            var o = GameObjectFactory.Create(blueprint);
            Assert.Equal(blocks, o.GetPart<Render>()!.Occluding);
            o.GetPart<Door>()!.Set(true);
            Assert.False(o.GetPart<Render>()!.Occluding);
            o.GetPart<Door>()!.Set(false);
            Assert.Equal(blocks, o.GetPart<Render>()!.Occluding);
        }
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
