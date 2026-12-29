using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 營火旁的短休與長休（GameState.CampRest）
public class CampRestTests
{
    public CampRestTests() => TestData.Load();

    // 營火在右邊一格，累到 value
    private static (GameState g, GameObject fire, Fatigue f) ByFire(int value)
    {
        var (g, f) = FatigueTests.Tired(value);
        var fire = GameObjectFactory.Create("Campfire");
        g.Zone.Add(fire, g.Player.X + 1, g.Player.Y);
        return (g, fire, f);
    }

    private static void SleepOut(GameState g) { while (g.TickAuto()) { } }

    private static GameObject Jerky(GameState g)
    {
        var o = GameObjectFactory.Create("BoarJerky");
        o.GetPart<Stacker>()!.Count = 5;
        return g.Bag.Add(o);
    }

    // 迅捷不同，睡的時間與恢復的一樣多
    [Theory]
    [InlineData(100)]
    [InlineData(150)]
    public void 短休五十回合恢復九千_沒有加成(int speed)
    {
        var (g, fire, f) = ByFire(20000);
        g.Player.GetStat(Stats.Speed)!.BaseValue = speed;
        var start = g.TurnsSurvived;
        g.Perform(fire, Campfire.ShortRest);
        Assert.Equal("睡覺中：還剩 50 回合", g.AutoProgress);
        SleepOut(g);
        Assert.InRange(g.TurnsSurvived - start, 50, 51);
        Assert.InRange(f.Value, 11000, 11020);
        Assert.False(g.Player.HasEffect<AsleepEffect>());
        Assert.DoesNotContain(g.Player.Effects, e => e is CookedEffect);
        Assert.Equal("你結束睡覺。你現在精力充足。", g.Log[^1]);
    }

    [Fact]
    public void 長休四百回合從極度疲勞睡到滿_加成留著_床一樣回血()
    {
        var (g, fire, f) = ByFire(Fatigue.Max);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 500;
        var start = g.TurnsSurvived;
        Assert.True(Cooking.Cook(g, fire, new[] { Jerky(g) }));
        SleepOut(g);
        Assert.InRange(g.TurnsSurvived - start, 400, 401);
        Assert.InRange(f.Value, 0, 20);
        Assert.True(g.Player.HasEffect<IngredientMealEffect>());
        Assert.False(g.Player.HasEffect<TiredEffect>());
        // 床每 10 回合 1 點就有 40，加上恢復到 36000 以下之後的自然回血
        Assert.True(500 - g.Player.GetStat(Stats.Hitpoints)!.Penalty > 60);
    }

    [Fact]
    public void 短休限兩次_長休睡滿才補回來()
    {
        var (g, fire, _) = ByFire(50000);
        for (var i = 0; i < 2; i++)
        {
            g.Perform(fire, Campfire.ShortRest);
            SleepOut(g);
        }
        // 選單不寫剩幾次，用完了照樣列，選了才說
        Assert.Contains(g.ActionsFor(fire), a => a.Text == "短休");
        var start = g.TurnsSurvived;
        g.Perform(fire, Campfire.ShortRest);
        Assert.Equal((false, start), (g.AutoRunning, g.TurnsSurvived));
        Assert.Contains("你已經短休 2 次了，要先長休。", g.Log);
        // 長休睡到一半醒來不補
        var jerky = Jerky(g);
        Cooking.Cook(g, fire, new[] { jerky });
        for (var i = 0; i < 100; i++) g.TickAuto();
        g.InterruptAuto("你按了鍵");
        Assert.Equal(0, g.ShortRestsLeft);
        Cooking.Cook(g, fire, new[] { jerky });
        SleepOut(g);
        Assert.Equal(2, g.ShortRestsLeft);
    }

    [Fact]
    public void 睡到一半醒來_只恢復睡到的那幾回合_接著睡床不會再恢復()
    {
        var (g, fire, f) = ByFire(50000);
        Cooking.Cook(g, fire, new[] { Jerky(g) });
        for (var i = 0; i < 50; i++) Assert.True(g.TickAuto());
        g.InterruptAuto("你按了鍵");
        Assert.InRange(f.Value, 41000, 41020);
        var bed = ConditionTests.Put(g, "Bed", 0, 0);
        Assert.True(g.Sleep(bed, 150));
        SleepOut(g);
        Assert.InRange(f.Value, 41000, 41040);
    }

    // 睡 50 回合恢復 9000
    [Theory]
    [InlineData(50000, false)]
    [InlineData(40000, true)]
    public void 長休睡到一半醒來_還是明顯疲勞就沒有加成(int value, bool kept)
    {
        var (g, fire, _) = ByFire(value);
        Cooking.Cook(g, fire, new[] { Jerky(g) });
        for (var i = 0; i < 50; i++) g.TickAuto();
        Assert.True(g.Player.HasEffect<IngredientMealEffect>());
        g.InterruptAuto("你按了鍵");
        g.Wait();
        Assert.Equal(kept, g.Player.Effects.Any(e => e is CookedEffect));
    }

    [Fact]
    public void 睡到一半存檔_讀回來接著睡完()
    {
        var (g, fire, _) = ByFire(Fatigue.Max);
        Cooking.Cook(g, fire, new[] { Jerky(g) });
        for (var i = 0; i < 150; i++) g.TickAuto();
        var back = ConditionTests.Reload(g);
        back.Actions.VaryEnergy = false;
        Assert.Equal("睡覺中：還剩 250 回合", back.AutoProgress);
        SleepOut(back);
        Assert.InRange(back.TurnsSurvived - g.TurnsSurvived, 250, 251);
        Assert.InRange(back.Player.GetPart<Fatigue>()!.Value, 0, 20);
    }

    [Fact]
    public void 站在火上_有敵人_著火時不能休息_不算用掉一次()
    {
        var (g, fire, _) = ByFire(20000);
        g.Zone.TryMove(g.Player, fire.X, fire.Y);
        g.Perform(fire, Campfire.ShortRest);
        Assert.Contains("你站在火上，不能在這裡睡。", g.Log);
        g.Zone.TryMove(g.Player, fire.X - 1, fire.Y);
        var wolf = ConditionTests.Put(g, "Wolf", -8, 0);
        TestData.Look(g);
        g.Perform(fire, Campfire.ShortRest);
        Assert.Contains("看到狼，不能休息。", g.Log);
        g.Zone.Remove(wolf);
        g.Player.ApplyEffect(new BurningEffect { Duration = Effect.Indefinite });
        g.Perform(fire, Campfire.ShortRest);
        Assert.Contains("你著火了，不能休息。", g.Log);
        Assert.Equal((false, 2), (g.AutoRunning, g.ShortRestsLeft));
    }

    [Fact]
    public void 被打醒就停在那裡()
    {
        var (g, fire, f) = ByFire(50000);
        Cooking.Cook(g, fire, new[] { Jerky(g) });
        for (var i = 0; i < 10; i++) g.TickAuto();
        Damage.Deal(g.Player, 1);
        Assert.False(g.TickAuto());
        Assert.False(g.Player.HasEffect<AsleepEffect>());
        Assert.InRange(f.Value, 48000, 48300);
        Assert.Equal(2, g.ShortRestsLeft);
    }
}
