using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class BarterTests
{
    [Fact]
    [Trait("Speed", "Slow")]
    public void 當地貨抵價先試算_確認後成交_日誌保留報價日期()
    {
        TestData.Load();
        var g = new GameState(3);
        var town = g.World.Villages.First(p => VillageTrades.Watered(g.World, p.x, p.y));
        g.GoTo(town.x, town.y);
        var merchant = ConditionTests.Put(g, "Merchant", 1, 0, hostile: false);
        var fish = GameObjectFactory.Create("FishMeat");
        fish.GetPart<Stacker>()!.Count = 100;
        merchant.GetPart<Inventory>()!.Add(fish);
        var ore = GameObjectFactory.Create("IronOre");
        ore.GetPart<Stacker>()!.Count = 5;
        g.Bag.Add(ore);
        g.RememberPrices(merchant);
        var offer = g.BarterOffer(merchant, [], [(ore, 5)]);
        Assert.Equal(100, fish.Count);
        Assert.Equal(fish, Assert.Single(offer).Item);
        Assert.True(g.TradeBalance(offer, [(ore, 5)], merchant) <= 0);
        Assert.True(g.Trade(merchant, offer, [(ore, 5)], true));
        Assert.True(fish.Count < 100);
        var back = ConditionTests.Reload(g);
        Assert.Equal(g.SeenPrices.Values.OrderBy(p => p.Goods), back.SeenPrices.Values.OrderBy(p => p.Goods));
        Assert.Contains(back.SeenPrices.Values, p => p.Goods == "魚肉" && p.Ticks == g.Now.Ticks);
    }
}
