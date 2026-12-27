using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 吸血鬼（G12）：兩倍體質、不食不睡、流自己的血；喝了血變成吸血鬼（先問）、得到一樣的好處、沒有解藥；死亡留血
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
        Assert.Null(v.GetPart<Stomach>());
        var blood = Liquid.Get("VampireBlood");
        Assert.True(blood.Dangerous);
        Assert.Equal("Vampire", blood.Drink);
    }

    [Fact]
    public void 喝吸血鬼的血要先問_喝了變成吸血鬼_體質加倍不會餓渴_沒有解藥()
    {
        var g = Quiet();
        var skin = g.Bag.Objects.First(o => o.GetPart<LiquidVolume>() != null);
        var v = skin.GetPart<LiquidVolume>()!;
        (v.Contents, v.Volume) = ("VampireBlood:1000", 5);
        v.Refresh();
        Assert.False(g.Player.HasEffect<VampireEffect>());
        var drink = g.ActionsFor(skin).Single(a => a.Command == LiquidVolume.Drink);
        Assert.Contains("真的要喝", drink.Warning);

        g.Perform(skin, LiquidVolume.Drink);
        var effect = g.Player.GetEffect<VampireEffect>();
        Assert.NotNull(effect);
        Assert.Equal(32, g.Player.Stat(Stats.Strength));
        Assert.Equal(32, g.Player.Stat(Stats.Agility));
        Assert.Equal(32, g.Player.Stat(Stats.Constitution));
        Assert.False(effect!.Kind.HasFlag(EffectKind.Removable));

        // 飲食不再減少（另一局沒有吸血鬼，一樣過 20 回合會少）
        var normal = Quiet();
        var food = g.Player.GetPart<Stomach>()!;
        var normalFood = normal.Player.GetPart<Stomach>()!;
        for (var i = 0; i < 20; i++) { g.Wait(); normal.Wait(); }
        Assert.Equal((Stomach.Max, Stomach.Max), (food.Food, food.Water));
        Assert.True(normalFood.Food < food.Food);
        Assert.True(normal.Player.Stat(Stats.Strength) < g.Player.Stat(Stats.Strength));

        // R25：變成吸血鬼之後力量、敏捷、體質不能再成長（屬性點與升級都不加），其他屬性照樣成長
        g.Player.GetStat(Stats.AP)!.BaseValue = 1;
        Assert.False(g.CanRaise(Stats.Strength));
        Assert.False(g.RaiseAttribute(Stats.Agility));
        Assert.False(g.RaiseAttribute(Stats.Constitution));
        Assert.True(g.RaiseAttribute(Stats.Charisma));
        var physical = new[] { Stats.Strength, Stats.Agility, Stats.Constitution }.ToDictionary(s => s, s => g.Player.GetStat(s)!.BaseValue);
        var other = new[] { Stats.Intelligence, Stats.Perception }.ToDictionary(s => s, s => g.Player.GetStat(s)!.BaseValue);
        g.Player.GetStat(Stats.Level)!.BaseValue = 5;
        typeof(GameState).GetMethod("AwardXp", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(g, new object[] { GameState.XpForLevel(6) - g.Xp });
        Assert.Equal(6, g.Level);
        Assert.Contains(g.LevelUps, u => u.Level == 6 && u.Gains.Contains("其餘屬性 +1"));
        foreach (var (stat, value) in physical) Assert.Equal(value, g.Player.GetStat(stat)!.BaseValue);
        foreach (var (stat, value) in other) Assert.Equal(value + 1, g.Player.GetStat(stat)!.BaseValue);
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
