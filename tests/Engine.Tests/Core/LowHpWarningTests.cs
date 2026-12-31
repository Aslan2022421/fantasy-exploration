using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S8 生命警告：從門檻以上掉到以下時記下來給畫面跳視窗；門檻放 GameOptions（預設 40，null 不警告）
public class LowHpWarningTests
{
    public LowHpWarningTests() => TestData.Load();

    [Fact]
    public void 預設門檻是四十()
    {
        var g = new GameState(5);
        Assert.Equal(40, g.Options.LowHpWarningPercent);
        Assert.False(g.LowHpWarningPending);
    }

    [Fact]
    public void 從以上掉到以下才警告_維持在以下不重複警告()
    {
        var g = new GameState(5);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 20;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        // 20 → 9（45%）還沒到
        Damage.Deal(g.Player, 11);
        Assert.False(g.LowHpWarningPending);
        // 9 → 7（35%）掉到 40% 以下
        Damage.Deal(g.Player, 2);
        Assert.True(g.LowHpWarningPending);
        g.ClearLowHpWarning();
        // 7 → 6 還在下面，不再警告
        Damage.Deal(g.Player, 1);
        Assert.False(g.LowHpWarningPending);
    }

    [Fact]
    public void 回到門檻以上再掉下去會再警告一次()
    {
        var g = new GameState(5);
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        hp.BaseValue = 20;
        hp.Penalty = 0;
        Damage.Deal(g.Player, 13);
        Assert.True(g.LowHpWarningPending);
        g.ClearLowHpWarning();
        // 回滿
        hp.Penalty = 0;
        g.Wait();
        Assert.False(g.LowHpWarningPending);
        Damage.Deal(g.Player, 13);
        Assert.True(g.LowHpWarningPending);
    }

    [Fact]
    public void 門檻可以改_設成不警告就不警告()
    {
        var g = new GameState(5);
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        hp.BaseValue = 20;
        hp.Penalty = 0;
        g.Options.LowHpWarningPercent = 20;
        // 剩 4（20%）等於門檻不算以下
        Damage.Deal(g.Player, 16);
        Assert.False(g.LowHpWarningPending);
        // 剩 3（15%）才警告
        Damage.Deal(g.Player, 1);
        Assert.True(g.LowHpWarningPending);
        g.ClearLowHpWarning();
        hp.Penalty = 0;
        g.Wait();
        g.Options.LowHpWarningPercent = null;
        Damage.Deal(g.Player, 15);
        Assert.False(g.LowHpWarningPending);
    }

    [Fact]
    public void 死掉不跳生命警告()
    {
        var g = new GameState(5);
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        hp.BaseValue = 20;
        hp.Penalty = 0;
        Damage.Deal(g.Player, 30);
        Assert.True(g.PlayerDead);
        Assert.False(g.LowHpWarningPending);
    }
}
