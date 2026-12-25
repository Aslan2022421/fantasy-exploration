using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 付錢請鐵匠修（GameState.Repairing）
public class RepairTests
{
    public RepairTests() => TestData.Load();

    private static (GameState g, GameObject smith) Shop(int coins)
    {
        var g = ConditionTests.Field();
        var smith = ConditionTests.Put(g, "Blacksmith", 1, 0, hostile: false);
        g.Bag.Objects.Clear();
        if (coins > 0) Give(g, "Coin", coins);
        return (g, smith);
    }

    private static GameObject Give(GameState g, string blueprint, int count = 1)
    {
        var o = GameObjectFactory.Create(blueprint);
        if (count > 1) o.GetPart<Stacker>()!.Count = count;
        return g.Bag.Add(o);
    }

    private static void Break(GameObject o) => Assert.True(o.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite }));

    [Fact]
    public void 價錢是五加價值的二十五分之一_照沒壞時的價()
    {
        foreach (var blueprint in new[] { "Torch", "CopperDagger", "LeatherArmor", "IronBreastplate", "SteelLongSword", "AdamantBreastplate" })
        {
            var o = GameObjectFactory.Create(blueprint);
            var want = 5 + (int)(o.ValueEach / 25);
            Break(o);
            Assert.Equal(want, GameState.RepairCost(o));
        }
        Assert.True(GameState.RepairCost(GameObjectFactory.Create("AdamantBreastplate")) > 5);
        // 一疊照個數收
        var torches = GameObjectFactory.Create("Torch");
        torches.GetPart<Stacker>()!.Count = 3;
        Break(torches);
        Assert.Equal(15, GameState.RepairCost(torches));
    }

    [Fact]
    public void 生鏽的也修_又壞又鏽一次修好_價錢照完好時算()
    {
        var (g, smith) = Shop(500);
        var sword = Give(g, "SteelLongSword");
        var want = 5 + (int)(sword.ValueEach / 25);
        Assert.True(sword.ApplyEffect(new RustedEffect { Duration = Effect.Indefinite }));
        Assert.Equal(want, GameState.RepairCost(sword));
        Break(sword);
        Assert.Equal(want, GameState.RepairCost(sword));
        Assert.True(g.PayToRepair(smith, sword));
        Assert.False(sword.IsBusted);
        Assert.Equal(500 - want, g.Coins);
    }

    [Fact]
    public void 付錢修好_生命不變_能再裝備_不花時間()
    {
        var (g, smith) = Shop(100);
        var sword = Give(g, "IronLongSword");
        Damage.Deal(sword, sword.Stat(Stats.Hitpoints) - 1, null, null, null);
        Assert.True(sword.IsBroken);
        var (cost, had, hp, time) = (GameState.RepairCost(sword), GameState.CoinsOf(smith), sword.Stat(Stats.Hitpoints), g.Actions.Segments);
        Assert.True(g.CanRepair(smith, sword));
        Assert.True(g.PayToRepair(smith, sword));
        Assert.False(sword.IsBroken);
        Assert.Equal((100 - cost, had + cost), (g.Coins, GameState.CoinsOf(smith)));
        Assert.Equal((hp, time), (sword.Stat(Stats.Hitpoints), g.Actions.Segments));
        Assert.Contains($"你付了 {cost} 枚錢幣，鐵匠修好了鐵長劍。", g.Log);
        Assert.False(g.CanRepair(smith, sword));
        Assert.False(g.PayToRepair(smith, sword));
    }

    [Fact]
    public void 錢不夠不修_其他人不會修()
    {
        var (g, smith) = Shop(4);
        var dagger = Give(g, "CopperDagger");
        Break(dagger);
        Assert.False(g.PayToRepair(smith, dagger));
        Assert.True(dagger.IsBroken);
        Assert.Equal(4, g.Coins);
        Assert.Contains("你的錢幣不夠，還差 1 枚。", g.Log);
        foreach (var who in new[] { "Merchant", "Apothecary", "Villager", "VillageElder" })
            Assert.False(g.CanRepair(GameObjectFactory.Create(who), dagger));
    }
}
