using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S6 自動攻擊（Ctrl＋A）：對目前目標走近一直打；沒有目標、不敵對、看不到、走不到就停
public class AutoAttackTests
{
    public AutoAttackTests() => TestData.Load();

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Seen[x, y] = true;
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static int Run(GameState g, int steps = 500)
    {
        var n = 0;
        while (g.TickAuto() && n++ < steps) { }
        return n;
    }

    [Fact]
    public void 沒有目標_不開始並寫原因()
    {
        var g = Field();
        Assert.False(g.StartAutoAttack());
        Assert.False(g.AutoRunning);
        Assert.Equal("你沒有目標。", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 目標不是敵人_不開始()
    {
        var g = Field();
        var goat = GameObjectFactory.Create("Goat");
        g.Zone.Add(goat, 12, 12);
        g.SetTarget(goat);
        Assert.False(g.StartAutoAttack());
        Assert.Contains("不想攻擊山羊", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 看不到目標就取消_不開始()
    {
        var g = Field();
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.RemovePart(wolf.GetPart<MeleeWeapon>()!);
        g.Zone.Add(wolf, 20, 12);
        g.SetTarget(wolf);
        g.Zone.SightRadius = 2;
        g.Wait();
        Assert.False(g.Visible[wolf.X, wolf.Y]);
        Assert.False(g.StartAutoAttack());
        Assert.Contains("你看不到狼了。", g.Log);
        Assert.Equal("你沒有目標。", g.Log[^1]);
    }

    [Fact]
    public void 走不到目標_不開始()
    {
        var g = Field();
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.RemovePart(wolf.GetPart<MeleeWeapon>()!);
        g.Zone.Add(wolf, 20, 12);
        for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) g.Zone.Add(GameObjectFactory.Create("OakTree"), 20 + dx, 12 + dy);
        g.SetTarget(wolf);
        Assert.False(g.StartAutoAttack());
        Assert.Contains("走不到狼", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 走近並一直打到目標倒下()
    {
        var g = Field();
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.RemovePart(wolf.GetPart<MeleeWeapon>()!);
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1;
        g.Zone.Add(wolf, 16, 12);
        g.SetTarget(wolf);
        Assert.True(g.StartAutoAttack());
        Assert.Contains("攻擊中", g.AutoProgress);
        Run(g);
        Assert.False(g.AutoRunning);
        Assert.True(wolf.IsDead);
        Assert.Equal("你停下攻擊，因為沒有目標。", g.Log[^1]);
        Assert.Equal(12, g.Player.Y);
    }
}
