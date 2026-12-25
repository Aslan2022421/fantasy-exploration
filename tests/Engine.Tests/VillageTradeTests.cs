using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村民身上的東西與行業（data/populations/Village.xml、VillageTrades）
public class VillageTradeTests
{
    public VillageTradeTests() => TestData.Load();

    private static List<GameObject> Folk(Zone z) => z.AllObjects().Where(o => o.HasPart<Talker>()).ToList();
    private static List<GameObject> BagOf(GameObject o) => o.GetPart<Inventory>()!.Objects;

    // 幾個世界的每一個村莊
    private static IEnumerable<(Zone Zone, string Land)> Villages(int seeds) => Enumerable.Range(1, seeds).SelectMany(seed =>
    {
        var zm = new ZoneManager(seed);
        return zm.Villages.Select(v => (zm.GetZone(v.x, v.y, Zone.SurfaceZ), zm.TerrainAt(v.x, v.y)));
    });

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
        foreach (var (zone, land) in Villages(4))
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
}
