using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// U4 扶起與叫醒
public class HelpUpTests
{
    public HelpUpTests() => TestData.Load();

    private static GameState Field() => ConditionTests.Field();

    [Fact]
    public void 倒地又動不了的可以扶起_花一個動作_站得起來的沒有這一項()
    {
        var g = Field();
        var villager = ConditionTests.Put(g, "Villager", 1, 0, hostile: false);
        villager.ApplyEffect(new ProneEffect());
        Assert.DoesNotContain(g.ActionsFor(villager), a => a.Command == ProneEffect.StandUp);
        villager.ApplyEffect(new ImmobilizedEffect { SaveTarget = 99 });
        g.Wait();
        g.Wait();
        Assert.True(villager.HasEffect<ProneEffect>());
        var start = g.TurnsSurvived;
        g.Perform(villager, ProneEffect.StandUp);
        Assert.Empty(villager.Effects);
        Assert.Equal(1, g.TurnsSurvived - start);
    }

    [Fact]
    public void 太遠扶不到_自己沒有扶起()
    {
        var g = Field();
        var villager = ConditionTests.Put(g, "Villager", 3, 0, hostile: false);
        foreach (var o in new[] { villager, g.Player })
        {
            o.ApplyEffect(new ImmobilizedEffect { SaveTarget = 99 });
            o.ApplyEffect(new ProneEffect());
        }
        g.Perform(villager, ProneEffect.StandUp);
        Assert.True(villager.HasEffect<ProneEffect>());
        Assert.DoesNotContain(g.ActionsFor(g.Player), a => a.Command == ProneEffect.StandUp);
    }

    [Fact]
    public void 叫醒睡著的人_花一個動作_不暈眩_一陣子不會再睡著()
    {
        var g = Field();
        var villager = ConditionTests.Put(g, "Villager", 1, 0, hostile: false);
        var before = ConditionTests.Numbers(villager);
        villager.ApplyEffect(new AsleepEffect { Duration = 100 });
        // 睡著 -12、倒地 -5、敏捷 -6（修正 -3）
        Assert.Equal(6 - 12 - 5 - 3, villager.DodgeValue);
        Assert.True(villager.HasEffect<ProneEffect>());
        Assert.False(g.CanTalk(villager, out _));
        var start = g.TurnsSurvived;
        g.Perform(villager, AsleepEffect.Wake);
        Assert.False(villager.HasEffect<AsleepEffect>());
        Assert.False(villager.HasEffect<DazedEffect>());
        // 醒來後輪到自己才站起來
        g.Wait();
        Assert.False(villager.HasEffect<ProneEffect>());
        Assert.Equal(before, ConditionTests.Numbers(villager));
        Assert.Equal(2, g.TurnsSurvived - start);
        Assert.False(villager.ApplyEffect(new AsleepEffect { Duration = 100 }));
        for (var i = 0; i < 6; i++) g.Wait();
        Assert.True(villager.ApplyEffect(new AsleepEffect { Duration = 100 }));
    }

    [Fact]
    public void 打睡著的_受傷就醒並暈眩_穿透多四()
    {
        var g = Field();
        var goblin = ConditionTests.Put(g, "Goblin", 1, 0);
        var sword = g.Body.In("RightHand")!.GetPart<MeleeWeapon>()!;
        int Pen(GameObject o)
        {
            var rng = new Random(1);
            for (;;) if (MeleeCombat.Resolve(g.Player, o, sword, rng) is { Hit: true, Critical: false } r) return r.PenetrationPercent;
        }
        goblin.GetStat(Stats.AV)!.BaseValue = 6;
        var awake = Pen(goblin);
        goblin.ApplyEffect(new AsleepEffect { Duration = 100 });
        Assert.Equal(MeleeCombat.PenetrationPercent(4 + sword.PenBonus, 4 + sword.PenBonus + sword.MaxStrengthBonus, 6), Pen(goblin));
        Assert.True(Pen(goblin) > awake);
        Damage.Deal(goblin, 1, g.Player);
        Assert.False(goblin.HasEffect<AsleepEffect>());
        Assert.InRange(goblin.GetEffect<DazedEffect>()!.Duration, 3, 4);
    }
}

// U5 冒險者睡床
public class SleepTests
{
    public SleepTests() => TestData.Load();

    private static (GameState g, GameObject bed) Bedroom(int dx = 1)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 500;
        return (g, ConditionTests.Put(g, "Bed", dx, 0));
    }

    [Fact]
    public void 睡150回合_時間剛好前進1500段_床多回血()
    {
        var (g, bed) = Bedroom(0);
        var start = g.Actions.Segments;
        Assert.True(g.Sleep(bed, 150));
        Assert.Equal(start, g.Actions.Segments);
        Assert.Equal("睡覺中：還剩 150 回合", g.AutoProgress);
        var ticks = 1;
        while (g.TickAuto()) ticks++;
        Assert.Equal((150, 1500L), (ticks, g.Actions.Segments - start));
        Assert.False(g.Player.HasEffect<AsleepEffect>());
        Assert.False(g.Player.HasEffect<DazedEffect>());
        Assert.Equal("你結束睡覺。", g.Log[^1]);
        // 床每 10 回合 1 點共 15；自然回血每回合 20，超過 100 才回，約 29～30
        Assert.InRange(500 - g.Player.GetStat(Stats.Hitpoints)!.Penalty, 43, 46);
    }

    // 睡幾回合照遊戲時間，不照輪到自己幾次；從床旁邊睡的，走上床的時間也算在裡面，醒來才是選單寫的時刻
    [Theory]
    [InlineData(50, 150, 0)]
    [InlineData(100, 375, 0)]
    [InlineData(150, 600, 0)]
    [InlineData(50, 150, 1)]
    [InlineData(100, 150, 1)]
    [InlineData(150, 150, 1)]
    public void 迅捷不同_醒來的時刻都跟選單寫的一樣(int speed, int turns, int dx)
    {
        var (g, bed) = Bedroom(dx);
        g.Player.GetStat(Stats.Speed)!.BaseValue = speed;
        var wake = g.TurnsSurvived + turns;
        Assert.True(g.Sleep(bed, turns));
        do Assert.Equal($"睡覺中：還剩 {wake - g.TurnsSurvived} 回合", g.AutoProgress);
        while (g.TickAuto());
        Assert.False(g.Player.HasEffect<AsleepEffect>());
        Assert.Equal(wake, g.TurnsSurvived);
    }

    [Fact]
    public void 睡覺會躺下_先寫躺下再寫睡著_數值跟著變()
    {
        var (g, bed) = Bedroom(0);
        var before = ConditionTests.Numbers(g.Player);
        var dodge = g.Player.DodgeValue;
        g.Sleep(bed, 150);
        Assert.Equal(new[] { "你躺下了。", "你睡著了。" }, g.Log.TakeLast(2));
        Assert.Equal(dodge - 12 - 5 - 3, g.Player.DodgeValue);
        while (g.TickAuto()) { }
        // 醒來原地打架不用站起來，走開才站
        g.Wait();
        Assert.True(g.Player.HasEffect<ProneEffect>());
        g.PlayerStep(1, 0);
        Assert.Contains("你站起來了。", g.Log);
        Assert.Equal(before, ConditionTests.Numbers(g.Player));
    }

    [Fact]
    public void 在床旁邊會先走上去()
    {
        var (g, bed) = Bedroom();
        var start = g.Actions.Segments;
        Assert.True(g.Sleep(bed, 150));
        Assert.Equal((bed.X, bed.Y, start + 10), (g.Player.X, g.Player.Y, g.Actions.Segments));
    }

    [Fact]
    public void 按鍵提早醒來_時間只算到那一回合_不暈眩()
    {
        var (g, bed) = Bedroom(0);
        var start = g.TurnsSurvived;
        g.Sleep(bed, 375);
        for (var i = 0; i < 30; i++) Assert.True(g.TickAuto());
        g.InterruptAuto("你按了鍵");
        Assert.False(g.AutoRunning);
        // 醒來還躺著
        Assert.True(Assert.Single(g.Player.Effects) is ProneEffect { Voluntary: true });
        Assert.Contains("你停下睡覺，因為你按了鍵。", g.Log);
        Assert.Equal(30, g.TurnsSurvived - start);
        var x = g.Player.X;
        g.PlayerStep(1, 0);
        // 站起來一個動作，走一步一個動作
        Assert.Equal((x + 1, 32L), (g.Player.X, g.TurnsSurvived - start));
        Assert.Empty(g.Player.Effects);
    }

    [Fact]
    public void 睡到一半被狼打醒_暈眩()
    {
        var (g, bed) = Bedroom(0);
        g.Sleep(bed, 600);
        for (var i = 0; i < 10; i++) Assert.True(g.TickAuto());
        var wolf = ConditionTests.Put(g, "Wolf", 6, 0);
        // 看到敵人靠近不會醒，要被打中才醒
        Assert.True(g.TickAuto());
        Assert.NotEmpty(g.VisibleFoes);
        Assert.True(g.Player.HasEffect<AsleepEffect>());
        var guard = 0;
        while (g.TickAuto() && guard++ < 300) { }
        Assert.False(g.Player.HasEffect<AsleepEffect>());
        Assert.True(g.Player.HasEffect<DazedEffect>());
        Assert.Equal(1, Math.Abs(wolf.X - g.Player.X));
        Assert.Contains("你醒來了。", g.Log);
    }

    // 沒記 RestTurns 的舊存檔照 Duration 倒數
    [Fact]
    public void 舊存檔正在睡床鋪_讀回來睡得醒()
    {
        var (g, bed) = Bedroom(0);
        g.Player.ApplyEffect(new AsleepEffect { Voluntary = true, Duration = 100, OnBed = true, BedX = bed.X, BedY = bed.Y });
        var back = ConditionTests.Reload(g);
        back.Actions.VaryEnergy = false;
        Assert.Equal("睡覺中：還剩 100 回合", back.AutoProgress);
        while (back.TickAuto()) { }
        Assert.False(back.Player.HasEffect<AsleepEffect>());
        Assert.InRange(back.TurnsSurvived - g.TurnsSurvived, 99, 101);
    }

    [Theory]
    [InlineData(50)]
    [InlineData(150)]
    public void 迅捷不同_睡到一半存檔_讀回來醒來的時刻不變_疲勞與短休次數不動(int speed)
    {
        var (g, bed) = Bedroom(0);
        g.Player.GetStat(Stats.Speed)!.BaseValue = speed;
        g.Player.AddPart(new Fatigue { Value = 20000, ShortRests = 2 });
        var wake = g.TurnsSurvived + 375;
        Assert.True(g.Sleep(bed, 375));
        while (g.TurnsSurvived < wake - 200) Assert.True(g.TickAuto());
        var back = ConditionTests.Reload(g);
        Assert.Equal($"睡覺中：還剩 {wake - g.TurnsSurvived} 回合", back.AutoProgress);
        while (back.TickAuto()) { }
        Assert.Equal(wake, back.TurnsSurvived);
        // 醒來那一回合疲勞可能已經開始增加
        Assert.InRange(back.Player.GetPart<Fatigue>()!.Value, 20000, 20020);
        Assert.Equal(0, back.ShortRestsLeft);
    }

    [Fact]
    public void 存檔讀檔接著睡()
    {
        var (g, bed) = Bedroom(0);
        g.Sleep(bed, 150);
        for (var i = 0; i < 50; i++) g.TickAuto();
        var back = ConditionTests.Reload(g);
        back.Actions.VaryEnergy = false;
        Assert.Equal(AutoKind.Sleep, back.AutoKind);
        var ticks = 1;
        while (back.TickAuto()) ticks++;
        Assert.Equal(100, ticks);
        Assert.Equal(g.TurnsSurvived + 100, back.TurnsSurvived);
        Assert.True(Assert.Single(back.Player.Effects) is ProneEffect { Voluntary: true });
    }

    [Theory]
    [InlineData("壞了")]
    [InlineData("有別人")]
    [InlineData("看到狼")]
    public void 不能睡的時候各寫一句_不花時間(string why)
    {
        var (g, bed) = Bedroom();
        if (why == "壞了") bed.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite });
        if (why == "有別人") ConditionTests.Put(g, "Villager", 1, 0, hostile: false);
        if (why == "看到狼")
        {
            ConditionTests.Put(g, "Wolf", 9, 0);
            g.Wait();
        }
        var start = g.Actions.Segments;
        Assert.False(g.Sleep(bed, 150));
        Assert.Contains(why, g.Log[^1]);
        Assert.Equal(start, g.Actions.Segments);
        Assert.False(g.AutoRunning);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 床被打壞或不在了就醒_不暈眩(bool broken)
    {
        var (g, bed) = Bedroom(0);
        g.Sleep(bed, 150);
        g.TickAuto();
        if (broken) Damage.Deal(bed, 250);
        else g.Zone.Remove(bed);
        Assert.False(g.AutoRunning);
        Assert.True(Assert.Single(g.Player.Effects) is ProneEffect);
        Assert.Contains(broken ? "你停下睡覺，因為床壞了。" : "你停下睡覺，因為床不在了。", g.Log);
    }

    [Fact]
    public void 睡著時中了不會受傷的狀態不會醒()
    {
        var (g, bed) = Bedroom(0);
        g.Sleep(bed, 150);
        g.TickAuto();
        g.Player.ApplyEffect(new ShakenEffect { Duration = 5 });
        Assert.True(g.TickAuto());
        Assert.True(g.Player.HasEffect<AsleepEffect>());
        // 睡著又麻痺，按鍵醒來還是動不了，時間跑到能動為止
        g.Player.ApplyEffect(new ParalyzedEffect { Duration = 10 });
        g.InterruptAuto("你按了鍵");
        Assert.False(g.Player.CannotAct);
    }

    [Fact]
    public void 不是自願睡著的_時間一口氣跑到醒來_按鍵叫不醒()
    {
        var (g, _) = Bedroom();
        g.Player.ApplyEffect(new AsleepEffect { Duration = 20 });
        var start = g.TurnsSurvived;
        g.InterruptAuto("你按了鍵");
        Assert.True(g.Player.HasEffect<AsleepEffect>());
        g.Wait();
        Assert.False(g.Player.HasEffect<AsleepEffect>());
        // 睡著那一刻丟掉的一次行動，加上睡的 20 回合，再加站起來
        Assert.False(g.Player.HasEffect<ProneEffect>());
        Assert.Equal(22, g.TurnsSurvived - start);
        Assert.False(g.Player.ApplyEffect(new AsleepEffect { Duration = 20 }));
    }

    // 睡別人的床記一筆闖入（−25），小事不計較；之前偷過（−30）的加起來低於 −50 才翻臉（W4「動村民的東西」）
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 睡別人的床_平常不計較_之前偷過的翻臉就不能睡(bool stole)
    {
        var (g, bed) = Bedroom();
        bed.GetPart<Physics>()!.Owner = "Village:1.1";
        var villager = ConditionTests.Put(g, "Villager", 5, 0, hostile: false);
        var brain = villager.GetPart<Brain>()!;
        brain.Faction = "Village:1.1";
        if (stole) brain.AddOpinion(g.Player, OpinionKind.Theft, g.TurnsSurvived, 1.5);
        g.Wait();
        Assert.False(g.IsHostile(villager));
        Assert.True(g.WouldOffend(bed));
        Assert.True(g.UseOf(bed) is { Command: Bed.SleepOn, TouchesOwned: true });
        Assert.Equal(!stole, g.Sleep(bed, 150));
        Assert.True(brain.HasOpinion(g.Player, OpinionKind.Trespass));
        Assert.Equal(stole, g.IsHostile(villager));
        Assert.Equal(stole, g.Log.Contains("看到村民，不能睡覺。"));
    }

    [Fact]
    public void 村莊裡的床都能睡()
    {
        var g = new GameState(5);
        Assert.NotEmpty(g.Zone.AllObjects().Where(o => o.HasPart<Bed>()));
    }
}
