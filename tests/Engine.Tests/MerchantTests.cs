using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V2 商人：藍圖、開局村一定有、其他村約 30%、站在非村長家的門外、補貨、舊存檔補人、存檔讀檔
public class MerchantTests
{
    public MerchantTests() => TestData.Load();

    // 把區裡的生物清掉（留商人），測商人時不會被打斷
    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player && o.Blueprint != "Merchant").ToList()) g.Zone.Remove(o);
        TestData.NeverTired(g);
        g.Actions.VaryEnergy = false;
        return g;
    }

    [Fact]
    public void 商人藍圖照規格()
    {
        var m = GameObjectFactory.Create("Merchant", new Random(1));
        var r = m.GetPart<Render>()!;
        Assert.Equal(("商人", DfColor.Yellow), (r.DisplayName, r.Color));
        Assert.Equal("U", r.RenderString);
        Assert.False(m.GetPart<Brain>()!.Wanders);
        Assert.False(m.GetPart<Brain>()!.Calm);
        Assert.NotNull(m.GetPart<Inventory>());
        Assert.False(m.GetPart<Talker>()!.QuestGiver);
        Assert.Equal("背著大包袱的商人，每樣東西都繫了價牌。", m.Description);
        Assert.Equal(15, m.GetStat(Stats.Hitpoints)!.BaseValue);
        var restocker = m.GetPart<Restocker>()!;
        Assert.Equal(("Wares", 6000), (restocker.Table, restocker.Interval));
        Assert.NotEmpty(m.GetPart<Inventory>()!.Objects);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 開局村一定有商人而且帶貨()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var g = new GameState(seed);
            var merchant = Assert.Single(g.Zone.AllObjects(), o => o.Blueprint == "Merchant");
            var bag = merchant.GetPart<Inventory>()!.Objects;
            Assert.NotEmpty(bag);
            Assert.All(bag, o => Assert.True(o.HasTag(Restocker.StockTag)));
            Assert.Contains(bag, o => o.HasTag("Currency"));
        }
    }

    [Fact]
    public void 商人在一間不是村長家的屋子裡()
    {
        var inside = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            var g = new GameState(seed);
            var merchant = g.Zone.AllObjects().Single(o => o.Blueprint == "Merchant");
            var chest = g.Zone.AllObjects().Single(o => o.Blueprint == "Chest");
            if (!Wood(g.Zone, merchant.X, merchant.Y)) continue;
            inside++;
            // 走木地板走不到村長的箱子
            var seen = new HashSet<(int, int)> { (merchant.X, merchant.Y) };
            var queue = new Queue<(int x, int y)>();
            queue.Enqueue((merchant.X, merchant.Y));
            while (queue.TryDequeue(out var at))
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    if (Wood(g.Zone, at.x + dx, at.y + dy) && seen.Add((at.x + dx, at.y + dy))) queue.Enqueue((at.x + dx, at.y + dy));
            Assert.DoesNotContain((chest.X, chest.Y), seen);
        }
        // 1% 在屋外
        Assert.InRange(inside, 18, 20);
    }

    private static bool Wood(Zone z, int x, int y) => Zone.Inside(x, y) && z.ObjectsAt(x, y).Any(o => o.Blueprint == "WoodFloor");

    [Fact]
    [Trait("Speed", "Slow")]
    public void 其他村的商人比例約三成()
    {
        int villages = 0, withMerchant = 0;
        for (var seed = 0; seed < 10; seed++)
        {
            var zm = new ZoneManager(seed);
            // 做買賣的村子一定有商人，另外測（CardEffectTests）
            foreach (var (wx, wy) in zm.Villages.Skip(1).Where(v => zm.Cards!.Village(v.x, v.y)!.Place.Id != "market"))
            {
                var z = zm.GetZone(wx, wy, Zone.SurfaceZ);
                villages++;
                if (z.AllObjects().Any(o => o.Blueprint == "Merchant")) withMerchant++;
            }
        }
        var ratio = (double)withMerchant / villages;
        Assert.True(villages > 100);
        Assert.InRange(ratio, 0.2, 0.4);
    }

    [Fact]
    public void 滿6000回合而且冒險者在同一區才補貨_清舊留新_留下賣的與重要的()
    {
        var g = Quiet(2);
        // 只留商人，把他搬到冒險者旁邊
        var merchant = g.Zone.AllObjects().Single(o => o.Blueprint == "Merchant");
        var (dx, dy) = TestData.FreeDir(g);
        foreach (var o in g.Zone.ObjectsAt(g.Player.X + dx, g.Player.Y + dy).Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
        g.Zone.TryMove(merchant, g.Player.X + dx, g.Player.Y + dy);
        var bag = merchant.GetPart<Inventory>()!;
        var stock = bag.Objects.Where(o => o.HasTag(Restocker.StockTag)).ToList();
        Assert.NotEmpty(stock);
        // 玩家賣給他的（沒有 Stock）和標記重要的舊貨
        var sold = GameObjectFactory.Create("BronzeBattleAxe");
        bag.Add(sold);
        var kept = stock[0];
        kept.Tags["Important"] = "1";
        var restocker = merchant.GetPart<Restocker>()!;

        // 不滿 6000 回合不補
        g.Wait();
        Assert.Contains(sold, bag.Objects);
        Assert.All(stock, o => Assert.Contains(o, bag.Objects));

        // 過 6000 回合（PassAlone 只對冒險者送回合結束，商人靠下一次等待的回合結束觸發）
        g.Actions.PassAlone(g.Player, 6000, ActionManager.ActionCost);
        g.Wait();
        Assert.Contains(kept, bag.Objects);
        Assert.Contains(sold, bag.Objects);
        Assert.All(bag.Objects.Where(o => o != kept && o != sold), o => Assert.True(o.HasTag(Restocker.StockTag)));
        Assert.Contains(bag.Objects, o => o != kept && o != sold && o.HasTag("Currency"));
        Assert.Contains($"{merchant.Name}補了新的貨。", g.Log);
        Assert.Equal((int)g.Actions.Turns, restocker.LastTurn);
    }

    [Fact]
    public void 很晚才第一次見到的商人_從那時候開始算補貨()
    {
        var g = Quiet(2);
        g.Zone.Remove(g.Zone.AllObjects().Single(o => o.Blueprint == "Merchant"));
        g.Actions.PassAlone(g.Player, 7000, ActionManager.ActionCost);
        var (dx, dy) = TestData.FreeDir(g);
        var merchant = GameObjectFactory.Create("Merchant", new Random(1));
        g.Zone.Add(merchant, g.Player.X + dx, g.Player.Y + dy);
        var before = merchant.GetPart<Inventory>()!.Objects.ToList();
        g.Wait();
        Assert.Equal(before, merchant.GetPart<Inventory>()!.Objects);
        Assert.DoesNotContain($"{merchant.Name}補了新的貨。", g.Log);
        Assert.Equal((int)g.Actions.Turns, merchant.GetPart<Restocker>()!.LastTurn);
    }

    [Fact]
    public void 冒險者不在同一區不補貨()
    {
        var g = Quiet(3);
        var merchant = g.Zone.AllObjects().Single(o => o.Blueprint == "Merchant");
        var restocker = merchant.GetPart<Restocker>()!;
        var bag = merchant.GetPart<Inventory>()!;
        restocker.LastTurn = (int)g.Actions.Turns - 6000;
        var village = g.Zone;
        var before = bag.Objects.Select(o => o.GetHashCode()).ToList();
        g.GoTo(village.WX + 1, village.WY);
        Assert.NotSame(village, g.Zone);
        var seg = g.Actions.Segments;
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.True(g.Actions.Segments > seg);
        // 商人在別區，冒險者等了好幾回合還是沒補貨、沒寫訊息
        Assert.Equal(before, bag.Objects.Select(o => o.GetHashCode()).ToList());
        Assert.DoesNotContain($"{merchant.Name}補了新的貨。", g.Log);
    }

    [Fact]
    public void 讀第19版以前的存檔_開局村沒有商人就補一位()
    {
        var g = Quiet(4);
        var merchant = g.Zone.AllObjects().Single(o => o.Blueprint == "Merchant");
        g.Zone.Remove(merchant);
        var path = Path.Combine(Path.GetTempPath(), $"fe-merchant-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var json = File.ReadAllText(path);
            File.WriteAllText(path, json.Replace($"\"FormatVersion\":{SaveGame.FormatVersion}", "\"FormatVersion\":19"));
            var back = SaveGame.Load(path);
            Assert.NotNull(back);
            var added = Assert.Single(back!.Zone.AllObjects(), o => o.Blueprint == "Merchant");
            Assert.NotEmpty(added.GetPart<Inventory>()!.Objects);
            // 第 20 版沒有商人就不補（死了就死了）
            File.WriteAllText(path, json);
            var same = SaveGame.Load(path)!;
            Assert.DoesNotContain(same.Zone.AllObjects(), o => o.Blueprint == "Merchant");
        }
        finally { File.Delete(path); }
    }

    // R4：重要地點寫的「賣什麼」：商人、工匠、市集攤販都有一句；一般村民不是開店的人
    [Fact]
    public void 開店的人名字後面寫賣什麼()
    {
        foreach (var name in new[] { "Merchant", "Blacksmith", "Apothecary", "Butcher", "Tanner", "Carpenter",
                     "MarketFruit", "MarketBooks", "MarketFish", "MarketShoes", "MarketHats", "MarketGloves", "MarketCloaks", "MarketArmor", "MarketHerder" })
        {
            var o = GameObjectFactory.Create(name);
            Assert.True(o.IsTrader, name);
            Assert.NotEqual("", ShopKind.Of(o).Sells);
        }
        Assert.False(GameObjectFactory.Create("Villager").IsTrader);
        Assert.Contains("藥草", ShopKind.Of(GameObjectFactory.Create("Apothecary")).Sells);
    }

    [Fact]
    public void 商人與貨存檔讀檔原樣回來()
    {
        var g = Quiet(5);
        var merchant = g.Zone.AllObjects().Single(o => o.Blueprint == "Merchant");
        var before = merchant.GetPart<Inventory>()!.Objects.Select(o => (o.Blueprint, o.Count)).OrderBy(p => p.Blueprint).ToList();
        var path = Path.Combine(Path.GetTempPath(), $"fe-merchant-save-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var m2 = Assert.Single(back.Zone.AllObjects(), o => o.Blueprint == "Merchant");
            Assert.Equal((merchant.X, merchant.Y), (m2.X, m2.Y));
            Assert.NotNull(m2.GetPart<Restocker>());
            Assert.Equal(before, m2.GetPart<Inventory>()!.Objects.Select(o => (o.Blueprint, o.Count)).OrderBy(p => p.Blueprint).ToList());
            Assert.All(m2.GetPart<Inventory>()!.Objects, o => Assert.True(o.HasTag(Restocker.StockTag)));
        }
        finally { File.Delete(path); }
    }
}
