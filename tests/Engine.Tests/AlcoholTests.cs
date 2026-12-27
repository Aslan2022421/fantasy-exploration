using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// G3 酒：葡萄酒與蘋果酒的水分、醉意（隔不到 80 回合才累加，超過上限醉一次）
public class AlcoholTests
{
    public AlcoholTests() => TestData.Load();

    // 體質 20 → 修正 +2 → 上限 4 杯
    private static GameState Field()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Constitution)!.BaseValue = 20;
        return g;
    }

    [Fact]
    public void 隔不到八十回合才累加_剛好八十回合重新算()
    {
        var g = Field();
        var alcohol = g.Player.AddPart(new Alcohol());
        Assert.Equal((80, 4), (Alcohol.Window, alcohol.Limit));
        alcohol.Sip(g);
        Assert.Equal((1, (int)g.Actions.Turns), (alcohol.Servings, alcohol.LastTurn));
        // 隔 79 回合：不到 80，接著累加
        for (var i = 0; i < 79; i++) g.Wait();
        Assert.Equal(79, (int)g.Actions.Turns - alcohol.LastTurn);
        alcohol.Sip(g);
        Assert.Equal(2, alcohol.Servings);
        Assert.False(g.Player.HasEffect<ConfusedEffect>());
        // 再隔剛好 80 回合：重新從 1 杯算
        for (var i = 0; i < 80; i++) g.Wait();
        Assert.Equal(80, (int)g.Actions.Turns - alcohol.LastTurn);
        alcohol.Sip(g);
        Assert.Equal(1, alcohol.Servings);
        // 再隔 79 回合又接上去
        for (var i = 0; i < 79; i++) g.Wait();
        alcohol.Sip(g);
        Assert.Equal(2, alcohol.Servings);
    }

    [Fact]
    public void 超過上限醉一次_杯數歸零_混亂5到25回合()
    {
        var g = Field();
        var alcohol = g.Player.AddPart(new Alcohol());
        for (var i = 0; i < 4; i++) alcohol.Sip(g);
        Assert.Equal(4, alcohol.Servings);
        Assert.False(g.Player.HasEffect<ConfusedEffect>());
        var dodge = g.Player.DodgeValue;
        alcohol.Sip(g);
        Assert.Equal(0, alcohol.Servings);
        var c = g.Player.GetEffect<ConfusedEffect>()!;
        Assert.Equal((1, Alcohol.MentalPenalty), (c.Level, c.MentalPenalty));
        Assert.InRange(c.Duration, Alcohol.TurnsDice, Alcohol.TurnsDice * Alcohol.TurnsDice);
        Assert.Equal(dodge - 1, g.Player.DodgeValue);
        // 體質再低，上限至少 1 杯
        g.Player.GetStat(Stats.Constitution)!.BaseValue = 16;
        Assert.Equal(1, alcohol.Limit);
    }

    [Theory]
    [InlineData("WineWaterskin", "Wine")]
    [InlineData("CiderWaterskin", "Cider")]
    public void 喝葡萄酒與蘋果酒_算水分也會加醉意(string blueprint, string liquid)
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.Creatures.Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        g.Options.AutoDrink = false;
        var skin = g.Bag.Add(GameObjectFactory.Create(blueprint, new Random(1)));
        var v = skin.GetPart<LiquidVolume>()!;
        Assert.Equal($"{liquid}:1000", v.Contents);
        v.Volume = 10;
        var stomach = g.Player.GetPart<Stomach>()!;
        stomach.Water = 1000;
        g.Perform(skin, LiquidVolume.Drink);
        // 喝一份：水分 +10000（Stomach.Sip），一個動作過了一回合再扣 20×迅捷÷100
        Assert.Equal(1000 + Stomach.Sip - 20 * g.Player.Stat(Stats.Speed, 100) / 100, stomach.Water);
        Assert.Equal(9, v.Volume);
        var alcohol = g.Player.GetPart<Alcohol>()!;
        Assert.Equal(1, alcohol.Servings);
        Assert.False(g.Player.HasEffect<ConfusedEffect>());
    }
}
