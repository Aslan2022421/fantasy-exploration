using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村民身上的東西與行業（data/populations/Village.xml、VillageTrades）
public class VillageTradeTests
{
    public VillageTradeTests() => TestData.Load();

    private static List<GameObject> Folk(Zone z) => z.AllObjects().Where(o => o.HasPart<Talker>()).ToList();
    private static List<GameObject> BagOf(GameObject o) => o.GetPart<Inventory>()!.Objects;

    // 六個世界的每一個村莊，只生成一次；測試只看不改
    private static readonly Lazy<List<(Zone Zone, string Land, bool First)>> Villages = new(() => Enumerable.Range(1, 6).AsParallel().AsOrdered().SelectMany(seed =>
    {
        var zm = new ZoneManager(seed);
        return zm.Villages.Select((v, i) => (zm.GetZone(v.x, v.y, Zone.SurfaceZ), zm.TerrainAt(v.x, v.y), i == 0)).ToList();
    }).ToList());

    private static void Beside(GameState g, GameObject o)
    {
        var (dx, dy) = TestData.FreeDir(g);
        Assert.True(g.Zone.TryMove(o, g.Player.X + dx, g.Player.Y + dy));
    }

    // 改存檔的 JSON 再讀回來
    private static GameState Reload(GameState g, Action<JsonObject>? change = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe-trade-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            if (change != null)
            {
                var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
                change(root);
                File.WriteAllText(path, root.ToJsonString());
            }
            return SaveGame.Load(path)!;
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 開局村每個人都能交易_買得到也賣得掉()
    {
        var g = new GameState(3);
        foreach (var o in Folk(g.Zone))
        {
            Beside(g, o);
            Assert.True(g.CanTrade(o, out var reason), $"{o.Name}：{reason}");
            Assert.Contains(new Conversation(g, o).Options, p => p.Act == TalkAct.Trade);
            g.Zone.Remove(o);
        }
        var villager = Folk(new GameState(3).Zone).First(o => o.Blueprint == "Villager");
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(villager, g.Player.X + dx, g.Player.Y + dy);
        var coins = GameObjectFactory.Create("Coin");
        coins.GetPart<Stacker>()!.Count = 100;
        g.Bag.Add(coins);
        var item = BagOf(villager)[0];
        Assert.True(g.Trade(villager, new[] { (item, 1) }, Array.Empty<(GameObject, int)>()));
        Assert.Contains(g.Bag.Objects, o => o.Blueprint == item.Blueprint);
        Assert.True(GameState.CoinsOf(villager) > 0);
    }

    [Fact]
    public void 丘陵與峽谷是果農或牧人_其他地方種蘆葦()
    {
        int fruit = 0, herd = 0, reed = 0;
        foreach (var (zone, land, _) in Villages.Value)
            foreach (var o in Folk(zone).Where(o => !o.IsTrader))
            {
                var bag = BagOf(o);
                if (land is not ("WorldHills" or "WorldCanyon"))
                {
                    reed++;
                    Assert.Equal("ReedRoot", Assert.Single(bag).Blueprint);
                    Assert.InRange(bag[0].Count, 2, 3);
                    Assert.False(o.HasPart<Restocker>());
                    continue;
                }
                Assert.Contains(bag, b => b.Blueprint == "LeatherBoots");
                var shop = o.GetPart<Restocker>()!;
                Assert.Equal((71, 6000), (shop.Chance, shop.Interval));
                var stock = Assert.Single(bag, b => b.HasTag(Restocker.StockTag));
                if (stock.Blueprint == "ColdBerry") { fruit++; Assert.InRange(stock.Count, 2, 3); }
                else { herd++; Assert.Equal("BoarMeat", stock.Blueprint); Assert.InRange(stock.Count, 12, 18); }
            }
        Assert.True(reed > 50 && fruit > 5 && herd > 5, $"{reed} {fruit} {herd}");
    }

    [Fact]
    public void 補貨照機率_沒中就等下一次()
    {
        var restocked = 0;
        const int times = 400;
        var g = ConditionTests.Field();
        var o = ConditionTests.Put(g, "Villager", 5, 0, hostile: false);
        var shop = o.AddPart(new Restocker { Table = "Fruit Wares", Chance = VillageTrades.FarmerRestockPercent });
        for (var i = 0; i < times; i++)
        {
            BagOf(o).Clear();
            shop.LastTurn = (int)g.Actions.Turns - shop.Interval;
            g.Wait();
            if (BagOf(o).Count > 0) restocked++;
            Assert.True(shop.LastTurn > (int)g.Actions.Turns - shop.Interval);
        }
        Assert.InRange(restocked / (double)times, 0.62, 0.80);
    }

    [Fact]
    public void 會賣東西的村民不是商人_不會鑑定()
    {
        var g = ConditionTests.Field();
        var o = ConditionTests.Put(g, "Villager", 1, 0, hostile: false);
        o.AddPart(new Restocker { Table = "Fruit Wares" });
        Assert.False(o.IsTrader);
        Assert.False(g.CanIdentify(o, GameObjectFactory.Create("SalvePotion")));
        // 賣光了還會補，照樣能談
        Assert.True(g.CanTrade(o, out _));
    }

    [Fact]
    public void 舊存檔的村民補上身上的東西_新存檔不重給()
    {
        var g = new GameState(4);
        var emptied = Folk(g.Zone).First(o => o.Blueprint == "Villager");
        BagOf(emptied).Clear();
        Assert.Contains(Folk(Reload(g).Zone), o => BagOf(o).Count == 0);
        var old = Reload(g, root =>
        {
            foreach (var zone in root["Zones"]!.AsArray())
                foreach (var o in zone!["Objects"]!.AsArray().Where(o => (string?)o!["Blueprint"] is "Villager" or "VillageElder"))
                {
                    var parts = o!["Parts"]!.AsArray();
                    parts.Remove(parts.Single(p => (string?)p!["Type"] == "Inventory"));
                }
        });
        Assert.All(Folk(old.Zone), o => Assert.NotEmpty(BagOf(o)));
    }

    // ---- 房子 ----

    // 用字畫出一村的牆
    private static string Glyphs(Zone z) => string.Concat(z.AllObjects().Where(o => o.Blueprint == "HouseWall").Select(o => o.GetPart<Render>()!.RenderString));

    [Fact]
    public void 每間各抽方屋或圓屋_各半_圓屋也圍得起來()
    {
        int round = 0, square = 0, mixed = 0;
        foreach (var (zone, _, _) in Villages.Value)
        {
            var rooms = VillageBuilder.Rooms(zone, elders: true);
            var kinds = rooms.Select(r =>
            {
                int x0 = r.Min(p => p.x), x1 = r.Max(p => p.x), y0 = r.Min(p => p.y), y1 = r.Max(p => p.y);
                // 木地板的外圈不是牆就是門
                var open = r.Where(p => !zone.ObjectsAt(p.x, p.y).Any(o => o.HasTag("Wall") || o.HasPart<Door>())).ToList();
                Assert.All(open, p => Assert.All(from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 } select (p.x + dx, p.y + dy), n => Assert.Contains(n, r)));
                return r.Contains((x0, y0));
            }).ToList();
            var squares = kinds.Count(k => k);
            square += squares;
            round += kinds.Count - squares;
            if (squares > 0 && squares < kinds.Count) mixed++;
            foreach (var g in "╔╗╚╝") Assert.Equal(squares + (kinds.Count - squares) * 3, Glyphs(zone).Count(c => c == g));
        }
        Assert.InRange(round / (double)(round + square), 0.4, 0.6);
        Assert.True(mixed > Villages.Value.Count() * 0.8);
    }

    [Fact]
    public void 屋子的用途_坐人的有椅子_儲藏室有藤籃_村長家照舊()
    {
        int seating = 0, storage = 0, all = 0;
        foreach (var (zone, _, _) in Villages.Value)
        {
            var others = VillageBuilder.Rooms(zone, elders: false);
            var elder = VillageBuilder.Rooms(zone, elders: true).Single(r => others.All(o => !o.SetEquals(r)));
            List<GameObject> In(HashSet<(int x, int y)> room, string blueprint) => room.SelectMany(p => zone.ObjectsAt(p.x, p.y)).Where(o => o.Blueprint == blueprint).ToList();
            Assert.Single(In(elder, "Bed"));
            Assert.Single(In(elder, "Chest"));
            foreach (var room in others)
            {
                all++;
                if (In(room, "Bed").Count > 0) { Assert.InRange(In(room, "Chair").Count, 0, 1); continue; }
                if (In(room, "Chair").Count > 0) { seating++; Assert.InRange(In(room, "Chair").Count, 2, 4); }
                else { storage++; Assert.True(In(room, "Basket").Count >= 3); }
            }
        }
        Assert.InRange((seating + storage) / (double)all, 0.17, 0.30);
        Assert.True(storage > seating && seating > 10, $"{storage} {seating}");
    }

    // ---- 行業 ----

    [Fact]
    [Trait("Speed", "Slow")]
    public void 開局村一定有鐵匠與藥師_各在一間_屋裡有那一行的東西()
    {
        var outside = 0;
        for (var seed = 1; seed <= 20; seed++)
        {
            var zone = new GameState(seed).Zone;
            var smith = Assert.Single(Folk(zone), o => o.Blueprint == "Blacksmith");
            var healer = Assert.Single(Folk(zone), o => o.Blueprint == "Apothecary");
            Assert.Single(zone.AllObjects(), o => o.Blueprint == "Anvil");
            Assert.InRange(zone.AllObjects().Count(o => o.Blueprint == "AlchemistTable"), 0, 1);
            Assert.All(zone.AllObjects().Where(o => o.Blueprint is "Workbench" or "Basket"), o => Assert.Equal(Factions.OfVillage(zone.WX, zone.WY), o.Owner));
            var rooms = VillageBuilder.Rooms(zone, elders: true);
            var (a, b) = (rooms.FindIndex(r => r.Contains((smith.X, smith.Y))), rooms.FindIndex(r => r.Contains((healer.X, healer.Y))));
            if (a < 0 || b < 0) { outside++; continue; }
            if (rooms.Count >= 4) Assert.NotEqual(a, b);
            // 藥師的藤籃 2～3，那一間是儲藏室再多 3～4；開店的比屋子多、木匠擠進同一間時，再多他的 1～2
            var shared = zone.Creatures.Any(o => o.Blueprint == "Carpenter" && rooms[b].Contains((o.X, o.Y)));
            Assert.InRange(rooms[b].SelectMany(p => zone.ObjectsAt(p.x, p.y)).Count(o => o.Blueprint == "Basket"), 2, shared ? 9 : 7);
            // 鐵匠那一間有他的工作台（跟木匠擠在一起時還有木匠的）
            Assert.InRange(rooms[a].SelectMany(p => zone.ObjectsAt(p.x, p.y)).Count(o => o.Blueprint == "Workbench"), 2, 5);
        }
        Assert.InRange(outside, 0, 4);
    }

    [Fact]
    public void 其他村的鐵匠與藥師_小聚落照維生方式再各加一些()
    {
        var others = Villages.Value.Where(v => !v.First).Select(v => Folk(v.Zone)).ToList();
        int villages = others.Count, smiths = others.Count(f => f.Any(o => o.Blueprint == "Blacksmith")), healers = others.Count(f => f.Any(o => o.Blueprint == "Apothecary"));
        Assert.True(villages > 100, $"{villages}");
        // R23：小聚落照維生方式配商人，草原等地多一位藥師、山地多一位鐵匠，比例比原本的兩成五高；高多少看世界上有多少那種地形
        Assert.InRange(smiths / (double)villages, 0.28, 0.43);
        Assert.InRange(healers / (double)villages, 0.29, 0.45);
    }

    [Fact]
    public void 鐵匠賣護甲武器_藥師賣繃帶草藥()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var smith = BagOf(GameObjectFactory.Create("Blacksmith", new Random(seed)));
            Assert.InRange(smith.Where(o => o.HasPart<Armor>() || o.HasPart<Shield>()).Sum(o => o.Count), 9, 11);
            Assert.All(new[] { "CopperDagger", "CopperBattleAxe", "CopperLongSword" }, b => Assert.Contains(smith, o => o.Blueprint == b));
            var healer = BagOf(GameObjectFactory.Create("Apothecary", new Random(seed)));
            Assert.InRange(healer.Single(o => o.Blueprint == "Bandage").Count, 9, 11);
            Assert.InRange(healer.Where(o => o.Category == "草藥").Sum(o => o.Count), 2, 5);
            Assert.DoesNotContain(healer, o => o.HasPart<Tonic>());
        }
        // 階級高的村子才有藥水
        Assert.Contains(Enumerable.Range(1, 40), s => BagOf(GameObjectFactory.Create("Apothecary", new Random(s), 3)).Any(o => o.HasPart<Tonic>()));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 肉販賣肉_皮匠賣皮件_各約兩成五_養豬的小聚落多一位肉販()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var meat = BagOf(GameObjectFactory.Create("Butcher", new Random(seed))).Where(o => o.HasPart<Food>()).ToList();
            Assert.InRange(meat.Sum(o => o.Count), 12, 18);
            Assert.All(meat, o => Assert.Contains("Meat", o.Blueprint));
            var leather = BagOf(GameObjectFactory.Create("Tanner", new Random(seed))).Where(o => o.HasPart<Armor>()).ToList();
            Assert.InRange(leather.Sum(o => o.Count), 8, 10);
            Assert.All(leather, o => Assert.Contains("皮", o.PlainName));
        }
        var all = Villages.Value.Select(v => Folk(v.Zone)).ToList();
        foreach (var (who, most) in new[] { ("Butcher", 0.42), ("Tanner", 0.33) })
        {
            Assert.All(all, f => Assert.True(f.Count(o => o.Blueprint == who) <= 1));
            Assert.InRange(all.Count(f => f.Any(o => o.Blueprint == who)) / (double)all.Count, 0.17, most);
        }
    }

    [Theory]
    [InlineData("Blacksmith", "鐵匠")]
    [InlineData("Apothecary", "藥師")]
    public void 鐵匠與藥師有自己的話(string blueprint, string job)
    {
        var g = new GameState(5);
        var o = Folk(g.Zone).Single(o => o.Blueprint == blueprint);
        Beside(g, o);
        var talk = new Conversation(g, o);
        Assert.EndsWith(job + "）", talk.Title);
        Assert.Contains(Person.Of(o).Name, talk.Text);
        talk.Options.Single(p => p.Label == "這些東西是哪裡來的？").Do();
        Assert.DoesNotContain("到處收的", talk.Text);
        talk.Options.Single(p => p.Label == "你是哪裡人？").Do();
        Assert.DoesNotContain("四處跑", talk.Text);
    }

    [Fact]
    public void 舊存檔的開局村補上鐵匠與藥師_有種族有名字_再存一次不會變多()
    {
        var g = new GameState(4);
        var old = Reload(g, root =>
        {
            foreach (var zone in root["Zones"]!.AsArray())
            {
                var objects = zone!["Objects"]!.AsArray();
                foreach (var o in objects.Where(o => (string?)o!["Blueprint"] is "Blacksmith" or "Apothecary" or "Workbench").ToList()) objects.Remove(o);
                foreach (var o in objects.Where(o => (string?)o!["Blueprint"] is "Villager" or "VillageElder"))
                {
                    var parts = o!["Parts"]!.AsArray();
                    parts.Remove(parts.Single(p => (string?)p!["Type"] == "Inventory"));
                }
            }
        });
        foreach (var back in new[] { old, Reload(old) })
        {
            Assert.All(new[] { "Blacksmith", "Apothecary" }, b => Assert.True(Assert.Single(Folk(back.Zone), o => o.Blueprint == b).HasPart<Species>()));
            // 鐵匠 2～3 張、木匠 1～2 張；木匠留在存檔裡，不會再來一個
            Assert.InRange(back.Zone.AllObjects().Count(o => o.Blueprint == "Workbench"), 3, 5);
        }
        Assert.NotEqual("", Person.Of(Folk(old.Zone).Single(o => o.Blueprint == "Blacksmith")).Name);
    }
}
