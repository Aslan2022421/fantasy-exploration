using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class RegionalTests
{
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
