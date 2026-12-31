using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 吸血鬼（G12）：兩倍體質、不食不睡、流自己的血；喝了血不會變成吸血鬼；死亡留血
public class VampireTests
{
    public VampireTests() => TestData.Load();

    private static GameState Quiet()
    {
        var g = new GameState(5) { UseLight = false };
        g.Actions.VaryEnergy = false;
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        TestData.Look(g);
        return g;
    }

    [Fact]
    public void 吸血鬼是一般人的兩倍_流自己的血_不吃不喝不睡()
    {
        var v = GameObjectFactory.Create("Vampire");
        Assert.Equal(16, GameObjectFactory.Create("Adventurer").Stat(Stats.Strength));
        foreach (var stat in new[] { Stats.Strength, Stats.Agility, Stats.Constitution })
            Assert.Equal(32, v.Stat(stat));
        Assert.Equal("VampireBlood", v.BlueprintTag("BleedLiquid"));
        Assert.NotNull(v.BlueprintTag("NoMetabolism"));
        Assert.NotNull(v.BlueprintTag("NoSleep"));
        Assert.Null(v.GetPart<Fatigue>());
    }

    [Fact]
    public void 喝吸血鬼的血不會變成吸血鬼()
    {
        var g = Quiet();
        var skin = g.Bag.Objects.First(o => o.GetPart<LiquidVolume>() != null);
        var v = skin.GetPart<LiquidVolume>()!;
        (v.Contents, v.Volume) = ("VampireBlood:1000", 5);
        v.Refresh();
        var before = ConditionTests.Numbers(g.Player);
        g.Perform(skin, LiquidVolume.Drink);
        Assert.Equal(4, v.Volume);
        Assert.Empty(g.Player.Effects);
        Assert.Equal(before, ConditionTests.Numbers(g.Player));
    }

    [Fact]
    public void 吸血鬼死了留下一灘吸血鬼的血()
    {
        var g = Quiet();
        var vamp = GameObjectFactory.Create("Vampire");
        // 身上隨機帶的水袋也是裝液體的，掉在同一格會先被找到
        vamp.GetPart<Inventory>()!.Objects.Clear();
        g.Zone.Add(vamp, g.Player.X + 1, g.Player.Y);
        Damage.Deal(vamp, 1000, g.Player);
        Assert.True(vamp.IsDead);
        var pool = g.Zone.ObjectsAt(vamp.X, vamp.Y).FirstOrDefault(o => o.GetPart<LiquidVolume>() != null);
        Assert.NotNull(pool);
        Assert.True(pool!.GetPart<LiquidVolume>()!.IsPure("VampireBlood"));
    }
}
