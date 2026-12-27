using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 開局配點
public class AttributeBuildTests
{
    public AttributeBuildTests() => TestData.Load();

    private static int[] Values(AttributeBuild b) => GameState.Attributes.Select(a => b[a.Stat]).ToArray();

    [Fact]
    public void 預設配點剛好用完()
    {
        var b = new AttributeBuild();
        Assert.Equal(new[] { 18, 20, 20, 16, 18, 14 }, Values(b));
        Assert.Equal(0, b.Left);
        Assert.All(GameState.Attributes, a => Assert.False(b.CanAdd(a.Stat)));
    }

    [Fact]
    public void 十八以上花兩點_最高二十四_退得回來()
    {
        var b = new AttributeBuild();
        b.Reset();
        Assert.Equal((38, 12), (b.Left, b[Stats.Strength]));
        for (var i = 0; i < 6; i++) b.Add(Stats.Strength);
        Assert.Equal((32, 18), (b.Left, b[Stats.Strength]));
        for (var i = 0; i < 20; i++) b.Add(Stats.Strength);
        Assert.Equal((20, 24), (b.Left, b[Stats.Strength]));
        for (var i = 0; i < 40; i++) b.Take(Stats.Strength);
        Assert.Equal((38, 12), (b.Left, b[Stats.Strength]));
    }

    [Fact]
    public void 剩一點加不了十八以上的()
    {
        var b = new AttributeBuild();
        b.Reset();
        foreach (var stat in new[] { Stats.Strength, Stats.Agility }) for (var i = 0; i < 12; i++) b.Add(stat);
        b.Add(Stats.Charisma);
        Assert.Equal(1, b.Left);
        Assert.False(b.CanAdd(Stats.Strength));
        Assert.True(b.CanAdd(Stats.Charisma));
    }

    [Fact]
    public void 隨機不會超過_也不會留下還能用的()
    {
        var b = new AttributeBuild();
        for (var seed = 0; seed < 200; seed++)
        {
            b.Randomize(new Random(seed));
            Assert.InRange(b.Left, 0, 1);
            Assert.All(Values(b), v => Assert.InRange(v, 12, 24));
        }
    }

    [Fact]
    public void 套到冒險者身上_生命等於體質_存檔記得()
    {
        var g = new GameState(5);
        g.Begin(new AttributeBuild());
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        Assert.Equal((20, 20, 270), (hp.BaseValue, hp.Value, g.Player.MaxCarriedWeight));
        Assert.Equal((1, 2, 2, 0, 1, -1), (g.Player.StatMod(Stats.Strength), g.Player.StatMod(Stats.Agility), g.Player.StatMod(Stats.Constitution),
            g.Player.StatMod(Stats.Intelligence), g.Player.StatMod(Stats.Perception), g.Player.StatMod(Stats.Charisma)));
        Assert.Equal(ConditionTests.Numbers(g.Player), ConditionTests.Numbers(ConditionTests.Reload(g).Player));
        Assert.False(g.LowHpWarningPending);
    }
}
