using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class RegionalTests
{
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
