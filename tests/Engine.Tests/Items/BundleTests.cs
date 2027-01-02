using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class BundleTests
{
    [Fact]
    public void 拆買湊成一捆_拆賣剩不到一捆()
    {
        TestData.Load();
        var g = new GameState(1, openField: true);
        var herb = g.Bag.Add(GameObjectFactory.Create("Mint"));
        herb.GetPart<Stacker>()!.Count = 11;
        int before = g.Player.CarriedWeight;
        Assert.Equal(before + 1, GameState.WeightAfterTrade(g.Player, [(GameObjectFactory.Create("Mint"), 1)], []));
        herb.GetPart<Stacker>()!.Count = 12;
        Assert.Equal(before, GameState.WeightAfterTrade(g.Player, [], [(herb, 1)]));
    }

    [Theory]
    [InlineData("WoodenArrow", 12)]
    [InlineData("IronArrow", 8)]
    [InlineData("Yarrow", 12)]
    [InlineData("Flax", 12)]
    [InlineData("ReedRoot", 12)]
    [InlineData("Agate", 10)]
    [InlineData("ColdBerryJam", 5)]
    public void 湊滿一捆才算重(string id, int size)
    {
        TestData.Load();
        var o = GameObjectFactory.Create(id);
        var pile = o.GetPart<Stacker>()!;
        pile.Count = size - 1;
        Assert.Equal(0, o.Weight);
        pile.Count++;
        Assert.Equal(1, o.Weight);
        if (id == "Flax") Assert.Equal(1, o.Value, 8);
        pile.Count += size + 1;
        Assert.Equal(2, o.Weight);
    }
}
