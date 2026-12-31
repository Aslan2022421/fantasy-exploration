using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// U2 流血、中毒、生病
public class SicknessTests
{
    public SicknessTests() => TestData.Load();

    private static GameState Field() => ConditionTests.Field();
    private static GameObject Goat(GameState g, int dx = 3) => ConditionTests.Put(g, "Goat", dx, 0, hostile: false);
    private static int Hurt(GameObject o) => o.GetStat(Stats.Hitpoints)!.Penalty;

    [Fact]
    public void 流血每回合受傷_難度每次少一_擲過就停()
    {
        var g = Field();
        var goat = Goat(g);
        goat.ApplyEffect(new BleedingEffect { DamageDice = "2", SaveTarget = 60 });
        for (var i = 1; i <= 10 && goat.HasEffect<BleedingEffect>(); i++)
        {
            g.Wait();
            if (goat.GetEffect<BleedingEffect>() is not { } b) break;
            Assert.Equal((60 - i, 2 * i), (b.SaveTarget, Hurt(goat)));
        }
        for (var i = 0; i < 200 && goat.HasEffect<BleedingEffect>(); i++) g.Wait();
        Assert.False(goat.HasEffect<BleedingEffect>());
        var before = Hurt(goat);
        g.Wait();
        Assert.True(Hurt(goat) <= before);
        Assert.Contains("山羊止住血了。", g.Log);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 流血止住的比例跟難度一致()
    {
        // 體質 16 對難度 15：30%
        var g = Field();
        var stopped = 0;
        const int times = 4000;
        var villager = ConditionTests.Put(g, "Villager", 3, 0, hostile: false);
        for (var i = 0; i < times; i++)
        {
            villager.ApplyEffect(new BleedingEffect { SaveTarget = 15 });
            g.Wait();
            if (villager.GetEffect<BleedingEffect>() is { } b) villager.RemoveEffect(b); else stopped++;
        }
        Assert.InRange(stopped / (double)times, 0.27, 0.33);
    }

    [Fact]
    public void 能合併的傷口只留較高的_不能合併的各自存在_沒有血的不會中()
    {
        var g = Field();
        var goat = Goat(g);
        goat.ApplyEffect(new BleedingEffect { DamageDice = "1d2", SaveTarget = 20 });
        goat.ApplyEffect(new BleedingEffect { DamageDice = "1", SaveTarget = 30 });
        var one = Assert.Single(goat.Effects.OfType<BleedingEffect>());
        Assert.Equal(("1d2", 30), (one.DamageDice, one.SaveTarget));
        goat.ApplyEffect(new BleedingEffect { DamageDice = "3", SaveTarget = 99, Stacks = false });
        goat.ApplyEffect(new BleedingEffect { DamageDice = "3", SaveTarget = 99, Stacks = false });
        Assert.Equal(3, goat.Effects.OfType<BleedingEffect>().Count());
        var dry = Goat(g, 5);
        dry.Tags["Bloodless"] = "";
        Assert.False(dry.ApplyEffect(new BleedingEffect()));
        Assert.False(g.Bag.Objects[0].ApplyEffect(new BleedingEffect()));
        Assert.False(ConditionTests.Put(g, "Club", 1, 0).ApplyEffect(new PoisonedEffect { Duration = 5 }));
    }

    [Fact]
    public void 中毒每次輪到自己受傷_時間到變成生病()
    {
        var g = Field();
        var goat = Goat(g);
        goat.ApplyEffect(new PoisonedEffect { Duration = 4, DamageDice = "3", Level = 10 });
        for (var i = 1; i <= 4; i++)
        {
            g.Wait();
            Assert.Equal(2 * i, Hurt(goat));
        }
        Assert.False(goat.HasEffect<PoisonedEffect>());
        // 35＋10×4.5×（0.8～1.2）＝71～89
        Assert.InRange(goat.GetEffect<IllEffect>()!.Duration, 71, 89);
        g.Wait();
        Assert.Equal(8, Hurt(goat));
    }

    [Fact]
    public void 不能行動的時候毒照樣發作()
    {
        var g = Field();
        var goat = Goat(g);
        goat.ApplyEffect(new StunEffect { Duration = 50, SaveTarget = 99 });
        goat.ApplyEffect(new PoisonedEffect { Duration = 50, DamageDice = "2" });
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.Equal(5, Hurt(goat));
    }

    [Fact]
    public void 又中毒取大的_生病取較久的()
    {
        var g = Field();
        var goat = Goat(g);
        goat.ApplyEffect(new PoisonedEffect { Duration = 8, DamageDice = "1d4", Level = 2 });
        goat.ApplyEffect(new PoisonedEffect { Duration = 5, DamageDice = "3d3", Level = 6 });
        var p = Assert.Single(goat.Effects.OfType<PoisonedEffect>());
        Assert.Equal((8, "3d3", 6), (p.Duration, p.DamageDice, p.Level));
        goat.ApplyEffect(new IllEffect { Duration = 9 });
        goat.ApplyEffect(new IllEffect { Duration = 4 });
        Assert.Equal(9, Assert.Single(goat.Effects.OfType<IllEffect>()).Duration);
    }

    [Fact]
    public void 中毒生病時不自然回血_治療只有一半()
    {
        var g = Field();
        var goat = Goat(g);
        goat.GetStat(Stats.Hitpoints)!.Penalty = 100;
        goat.ApplyEffect(new IllEffect { Duration = 60 });
        for (var i = 0; i < 50; i++) g.Wait();
        Assert.Equal(100, Hurt(goat));
        Assert.Equal(5, goat.Heal(10));
        Assert.Equal(0, goat.Heal(1));
        goat.RemoveEffect(goat.GetEffect<IllEffect>()!);
        Assert.Equal(10, goat.Heal(10));
        for (var i = 0; i < 50; i++) g.Wait();
        Assert.True(Hurt(goat) < 85);
    }

    [Fact]
    public void 中毒中不能休息到回滿_休息到一半生病也會停()
    {
        var g = Field();
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        hp.BaseValue = 1000;
        hp.Penalty = 500;
        g.Player.ApplyEffect(new PoisonedEffect { Duration = 5 });
        Assert.False(g.StartRest());
        Assert.Equal("你不會自然回復生命。", g.Log[^1]);
        g.Player.RemoveEffects(_ => true);
        Assert.True(g.StartRest());
        Assert.True(g.TickAuto());
        g.Player.ApplyEffect(new IllEffect { Duration = 500 });
        Assert.False(g.TickAuto());
        Assert.False(g.AutoRunning);
    }

    [Theory]
    [InlineData(true, "流血至死")]
    [InlineData(false, "毒死")]
    public void 冒險者會流血至死_毒死(bool bleed, string cause)
    {
        var g = Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 5;
        g.Player.ApplyEffect(bleed ? new BleedingEffect { DamageDice = "9", SaveTarget = 99 } : new PoisonedEffect { Duration = 9, DamageDice = "20" });
        for (var i = 0; i < 40 && !g.PlayerDead; i++) g.Wait();
        Assert.True(g.PlayerDead);
        Assert.Contains(cause, g.DeathCause);
    }

    [Fact]
    public void 冒險者弄出來的傷口打倒的算他的_讀檔後也是()
    {
        var g = Field();
        var goat = Goat(g);
        goat.ApplyEffect(new PoisonedEffect { Duration = 9, DamageDice = "2", Owner = g.Player });
        var back = ConditionTests.Reload(g);
        var same = back.Zone.AllObjects().Single(o => o.Blueprint == "Goat");
        same.GetStat(Stats.Hitpoints)!.Penalty = 100_000 - 1;
        var xp = back.Xp;
        back.Wait();
        Assert.True(same.IsDead);
        Assert.True(back.Xp > xp);
        Assert.Contains(back.Log, l => l == "山羊死了。");
    }

    [Fact]
    public void 兩個傷口同一回合_只死一次()
    {
        var g = Field();
        var goat = Goat(g);
        goat.GetStat(Stats.Hitpoints)!.Penalty = 100_000 - 1;
        for (var i = 0; i < 3; i++) goat.ApplyEffect(new BleedingEffect { SaveTarget = 99, Stacks = false, Owner = g.Player });
        g.Wait();
        g.Wait();
        Assert.Single(g.Log, l => l == "山羊死了。");
        Assert.Single(g.Log, l => l.StartsWith("你得到"));
    }

    [Fact]
    public void 看不到的地方毒死的不寫訊息_停住的區回來不補扣()
    {
        var g = Field();
        var goat = Goat(g);
        goat.ApplyEffect(new PoisonedEffect { Duration = 2000, DamageDice = "2" });
        var home = g.Zone;
        TestData.Travel(g, home.WX + 1, home.WY, 500);
        g.Wait();
        var away = Hurt(goat);
        Assert.InRange(away, 0, 50);
        TestData.Travel(g, home.WX, home.WY, 1);
        g.Wait();
        Assert.InRange(Hurt(goat), away, away + 3);
        goat.GetStat(Stats.Hitpoints)!.Penalty = 100_000 - 1;
        TestData.Travel(g, home.WX + 1, home.WY, 1);
        g.Wait();
        Assert.True(goat.IsDead);
        Assert.DoesNotContain("山羊死了。", g.Log);
    }
}
