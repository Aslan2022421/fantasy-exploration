using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// U1 不能行動與站不穩：昏迷、麻痺、力竭、暈眩、倒地，以及打不能動的目標
public class ConditionTests
{
    public ConditionTests() => TestData.Load();

    // 整區只留冒險者（連地面都拿掉，跑很多回合才快），站在 (40, 12)，時間不浮動
    internal static GameState Field(int seed = 5)
    {
        var g = new GameState(seed, openField: true);
        TestData.NeverThirsty(g);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player).ToList())
            g.Zone.Remove(o);
        g.Zone.TryMove(g.Player, 40, 12);
        g.Actions.VaryEnergy = false;
        g.Wait();
        return g;
    }

    internal static GameObject Put(GameState g, string blueprint, int dx, int dy, bool hostile = true)
    {
        var o = GameObjectFactory.Create(blueprint);
        // 身上隨機帶的東西拿掉，不然剛好是弓或匕首時會射、會丟
        if (o.IsCreature) o.GetPart<Inventory>()?.Objects.Clear();
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        if (o.GetPart<Brain>() is { } b) { b.Wanders = false; TestData.SetHostile(o, hostile); }
        if (o.IsCreature) o.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        return o;
    }

    internal static GameState Reload(GameState g)
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe-cond-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            return SaveGame.Load(path)!;
        }
        finally { File.Delete(path); }
    }

    internal static string Numbers(GameObject o) =>
        string.Join(';', o.Statistics.Values.Where(s => s.Name != Stats.Energy && s.Name != Stats.Hitpoints).OrderBy(s => s.Name).Select(s => $"{s.Name}={s.Value}"))
        + $";AV={o.ArmorValue};DV={o.DodgeValue};MA={o.MentalArmor}";

    private static Effect Make(string name, int duration) => name switch
    {
        "昏迷" => new StunEffect { Duration = duration, SaveTarget = 99 },
        "麻痺" => new ParalyzedEffect { Duration = duration },
        "力竭" => new ExhaustedEffect { Duration = duration },
        "暈眩" => new DazedEffect { Duration = duration },
        _ => new ProneEffect(),
    };

    [Theory]
    [InlineData("昏迷")]
    [InlineData("麻痺")]
    [InlineData("力竭")]
    [InlineData("暈眩")]
    [InlineData("倒地")]
    public void 掛上_存檔讀檔_時間到_數值跟掛上前一樣(string name)
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0, hostile: false);
        var before = Numbers(goat);
        Assert.True(goat.ApplyEffect(Make(name, 5)));
        Assert.Contains(g.Log, l => l.StartsWith("山羊") && l.Contains(name));
        var during = Numbers(goat);
        if (name != "力竭") Assert.NotEqual(before, during);
        var back = Reload(g);
        var again = back.Zone.AllObjects().Single(o => o.Blueprint == "Goat");
        Assert.Equal(during, Numbers(again));
        Assert.Contains(again.Effects, e => e.Name == name);
        back.Actions.VaryEnergy = false;
        // 昏迷擲出 20 會提早醒，所以只看最後有沒有解除
        for (var i = 0; i < 8; i++) back.Wait();
        Assert.Empty(again.Effects);
        Assert.Equal(before, Numbers(again));
    }

    [Fact]
    public void 昏迷又中一次_時間相加_難度取高()
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0, hostile: false);
        goat.ApplyEffect(new StunEffect { Duration = 3, SaveTarget = 25 });
        goat.ApplyEffect(new StunEffect { Duration = 4, SaveTarget = 20 });
        var stun = Assert.Single(goat.Effects.OfType<StunEffect>());
        Assert.Equal((7, 25), (stun.Duration, stun.SaveTarget));
    }

    [Fact]
    public void 麻痺取較久的_力竭也是_倒地不會再倒()
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0, hostile: false);
        foreach (var d in new[] { 3, 6, 2 })
        {
            goat.ApplyEffect(new ParalyzedEffect { Duration = d });
            goat.ApplyEffect(new ExhaustedEffect { Duration = d });
        }
        Assert.Equal(6, Assert.Single(goat.Effects.OfType<ParalyzedEffect>()).Duration);
        Assert.Equal(6, Assert.Single(goat.Effects.OfType<ExhaustedEffect>()).Duration);
        Assert.True(goat.ApplyEffect(new ProneEffect()));
        Assert.False(goat.ApplyEffect(new ProneEffect()));
        var other = Put(g, "Goat", 5, 0);
        other.Tags["NoProne"] = "";
        Assert.False(other.ApplyEffect(new ProneEffect()));
    }

    [Fact]
    public void 暈眩又暈眩變成昏迷一回合_昏迷中暈眩不倒數()
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0, hostile: false);
        goat.ApplyEffect(new DazedEffect { Duration = 9 });
        Assert.Equal((10, 2, 90), (goat.Stat(Stats.Agility), goat.Stat(Stats.Intelligence), goat.Stat(Stats.MoveSpeed)));
        goat.ApplyEffect(new DazedEffect { Duration = 50 });
        Assert.Equal((1, 30), (goat.GetEffect<StunEffect>()!.Duration, goat.GetEffect<StunEffect>()!.SaveTarget));
        Assert.Equal(9, goat.GetEffect<DazedEffect>()!.Duration);
        // 體質 14 擲不過難度 30（擲出 20 除外）：昏迷的那一次行動，暈眩不倒數
        goat.GetEffect<StunEffect>()!.Duration = 3;
        goat.GetEffect<StunEffect>()!.SaveTarget = 99;
        g.Wait();
        if (goat.HasEffect<StunEffect>()) Assert.Equal(9, goat.GetEffect<DazedEffect>()!.Duration);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 昏迷的人每次輪到自己擲體質_比例跟難度一致()
    {
        // 體質 16（修正 0）對難度 15：擲出 15 以上，30%
        var g = Field();
        var woke = 0;
        const int times = 4000;
        var goat = Put(g, "Villager", 3, 0, hostile: false);
        for (var i = 0; i < times; i++)
        {
            goat.ApplyEffect(new StunEffect { Duration = 5 });
            g.Wait();
            if (!goat.HasEffect<StunEffect>()) woke++;
            else goat.RemoveEffect(goat.GetEffect<StunEffect>()!);
        }
        Assert.InRange(woke / (double)times, 0.27, 0.33);
    }

    [Fact]
    public void 不能行動的敵人不會打人_也不能說話()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 1, 0);
        wolf.GetPart<Brain>()!.Locked = true;
        wolf.ApplyEffect(new ParalyzedEffect { Duration = 20 });
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.DoesNotContain(g.Log, l => l.StartsWith("狼") && l.Contains("你"));
        var villager = Put(g, "Villager", 0, 1, hostile: false);
        villager.ApplyEffect(new ExhaustedEffect { Duration = 20 });
        Assert.False(g.CanTalk(villager, out var why));
        Assert.Equal("村民現在不能說話。", why);
    }

    [Fact]
    public void 冒險者昏迷會跳過行動_時間照樣過()
    {
        var g = Field();
        var start = g.TurnsSurvived;
        g.Player.ApplyEffect(new ParalyzedEffect { Duration = 6 });
        g.Wait();
        Assert.False(g.Player.HasEffect<ParalyzedEffect>());
        Assert.Equal(6, g.TurnsSurvived - start);
        Assert.Contains("你麻痺了！", g.Log);
    }

    [Fact]
    public void 倒地下次輪到自己自動站起_花一個動作()
    {
        var g = Field();
        var start = g.TurnsSurvived;
        Assert.True(g.Player.ApplyEffect(new ProneEffect()));
        Assert.Equal((10, 20), (g.Player.Stat(Stats.Agility), g.Player.Stat(Stats.MoveSpeed)));
        // 等待（1 回合）、站起（1 回合）；掛上時攢好的能量不變
        g.Wait();
        Assert.False(g.Player.HasEffect<ProneEffect>());
        Assert.Contains("你站起來了。", g.Log);
        Assert.Equal(2, g.TurnsSurvived - start);
    }

    [Fact]
    public void 自願躺下的走動時才站起_多花一個動作()
    {
        var g = Field();
        g.Player.ApplyEffect(new ProneEffect { Voluntary = true });
        g.Wait();
        g.Wait();
        Assert.True(g.Player.HasEffect<ProneEffect>());
        var (x, start) = (g.Player.X, g.TurnsSurvived);
        g.PlayerStep(1, 0);
        Assert.Equal(x + 1, g.Player.X);
        Assert.False(g.Player.HasEffect<ProneEffect>());
        Assert.Equal(2, g.TurnsSurvived - start);
    }

    [Fact]
    public void 中了負面效果_自動動作停下()
    {
        var g = Field();
        Assert.True(g.StartWait(50));
        Assert.True(g.TickAuto());
        g.Player.ApplyEffect(new DazedEffect { Duration = 5 });
        Assert.False(g.AutoRunning);
        Assert.Equal("你停下等待，因為你暈眩了。", g.Log[^1]);
    }

    // ---- 閃避值當 0 ----

    [Theory]
    [InlineData("昏迷")]
    [InlineData("麻痺")]
    public void 閃避值當零_近戰與弓箭的命中率都跟著變_跟實際比例一致(string name)
    {
        var g = Field();
        var goblin = Put(g, "Goblin", 1, 0);
        goblin.GetStat(Stats.DV)!.BaseValue = 6;
        Assert.Equal(12, goblin.DodgeValue);
        goblin.ApplyEffect(Make(name, 9000));
        Assert.Equal(0, goblin.DodgeValue);

        var rng = new Random(7);
        var sword = g.Body.In("RightHand")!.GetPart<MeleeWeapon>()!;
        const int times = 20000;
        var results = Enumerable.Range(0, times).Select(_ => MeleeCombat.Resolve(g.Player, goblin, sword, rng)).ToList();
        Assert.Equal(MeleeCombat.HitPercent(g.Player.StatMod(Stats.Agility) + sword.HitBonus, 0), results[0].HitPercent);
        Assert.InRange(results.Count(r => r.Hit) * 100.0 / times, results[0].HitPercent - 1.5, results[0].HitPercent + 1.5);
        // 走不動的閃不掉箭；醒了就照閃避值
        Assert.Equal(100, MissileCombat.DodgeCheckPercent(g.Player, goblin));
        goblin.RemoveEffects(_ => true);
        Assert.Equal(MeleeCombat.HitPercent(0, 12 - MissileCombat.DodgePenalty), MissileCombat.DodgeCheckPercent(g.Player, goblin));
    }

    [Fact]
    public void 力竭不影響閃避值_本來就是負的不會變高()
    {
        var g = Field();
        var goblin = Put(g, "Goblin", 1, 0);
        var before = goblin.DodgeValue;
        goblin.ApplyEffect(new ExhaustedEffect { Duration = 5 });
        Assert.Equal(before, goblin.DodgeValue);
        goblin.GetStat(Stats.DV)!.BaseValue = -10;
        goblin.ApplyEffect(new ParalyzedEffect { Duration = 5 });
        Assert.Equal(-4, goblin.DodgeValue);
    }

    [Fact]
    public void 不能行動的人換不了位置()
    {
        var g = Field();
        var villager = Put(g, "Villager", 1, 0, hostile: false);
        villager.ApplyEffect(new ParalyzedEffect { Duration = 9 });
        var x = g.Player.X;
        g.PlayerStep(1, 0);
        Assert.Equal(x, g.Player.X);
        Assert.Equal("村民動不了。", g.Log[^1]);
    }
}
