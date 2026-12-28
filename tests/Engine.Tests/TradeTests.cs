using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V3 價格與規則：係數與價格、差額取整、以物易物與錢幣、不能賣、能交易的人、成交搬東西與存檔
public class TradeTests
{
    public TradeTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static GameObject Make(string blueprint, int count = 1)
    {
        var o = GameObjectFactory.Create(blueprint);
        if (count > 1) o.GetPart<Stacker>()!.Count = count;
        return o;
    }

    // 冒險者旁邊一位空的商人（貨清掉，由測試自己放）
    private static GameObject TraderAt(GameState g)
    {
        var (dx, dy) = TestData.FreeDir(g);
        var t = GameObjectFactory.Create("Merchant", new Random(1));
        t.GetPart<Inventory>()!.Objects.Clear();
        g.Zone.Add(t, g.Player.X + dx, g.Player.Y + dy);
        return t;
    }

    private static void AddCoins(GameState g, GameObject holder, int count)
    {
        if (count <= 0) return;
        holder.GetPart<Inventory>()!.Add(Make("Coin", count));
    }

    [Theory]
    [InlineData(13, 0.21, 119)]
    [InlineData(16, 0.35, 71)]
    [InlineData(20, 0.49, 51)]
    public void 魅力的交易係數與青銅戰斧買價(int charisma, double factor, int price)
    {
        var g = Quiet(2);
        g.Player.GetStat(Stats.Charisma)!.BaseValue = charisma;
        Assert.Equal(factor, g.TradeFactor(), 6);
        var sword = Make("BronzeBattleAxe");
        Assert.Equal(25, sword.ValueEach);
        Assert.Equal(price, GameState.RoundTradeBalance(g.BuyPrice(sword)));
    }

    [Fact]
    public void 賣價照係數_錢幣兩邊都照原價()
    {
        var g = Quiet(3);
        var sword = Make("BronzeBattleAxe");
        Assert.Equal(25 * 0.35, g.SellPrice(sword), 6);
        var coin = Make("Coin");
        Assert.Equal((1.0, 1.0), (g.BuyPrice(coin), g.SellPrice(coin)));
    }

    [Theory]
    [InlineData(3.2, 4)]
    [InlineData(0.3, 1)]
    [InlineData(9.5, 10)]
    [InlineData(-3.2, -3)]
    [InlineData(-0.5, 0)]
    [InlineData(-9.5, -9)]
    [InlineData(10.4, 10)]
    [InlineData(10.5, 11)]
    [InlineData(-10.5, -11)]
    [InlineData(12.4, 12)]
    [InlineData(-12.4, -12)]
    [InlineData(10.0, 10)]
    [InlineData(3.0, 4)]
    public void 差額取整_小於10往上取整_10以上四捨五入(double diff, int expected) =>
        Assert.Equal(expected, GameState.RoundTradeBalance(diff));

    // 係數最高 0.95：亞麻 4＋木材 0.75＝4.75，買價剛好 5 枚
    [Fact]
    public void 日常的貨剛好整數不多收_裝備照舊()
    {
        var g = Quiet(4);
        g.Player.GetStat(Stats.Charisma)!.BaseValue = 40;
        Assert.Equal(0.95, g.TradeFactor(), 6);
        var none = Array.Empty<(GameObject, int)>();
        var (flax, wood) = (Make("Flax"), Make("OakWood"));
        Assert.Equal(5, g.TradeBalance(new[] { (flax, 1), (wood, 1) }, none));
        // 不是整數的照舊往上取整
        Assert.Equal(1, g.TradeBalance(new[] { (wood, 1) }, none));
        var knife = Make("BronzeDagger");
        knife.GetPart<Commerce>()!.Value = 4.75;
        Assert.Equal(6, g.TradeBalance(new[] { (knife, 1) }, none));
        // 混了裝備就照裝備的算法
        knife.GetPart<Commerce>()!.Value = 0.95;
        Assert.Equal(7, g.TradeBalance(new[] { (flax, 1), (wood, 1), (knife, 1) }, none));
    }

    // 規格列的日常的貨都有標籤，裝備沒有
    [Fact]
    public void 日常的貨有標籤()
    {
        foreach (var b in new[] { "OakWood", "Coal", "CopperOre", "TinOre", "IronOre", "SilverOre", "Yarrow", "Mint", "Aloe", "Lemongrass", "Flax", "Banana", "FishMeat", "ReedRoot", "BronzeIngot", "IronIngot", "SteelIngot" })
            Assert.True(Make(b).HasTag(GameState.EverydayTag), b);
        foreach (var b in new[] { "BronzeDagger", "Potion", "Torch", "CuredLeather" }) Assert.False(Make(b).HasTag(GameState.EverydayTag), b);
    }

    // 商人的貨帶著補貨標記，存檔寫自己一份標籤，舊存檔裡沒有 Everyday
    [Fact]
    public void 舊存檔的貨讀進來補上日常的標籤()
    {
        var g = Quiet(4);
        var wood = Make("OakWood", 3);
        wood.Tags[Restocker.StockTag] = "1";
        wood.Tags.Remove(GameState.EverydayTag);
        g.Bag.Add(wood);
        var back = ConditionTests.Reload(g).Bag.Objects.Single(o => o.Blueprint == "OakWood");
        Assert.True(back.HasTag(GameState.EverydayTag));
        Assert.Equal(GameObjectFactory.Create("OakWood").Tags[GameState.EverydayTag], back.Tags[GameState.EverydayTag]);
    }

    [Fact]
    public void 一疊只賣幾個_剩下的留著()
    {
        var g = Quiet(4);
        var trader = TraderAt(g);
        g.Bag.Add(Make("WoodenArrow", 10)); // 開局有 20 支，併成一疊 30 支
        var arrows = Assert.Single(g.Bag.Objects, o => o.Blueprint == "WoodenArrow");
        Assert.Equal(30, arrows.Count);
        Assert.True(g.Trade(trader, Array.Empty<(GameObject, int)>(), new[] { (arrows, 3) }));
        Assert.Equal(27, Assert.Single(g.Bag.Objects, o => o.Blueprint == "WoodenArrow").Count);
        Assert.Equal(3, Assert.Single(trader.GetPart<Inventory>()!.Objects, o => o.Blueprint == "WoodenArrow").Count);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 冒險者錢幣不夠不成交_寫還差幾枚()
    {
        var g = Quiet(5);
        var trader = TraderAt(g);
        var sword = Make("BronzeBattleAxe");
        trader.GetPart<Inventory>()!.Add(sword);
        AddCoins(g, g.Player, 10);
        Assert.False(g.Trade(trader, new[] { (sword, 1) }, Array.Empty<(GameObject, int)>()));
        Assert.Equal("你的錢幣不夠，還差 61 枚。", g.Log[^1]);
        Assert.Contains(sword, trader.GetPart<Inventory>()!.Objects);
        Assert.Equal(10, g.Coins);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 對方錢幣不夠_要先答應_只收到他有的()
    {
        var g = Quiet(6);
        var trader = TraderAt(g);
        var sword = Make("BronzeBattleAxe");
        g.Bag.Add(sword); // 賣 8.75 → 差額 -8（對方要付 8 枚）
        Assert.False(g.Trade(trader, Array.Empty<(GameObject, int)>(), new[] { (sword, 1) }));
        Assert.Contains(sword, g.Bag.Objects);
        Assert.Empty(trader.GetPart<Inventory>()!.Objects.Where(o => !o.HasTag("Currency")));
        Assert.True(g.Trade(trader, Array.Empty<(GameObject, int)>(), new[] { (sword, 1) }, acceptShortPayer: true));
        Assert.Contains("收了 0 枚錢幣", g.Log[^1]);
        Assert.Equal(0, g.Coins);
        Assert.Contains(sword, trader.GetPart<Inventory>()!.Objects);
    }

    [Fact]
    public void 買賣前後兩邊的東西與錢幣總數不變()
    {
        var g = Quiet(7);
        var trader = TraderAt(g);
        var traderBag = trader.GetPart<Inventory>()!;
        var sword = Make("BronzeBattleAxe");
        traderBag.Add(sword);
        AddCoins(g, trader, 50);
        AddCoins(g, g.Player, 100);
        int TotalCoins() => g.Coins + GameState.CoinsOf(trader);
        int TotalItems() => g.Bag.Objects.Count(o => !o.HasTag("Currency")) + traderBag.Objects.Count(o => !o.HasTag("Currency"));
        var (coins, items) = (TotalCoins(), TotalItems());
        Assert.True(g.Trade(trader, new[] { (sword, 1) }, Array.Empty<(GameObject, int)>()));
        // 買價 71：冒險者 29、對方 121
        Assert.Equal((29, 121), (g.Coins, GameState.CoinsOf(trader)));
        Assert.Equal((coins, items), (TotalCoins(), TotalItems()));
        Assert.Contains(sword, g.Bag.Objects);
        // 再賣回去：賣價 8.75 → 差額 -8，冒險者收 8 枚
        Assert.True(g.Trade(trader, Array.Empty<(GameObject, int)>(), new[] { (sword, 1) }));
        Assert.Equal((37, 113), (g.Coins, GameState.CoinsOf(trader)));
        Assert.Equal((coins, items), (TotalCoins(), TotalItems()));
    }

    [Fact]
    public void 買下來的貨清掉Stock_跟身上一樣的併成一疊()
    {
        var g = Quiet(8);
        var trader = TraderAt(g);
        var stock = Make("BronzeBattleAxe");
        stock.Tags[Restocker.StockTag] = "1";
        stock.GetPart<Physics>()!.Owner = "Village:1.1";
        trader.GetPart<Inventory>()!.Add(stock);
        var mine = Make("BronzeBattleAxe");
        g.Bag.Add(mine);
        AddCoins(g, g.Player, 200);
        Assert.True(g.Trade(trader, new[] { (stock, 1) }, Array.Empty<(GameObject, int)>()));
        var pile = Assert.Single(g.Bag.Objects, o => o.Blueprint == "BronzeBattleAxe");
        Assert.Equal(2, pile.Count);
        Assert.False(pile.HasTag(Restocker.StockTag));
        Assert.Equal("", pile.Owner);
    }

    [Fact]
    public void 撿起商人掉的貨_跟身上一樣的併成一疊()
    {
        var g = Quiet(8);
        g.Bag.Add(Make("BronzeBattleAxe"));
        var dropped = Make("BronzeBattleAxe");
        dropped.Tags[Restocker.StockTag] = "1";
        g.Zone.Add(dropped, g.Player.X, g.Player.Y);
        g.PickUp(dropped);
        Assert.Equal(2, Assert.Single(g.Bag.Objects, o => o.Blueprint == "BronzeBattleAxe").Count);
    }

    // 錢幣也列在畫面上，可以當成東西選；選了的不能再拿來付差額
    [Theory]
    [InlineData(65, 6)]
    [InlineData(71, 0)]
    public void 錢幣當東西交出去_不能再算進付得起的錢(int coins, int missing)
    {
        var g = Quiet(5);
        var trader = TraderAt(g);
        var sword = Make("BronzeBattleAxe"); // 買價 71.4
        trader.GetPart<Inventory>()!.Add(sword);
        AddCoins(g, g.Player, coins);
        var mine = g.Bag.Objects.Single(o => o.HasTag("Currency"));
        var (buy, sell) = (new[] { (sword, 1) }, new[] { (mine, 10) });
        Assert.Equal(missing, g.CoinsShort(buy, sell));
        Assert.Equal(missing == 0, g.Trade(trader, buy, sell));
        Assert.Equal(missing == 0 ? 0 : coins, g.Coins);
        Assert.Equal(missing == 0 ? 71 : 0, GameState.CoinsOf(trader));
    }

    [Fact]
    public void 對方的錢幣被選走了_剩下的才算付得起()
    {
        var g = Quiet(6);
        var trader = TraderAt(g);
        AddCoins(g, trader, 20);
        var coins = trader.GetPart<Inventory>()!.Objects.Single();
        var swords = Make("BronzeBattleAxe", 4); // 賣 35
        g.Bag.Add(swords);
        var (buy, sell) = (new[] { (coins, 15) }, new[] { (swords, 4) });
        Assert.Equal(-20, g.TradeBalance(buy, sell));
        Assert.False(g.Trade(trader, buy, sell));
        Assert.True(g.Trade(trader, buy, sell, acceptShortPayer: true));
        Assert.Equal((20, 0), (g.Coins, GameState.CoinsOf(trader)));
        Assert.Contains("收了 5 枚錢幣", g.Log[^1]);
    }

    [Fact]
    public void 賣掉的東西不再標記重要()
    {
        var g = Quiet(6);
        var trader = TraderAt(g);
        AddCoins(g, trader, 50);
        var swords = Make("BronzeBattleAxe", 2);
        g.Bag.Add(swords);
        g.SetImportant(swords, true);
        Assert.True(g.Trade(trader, Array.Empty<(GameObject, int)>(), new[] { (swords, 1) }));
        Assert.True(swords.IsImportant); // 留著的那一把照舊
        Assert.True(g.Trade(trader, Array.Empty<(GameObject, int)>(), new[] { (swords, 1) }));
        // 賣過去的兩把併成一疊
        var sold = Assert.Single(trader.GetPart<Inventory>()!.Objects, o => o.Blueprint == "BronzeBattleAxe");
        Assert.Equal((2, false), (sold.Count, sold.IsImportant));
    }

    [Fact]
    public void 買到太重照樣成交並寫走不動()
    {
        var g = Quiet(9);
        var trader = TraderAt(g);
        var club = Make("Club");
        club.GetPart<Physics>()!.Weight = 500;
        trader.GetPart<Inventory>()!.Add(club);
        AddCoins(g, g.Player, 10);
        Assert.True(g.Trade(trader, new[] { (club, 1) }, Array.Empty<(GameObject, int)>()));
        Assert.True(g.Player.IsOverburdened);
        Assert.Equal("你帶的東西太重，走不動了。", g.Log[^1]);
    }

    [Fact]
    public void 能交易的人_敵對正在打鬥_沒有東西或NoTrade不能交易()
    {
        var g = Quiet(10);
        var trader = TraderAt(g);
        Assert.True(g.CanTrade(trader, out var reason));
        Assert.Equal("", reason);
        TestData.SetHostile(trader, true);
        Assert.False(g.CanTrade(trader, out reason));
        Assert.Equal("商人正在打鬥，沒空交易。", reason);
        TestData.SetHostile(trader, false);
        trader.Tags["NoTrade"] = "1";
        Assert.False(g.CanTrade(trader, out reason));
        trader.Tags.Remove("NoTrade");
        // 太遠
        g.Zone.TryMove(trader, 1, 1);
        Assert.False(g.CanTrade(trader, out reason));
        // 會說話但沒有東西可以交易（剛做出來的村民身上是空的）
        var villager = GameObjectFactory.Create("Villager");
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(villager, g.Player.X + dx, g.Player.Y + dy);
        Assert.False(g.CanTrade(villager, out _));
    }

    [Fact]
    public void 不能賣任務物品_裝備中的_裡面有東西的箱子()
    {
        var g = Quiet(11);
        var quest = Make("QuestItem");
        g.Bag.Add(quest);
        Assert.False(g.CanSell(quest));
        Assert.False(g.CanSell(g.Body.In("RightHand")!));
        var chest = Make("Chest");
        g.Bag.Add(chest);
        chest.GetPart<Inventory>()!.Add(Make("Club"));
        Assert.False(g.CanSell(chest));
        var empty = Make("Chest");
        empty.GetPart<Inventory>()!.Objects.Clear();
        g.Bag.Add(empty);
        Assert.True(g.CanSell(empty));
        Assert.True(g.CanSell(Make("Club")) == false); // 不在背包裡
    }

    [Fact]
    public void 交易後兩邊背包存檔讀檔原樣回來()
    {
        var g = Quiet(12);
        var trader = TraderAt(g);
        var sword = Make("BronzeBattleAxe");
        sword.Tags[Restocker.StockTag] = "1";
        trader.GetPart<Inventory>()!.Add(sword);
        AddCoins(g, trader, 30);
        AddCoins(g, g.Player, 100);
        Assert.True(g.Trade(trader, new[] { (sword, 1) }, Array.Empty<(GameObject, int)>()));
        var path = Path.Combine(Path.GetTempPath(), $"fe-trade-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal(29, back.Coins);
            Assert.Contains(back.Bag.Objects, o => o.Blueprint == "BronzeBattleAxe");
            var t2 = back.Zone.AllObjects().Single(o => o.Blueprint == "Merchant");
            Assert.Equal(101, GameState.CoinsOf(t2));
            Assert.DoesNotContain(t2.GetPart<Inventory>()!.Objects, o => o.Blueprint == "BronzeBattleAxe");
        }
        finally { File.Delete(path); }
    }
}
