using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 寫詩、作曲（G11）：動作選單有兩項，花半天、可中途停，完成後照魅力評級寫進日誌，不多出物品；附近有敵人不能做
public class WritingTests
{
    public WritingTests() => TestData.Load();

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed, openField: true) { UseLight = false };
        g.Actions.VaryEnergy = false;
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList()) g.Zone.Remove(o);
        TestData.NeverThirsty(g);
        TestData.Look(g);
        return g;
    }

    [Fact]
    public void 動作選單有寫詩與作曲_附近有敵人不能開始()
    {
        var g = Field();
        Assert.Contains(g.ActionsFor(g.Player), a => a.Text == "寫詩");
        Assert.Contains(g.ActionsFor(g.Player), a => a.Text == "作曲");
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 1, g.Player.Y);
        TestData.Look(g);
        Assert.NotEmpty(g.VisibleFoes);
        Assert.False(g.StartWriting(WritingKind.Poem));
        Assert.Contains(g.Log, l => l.Contains("不能開始寫詩"));
    }

    [Fact]
    public void 花半天寫完_分級寫進日誌_不多出物品_中途停就不寫()
    {
        var g = Field();
        var bag = g.Bag.Objects.Count;
        Assert.True(g.StartWriting(WritingKind.Poem));
        Assert.Equal(GameState.WritingTurns, Calendar.TurnsPerDay / 2);
        Assert.Contains("還剩", g.AutoProgress);
        for (var i = 0; i < GameState.WritingTurns - 1; i++) Assert.True(g.TickAuto());
        Assert.DoesNotContain(g.Chronicle(), e => e.Own != null);
        Assert.False(g.TickAuto());
        Assert.False(g.AutoRunning);
        var entry = Assert.Single(g.Chronicle(), e => e.Own != null);
        Assert.Contains("寫了一首詩", entry.Text);
        Assert.Contains("（", entry.Text);
        Assert.Equal(bag, g.Bag.Objects.Count);
        Assert.Contains(g.Log, l => l.StartsWith("你寫完了一首詩（"));

        // 作曲寫到一半停下：不完成也不寫進日誌
        Assert.True(g.StartWriting(WritingKind.Song));
        for (var i = 0; i < 10; i++) g.TickAuto();
        g.InterruptAuto("你按了鍵");
        Assert.False(g.AutoRunning);
        Assert.Single(g.Chronicle(), e => e.Own != null);
        Assert.Contains(g.Log, l => l.Contains("你停下作曲"));
    }

    [Fact]
    public void 評級分五級_魅力越高越好()
    {
        Assert.Equal(5, GameState.WritingGrades.Length);
        foreach (var roll in new[] { 1, 20, 40, 60, 80, 100 })
        {
            var low = GameState.WritingGrade(roll, -2);
            var mid = GameState.WritingGrade(roll, 0);
            var high = GameState.WritingGrade(roll, 2);
            Assert.True(low <= mid && mid <= high);
            Assert.InRange(mid, 0, 4);
        }
        Assert.Equal(0, GameState.WritingGrade(10, 0));
        Assert.Equal(4, GameState.WritingGrade(100, 4));
    }
}
