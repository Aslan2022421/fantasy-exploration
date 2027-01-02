using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class RegionalTests
{
    [Theory]
    [InlineData(0, "照原價")]
    [InlineData(0.256, "比原價貴 3 成")]
    [InlineData(0.01, "比原價貴一點")]
    [InlineData(-0.2, "比原價便宜 2 成")]
    public void 貴或便宜寫成幾成(double change, string text) => Assert.Equal(text, GameState.Compared(change));

    [Fact]
    [Trait("Speed", "Slow")]
    public void 糧食缺口補滿後買回又缺()
    {
        TestData.Load();
        var seed = Enumerable.Range(0, 200).First(i => new ZoneManager(i).Cards.Nations.Any(n => n.But.Id == "empty" && n.Village != null));
        var g = new GameState(seed);
        var home = g.World.Cards.Nations.First(n => n.But.Id == "empty" && n.Village != null).Village!.Value;
        g.GoTo(home.x, home.y);
        var food = GameObjectFactory.Create("Wheat");
        Assert.Equal(1.6, g.Surcharge(food));
        Assert.NotNull(g.ShortageNews());
        var trader = ConditionTests.Put(g, "Villager", 1, 0, hostile: false);
        trader.GetPart<Inventory>()!.Add(GameObjectFactory.Create("Coin"));
        food.GetPart<Stacker>()!.Count = 135;
        g.Bag.Add(food);
        Assert.True(g.Trade(trader, [], [(food, 135)], true));
        Assert.Equal(0, g.Surcharge(food));
        var back = ConditionTests.Reload(g);
        Assert.Equal(0, back.Surcharge(food));
        var coins = GameObjectFactory.Create("Coin");
        coins.GetPart<Stacker>()!.Count = 500;
        g.Bag.Add(coins);
        var stack = trader.GetPart<Inventory>()!.Objects.First(o => o.Blueprint == "Wheat" && o.Count >= 135);
        Assert.True(g.Trade(trader, [(stack, 1)], []));
        Assert.Equal(.1, g.Surcharge(food));
    }

    [Theory]
    [InlineData(.3, 45, .2)]
    [InlineData(.8, 67.5, .4)]
    [InlineData(1.6, 135, 0)]
    public void 缺貨每成一級(double peak, double supplied, double expected)
    {
        Assert.Equal(expected, GameState.Premium(peak, supplied), 8);
        Assert.Equal(peak, GameState.Premium(peak, 0), 8);
        Assert.Equal(0, GameState.Premium(peak, 140));
    }

    [Fact]
    public void 當地貨不重複備滿_採集半量與三十天回復()
    {
        TestData.Load();
        var g = new GameState(3);
        var lots = g.Harvested;
        lots.Change("Wood", g.TurnsSurvived, GameState.HarvestRecovery, 340);
        Assert.Equal(.25, g.CapFactor("Wood"));
        Assert.Equal(0, lots.At("Wood", g.TurnsSurvived + GameState.HarvestRecovery, GameState.HarvestRecovery));
        var town = g.World.Villages.First(p => VillageTrades.ProductHere(g.World, p.x, p.y) != null);
        g.GoTo(town.x, town.y);
        var shop = g.Zone.Creatures.First(o => o.Blueprint == "Merchant" || o.IsTrader);
        g.PrepareStock(shop);
        int Count() => shop.GetPart<Inventory>()!.Objects.Sum(o => o.Count);
        var before = Count();
        g.PrepareStock(shop);
        Assert.Equal(before, Count());
    }

    [Fact]
    public void 收滿後每多四分之一跌一成_六千回合回復()
    {
        var lots = new RecentAmounts();
        lots.Change("Wood", 5, 6000, 75);
        Assert.Equal(0.1, GameState.Markdown(lots.At("Wood", 5, 6000), 60));
        Assert.Equal(37.5, lots.At("Wood", 3005, 6000));
        Assert.Equal(0, lots.At("Wood", 6005, 6000));
    }

    [Fact]
    public void 收購量與採集量存讀後保留_倒著買回同價()
    {
        TestData.Load();
        var g = new GameState(3);
        var wood = GameObjectFactory.Create("Wood");
        g.Harvested.Change("Mint", g.TurnsSurvived, GameState.HarvestRecovery, 180);
        var p = g.TradingTown!.Home;
        var key = $"{p.x},{p.y}/Wood";
        double sold = g.TradeTotal([(wood, 150)], null, false);
        g.SoldGoods.Change(key, g.TurnsSurvived, GameState.MarketRecovery, 300);
        var back = ConditionTests.Reload(g);
        Assert.Equal(0.25, back.CapFactor("Mint"));
        Assert.Equal(300, back.Received("Wood"));
        Assert.Equal(sold, back.TradeTotal([(wood, 150)], null, true), 6);
    }

    [Fact]
    public void 一磅麥子運五格加兩成_當地無運雜費()
    {
        Assert.Equal(1.2, GameState.RegionalPrice(1, 1, 1500), 8);
        Assert.Equal(1, GameState.RegionalPrice(1, 1, 0));
        Assert.Equal(0.35, GameState.RegionalPrice(1, 1, 0, -2));
        Assert.Equal(-10, GameState.RoundTradeBalance(-10.99, true));
        Assert.Equal(11, GameState.RoundTradeBalance(10.01, true));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 產地不變更原價也不開新區()
    {
        TestData.Load();
        var g = new GameState(3);
        var count = g.World.Zones.Count;
        foreach (var id in new[] { "Wheat", "FishMeat", "Wood", "IronOre" })
        {
            var o = GameObjectFactory.Create(id);
            var basis = o.ValueEach;
            Assert.Equal(g.BuyPrice(o), g.SellPrice(o));
            Assert.Equal(basis, o.ValueEach);
            foreach (var p in g.World.Villages.Where(p => g.Produces(p, id)).Take(1))
                Assert.Equal(0, g.FreightTurns(p, id));
        }
        Assert.Equal(count, g.World.Zones.Count);
    }
}
