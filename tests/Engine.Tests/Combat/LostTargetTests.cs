using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 看不到目標就取消並寫一次；死掉的不寫，看得到的不受影響
public class LostTargetTests
{
    public LostTargetTests() => TestData.Load();

    private const string Line = "你看不到狼了。";

    // 正午的空地，狼被卡住不會動也打不到人
    private static (GameState G, GameObject Wolf) Field(int away = 6)
    {
        var g = ConditionTests.Field();
        DaylightTests.SetTurnOfDay(g, 600);
        var wolf = ConditionTests.Put(g, "Wolf", away, 0);
        wolf.ApplyEffect(new StuckEffect { Duration = 9999 });
        g.Wait();
        g.SetTarget(wolf);
        return (g, wolf);
    }

    private static void LostOnce(GameState g)
    {
        Assert.Null(g.Target);
        g.Wait();
        g.Wait();
        Assert.Single(g.Log, l => l == Line);
    }

    [Fact]
    public void 看得到就留著()
    {
        var (g, wolf) = Field();
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.Same(wolf, g.Target);
        Assert.DoesNotContain(Line, g.Log);
    }

    [Fact]
    public void 走到看不到的地方()
    {
        var (g, _) = Field();
        g.Zone.SightRadius = 3;
        g.Wait();
        LostOnce(g);
    }

    [Fact]
    public void 天黑()
    {
        // 月光照不到的遠處
        var (g, _) = Field(Lighting.MoonRadius + 4);
        DaylightTests.SetTurnOfDay(g, 1100);
        LostOnce(g);
    }

    [Fact]
    public void 火把熄掉()
    {
        var (g, wolf) = Field(Lighting.MoonRadius + 4);
        var torch = GameObjectFactory.Create("Torch");
        g.Zone.Drop(torch, wolf.X - 2, wolf.Y);
        torch.GetPart<Torch>()!.Set(true);
        DaylightTests.SetTurnOfDay(g, 1100);
        Assert.Same(wolf, g.Target);
        torch.GetPart<Torch>()!.Set(false);
        g.Wait();
        LostOnce(g);
    }

    [Fact]
    public void 失明_旁邊的打你也不會又變成目標()
    {
        var (g, wolf) = Field(1);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 9999;
        g.Player.ApplyEffect(new BlindEffect { Duration = 20 });
        g.Wait();
        int Hp() => g.Player.GetStat(Stats.Hitpoints)!.Value;
        var before = Hp();
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.True(Hp() < before, "狼應該有打到人");
        Assert.False(wolf.IsDead);
        LostOnce(g);
    }

    [Fact]
    public void 換到世界地圖()
    {
        var (g, _) = Field(20);
        Assert.True(g.EnterWorldMap());
        Assert.Null(g.Target);
        Assert.Single(g.Log, l => l == Line);
    }

    [Fact]
    public void 換到別區()
    {
        var (g, _) = Field(20);
        g.GoTo(g.Zone.WX + 1, g.Zone.WY);
        LostOnce(g);
    }

    [Fact]
    public void 死掉的不寫()
    {
        var (g, wolf) = Field(1);
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1;
        for (var i = 0; i < 100 && !wolf.IsDead; i++) g.PlayerStep(1, 0);
        Assert.True(wolf.IsDead);
        Assert.Null(g.Target);
        Assert.DoesNotContain(Line, g.Log);
    }
}
