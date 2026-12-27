using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// U3 其餘的狀態：卡住、動不了、混亂、恐懼、發抖、羞恥、跛腳、失明、破甲
public class HinderTests
{
    public HinderTests() => TestData.Load();

    private static GameState Field(int seed = 5) => ConditionTests.Field(seed);
    private static GameObject Put(GameState g, string bp, int dx, int dy, bool hostile = false) => ConditionTests.Put(g, bp, dx, dy, hostile);

    private static Effect Make(string name, int duration) => name switch
    {
        "卡住" => new StuckEffect { Duration = duration },
        "動不了" => new ImmobilizedEffect(),
        "混亂" => new ConfusedEffect { Duration = duration, Level = 3, MentalPenalty = 2 },
        "恐懼" => new TerrifiedEffect { Duration = duration, AtX = 70, AtY = 12 },
        "發抖" => new ShakenEffect { Duration = duration, Level = 3 },
        "羞恥" => new ShamedEffect { Duration = duration },
        "跛腳" => new HobbledEffect { Duration = duration },
        "失明" => new BlindEffect { Duration = duration },
        _ => new ShatterArmorEffect { Duration = duration, Penalty = 2 },
    };

    public static TheoryData<string> Names => new() { "卡住", "動不了", "混亂", "恐懼", "發抖", "羞恥", "跛腳", "失明", "破甲" };

    [Theory]
    [MemberData(nameof(Names))]
    public void 掛上_存檔讀檔_時間到_數值跟掛上前一樣(string name)
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0);
        var before = ConditionTests.Numbers(goat);
        Assert.True(goat.ApplyEffect(Make(name, 5)));
        Assert.Contains(g.Log, l => l.StartsWith("山羊"));
        var during = ConditionTests.Numbers(goat);
        if (name is not ("卡住" or "動不了" or "恐懼" or "失明")) Assert.NotEqual(before, during);
        var back = ConditionTests.Reload(g);
        back.Actions.VaryEnergy = false;
        var again = back.Zone.AllObjects().Single(o => o.Blueprint == "Goat");
        Assert.Equal(during, ConditionTests.Numbers(again));
        Assert.Equal(name, Assert.Single(again.Effects).Name);
        if (name == "動不了") again.RemoveEffects(_ => true);
        for (var i = 0; i < 7; i++) back.Wait();
        Assert.Empty(again.Effects);
        Assert.Equal(before, ConditionTests.Numbers(again));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void 再掛一次不會多一個(string name)
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0);
        goat.ApplyEffect(Make(name, 5));
        goat.ApplyEffect(Make(name, 9));
        var e = Assert.Single(goat.Effects);
        Assert.Equal(name switch { "卡住" or "混亂" or "羞恥" => 5, "動不了" => 1, _ => 9 }, e.Duration);
        if (name == "破甲") Assert.Equal(0, goat.ArmorValue);
    }

    // ---- 卡住、動不了 ----

    [Fact]
    public void 卡住時走開要擲力量_比例跟難度一致_沒過留在原地花一個動作()
    {
        var g = Field();
        var free = 0;
        const int times = 3000;
        for (var i = 0; i < times; i++)
        {
            g.Player.ApplyEffect(new StuckEffect { Duration = 50 });
            var (x, start) = (g.Player.X, g.TurnsSurvived);
            g.PlayerStep(i % 2 == 0 ? 1 : -1, 0);
            Assert.Equal(1, g.TurnsSurvived - start);
            if (g.Player.X != x) { free++; Assert.False(g.Player.HasEffect<StuckEffect>()); }
            else Assert.True(g.Player.HasEffect<StuckEffect>());
            g.Player.RemoveEffects(_ => true);
            if (g.Player.X is < 10 or > 70) { g.Zone.TryMove(g.Player, 40, 12); }
        }
        // 力量 16 對難度 15：30%
        Assert.InRange(free / (double)times, 0.27, 0.33);
    }

    // 每一種離開那一格、近戰攻擊的入口都擋得到
    [Theory]
    [InlineData("走路")]
    [InlineData("換位")]
    [InlineData("開門")]
    [InlineData("跨區")]
    [InlineData("下樓")]
    [InlineData("世界地圖")]
    [InlineData("自動走")]
    [InlineData("探索")]
    [InlineData("自動攻擊")]
    [InlineData("撞上去打")]
    [InlineData("強制攻擊")]
    [InlineData("選格攻擊")]
    [InlineData("選單攻擊")]
    public void 卡住時每一個入口都走不開_打不到(string how)
    {
        var g = Field();
        if (how == "跨區") g.Zone.TryMove(g.Player, Zone.Width - 1, 12);
        GameObject? foe = null;
        switch (how)
        {
            case "換位": Put(g, "Villager", 1, 0); break;
            case "開門": g.Zone.Add(GameObjectFactory.Create("Door"), g.Player.X + 1, g.Player.Y); break;
            case "下樓": g.Zone.Add(GameObjectFactory.Create("StairsDown"), g.Player.X, g.Player.Y); break;
            case "自動攻擊" or "撞上去打" or "強制攻擊" or "選格攻擊" or "選單攻擊": foe = Put(g, "Goat", 1, 0, hostile: how is "自動攻擊" or "撞上去打"); break;
        }
        foe?.ApplyEffect(new ParalyzedEffect { Duration = 999 });
        g.Wait();
        g.Player.ApplyEffect(new StuckEffect { Duration = 50, SaveTarget = 99 });
        // 擲出 20 一定過，所以挑一個沒擲出 20 的時候：試到有一次沒過為止
        var (zone, x, y, start) = (g.Zone, g.Player.X, g.Player.Y, g.TurnsSurvived);
        switch (how)
        {
            case "下樓": g.Climb(down: true); break;
            case "世界地圖": g.EnterWorldMap(); break;
            case "自動走": Assert.True(g.StartWalkTo(x - 10, y)); g.TickAuto(); break;
            case "探索": Array.Clear(g.Zone.Seen); Assert.True(g.StartExplore()); g.TickAuto(); break;
            case "自動攻擊": g.SetTarget(foe); g.StartAutoAttack(); g.TickAuto(); break;
            case "強制攻擊": g.ForceAttack(1, 0); break;
            case "選格攻擊": g.ForceAttackCell(x + 1, y); break;
            case "選單攻擊": g.AttackObject(foe!); break;
            default: g.PlayerStep(1, 0); break;
        }
        Assert.Contains("你掙脫不開。", g.Log);
        Assert.Equal((zone, x, y), (g.Zone, g.Player.X, g.Player.Y));
        Assert.False(g.AutoRunning);
        Assert.Equal(1, g.TurnsSurvived - start);
        if (foe != null) Assert.Equal((0, how is "自動攻擊" or "撞上去打"), (foe.GetStat(Stats.Hitpoints)!.Penalty, g.IsHostile(foe)));
    }

    [Fact]
    public void 卡住的生物走不開也打不到_換區就解除()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 4, 0, hostile: true);
        wolf.GetPart<Brain>()!.Locked = true;
        wolf.ApplyEffect(new StuckEffect { Duration = 4, SaveTarget = 60 });
        g.Wait();
        if (wolf.HasEffect<StuckEffect>()) Assert.Equal(g.Player.X + 4, wolf.X);
        g.Player.ApplyEffect(new StuckEffect { Duration = 500, SaveTarget = 60 });
        g.GoTo(g.Zone.WX + 1, g.Zone.WY);
        Assert.False(g.Player.HasEffect<StuckEffect>());
    }

    [Fact]
    public void 動不了的人倒地站不起來_但能攻擊()
    {
        var g = Field();
        var goat = Put(g, "Goat", 1, 0);
        goat.ApplyEffect(new ParalyzedEffect { Duration = 999 });
        g.Player.ApplyEffect(new ImmobilizedEffect { SaveTarget = 60 });
        g.Player.ApplyEffect(new ProneEffect());
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.True(g.Player.HasEffect<ProneEffect>());
        for (var i = 0; i < 40; i++) g.ForceAttack(1, 0);
        Assert.True(goat.GetStat(Stats.Hitpoints)!.Penalty > 0);
        // 走得開的那一次：掙脫、站起來、走過去
        g.Player.GetEffect<ImmobilizedEffect>()!.SaveTarget = -50;
        var x = g.Player.X;
        for (var i = 0; i < 20 && g.Player.X == x; i++) g.PlayerStep(-1, 0);
        // 打中要害會濺到血，不算
        Assert.Empty(g.Player.Effects.Where(e => e is not LiquidEffect));
    }

    // ---- 混亂 ----

    [Fact]
    public void 混亂的生物一半亂走_一成亂打_其餘照常()
    {
        var g = Field();
        var moved = 0;
        const int times = 3000;
        var goat = Put(g, "Goat", 10, 0);
        goat.ApplyEffect(new ConfusedEffect { Duration = Effect.Indefinite });
        for (var i = 0; i < times; i++)
        {
            var at = (goat.X, goat.Y);
            g.Wait();
            if ((goat.X, goat.Y) != at) moved++;
            if (goat.X is < 45 or > 75 || goat.Y is < 3 or > 21) g.Zone.TryMove(goat, 60, 12);
        }
        // 照常的那四成是走回出生點；拿掉出生點就只剩亂走
        Assert.True(moved / (double)times > 0.4);
        goat.GetPart<Brain>()!.HomeX = goat.X;
        goat.GetPart<Brain>()!.HomeY = goat.Y;
        moved = 0;
        for (var i = 0; i < times; i++)
        {
            var at = (goat.X, goat.Y);
            (goat.GetPart<Brain>()!.HomeX, goat.GetPart<Brain>()!.HomeY) = at;
            g.Wait();
            if ((goat.X, goat.Y) != at) moved++;
            if (goat.X is < 45 or > 75 || goat.Y is < 3 or > 21) g.Zone.TryMove(goat, 60, 12);
        }
        Assert.InRange(moved / (double)times, 0.46, 0.54);
    }

    [Fact]
    public void 混亂的生物打到別的東西_不會變成冒險者的目標()
    {
        var g = Field();
        var goblin = Put(g, "Goblin", 5, 0);
        goblin.ApplyEffect(new ConfusedEffect { Duration = Effect.Indefinite });
        var goat = Put(g, "Goat", 6, 0);
        goat.ApplyEffect(new ParalyzedEffect { Duration = Effect.Indefinite });
        for (var i = 0; i < 200; i++)
        {
            goblin.ApplyEffect(new ImmobilizedEffect { SaveTarget = 999 });
            g.Wait();
        }
        Assert.True(goat.GetStat(Stats.Hitpoints)!.Penalty > 0);
        Assert.Null(g.Target);
        Assert.Contains(g.Log, l => l.StartsWith("哥布林") && l.Contains("山羊"));
    }

    // ---- 恐懼 ----

    [Fact]
    public void 恐懼的敵人只顧著逃_時間到才回頭()
    {
        var g = Field();
        var goblin = Put(g, "Goblin", 1, 0, hostile: true);
        goblin.GetPart<Brain>()!.Locked = true;
        goblin.ApplyEffect(new TerrifiedEffect { Duration = 6, Source = g.Player });
        for (var i = 0; i < 6; i++) g.Wait();
        Assert.Equal(g.Player.X + 7, goblin.X);
        Assert.DoesNotContain(g.Log, l => l.StartsWith("哥布林") && l.Contains("中你"));
        for (var i = 0; i < 3; i++) g.Wait();
        Assert.True(goblin.X < g.Player.X + 7);
    }

    [Fact]
    public void 冒險者恐懼時會被迫跑_存檔讀檔還記得怕誰_自動動作停下()
    {
        var g = Field();
        var goat = Put(g, "Goat", 2, 0);
        goat.ApplyEffect(new ParalyzedEffect { Duration = 999 });
        g.Player.ApplyEffect(new TerrifiedEffect { Duration = 5, Source = goat });
        var back = ConditionTests.Reload(g);
        back.Actions.VaryEnergy = false;
        var x = back.Player.X;
        back.StartWait(20);
        back.TickAuto();
        Assert.False(back.AutoRunning);
        Assert.Equal(x - 5, back.Player.X);
        Assert.False(back.Player.HasEffect<TerrifiedEffect>());
    }

    [Fact]
    public void 新的恐懼換掉舊的()
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0);
        goat.ApplyEffect(new TerrifiedEffect { Duration = 9, AtX = 1, AtY = 1 });
        goat.ApplyEffect(new TerrifiedEffect { Duration = 3, Source = g.Player });
        var t = Assert.Single(goat.Effects.OfType<TerrifiedEffect>());
        Assert.Equal((3, true), (t.Duration, t.OfPlayer));
    }

    // ---- 數值 ----

    [Fact]
    public void 羞恥與跛腳的數字()
    {
        var g = Field();
        g.Player.ApplyEffect(new ShamedEffect { Duration = 5 });
        Assert.Equal((12, 12, 90, -4), (g.Player.Stat(Stats.Perception), g.Player.Stat(Stats.Charisma), g.Player.Stat(Stats.Speed), g.Player.Stat(Stats.DV)));
        // 命中也 -4：近戰、射箭都算
        var goblin = Put(g, "Goblin", 1, 0);
        var sword = g.Body.In("RightHand")!.GetPart<MeleeWeapon>()!;
        int Hit() => MeleeCombat.Resolve(g.Player, goblin, sword, new Random(1)).HitPercent;
        var (melee, arrow) = (Hit(), MissileCombat.DodgeCheckPercent(g.Player, goblin));
        g.Player.RemoveEffects(e => e is ShamedEffect);
        Assert.Equal((melee + 20, arrow + 20), (Hit(), MissileCombat.DodgeCheckPercent(g.Player, goblin)));
        g.Player.ApplyEffect(new HobbledEffect { Duration = 5 });
        Assert.Equal(50, g.PlayerMoveSpeed);
    }

    [Fact]
    public void 破甲掛在護甲上_那一件扣_最多扣到零_看得出來()
    {
        var g = Field();
        var armor = g.Body.In("Body")!;
        var (total, own) = (g.Player.ArmorValue, armor.WornArmorValue);
        Assert.True(own > 0);
        armor.ApplyEffect(new ShatteredArmorEffect { Duration = 30, Amount = 1 });
        Assert.Equal(total - 1, g.Player.ArmorValue);
        Assert.Contains("（破甲）", armor.Name);
        armor.ApplyEffect(new ShatteredArmorEffect { Duration = 5, Amount = 99 });
        Assert.Equal((0, total - own), (armor.WornArmorValue, g.Player.ArmorValue));
        Assert.Equal(30, armor.GetEffect<ShatteredArmorEffect>()!.Duration);
        var back = ConditionTests.Reload(g);
        Assert.Equal(total - own, back.Player.ArmorValue);
        for (var i = 0; i < 31; i++) back.Wait();
        Assert.Equal(total, back.Player.ArmorValue);
        Assert.False(g.Body.In("RightHand")!.ApplyEffect(new ShatteredArmorEffect { Duration = 5 }));
    }

    // ---- 失明 ----

    [Fact]
    public void 失明時什麼都看不到_身邊三格記成看過_恢復後看得到()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 3, 0, hostile: true);
        var villager = Put(g, "Villager", 0, 1);
        foreach (var c in new[] { wolf, villager }) c.ApplyEffect(new ParalyzedEffect { Duration = 999 });
        g.Wait();
        g.SetTarget(wolf);
        Assert.NotEmpty(g.VisibleFoes);
        g.Player.ApplyEffect(new BlindEffect { Duration = 4 });
        Assert.Equal(1, g.Visible.Cast<bool>().Count(v => v));
        Assert.True(g.Visible[g.Player.X, g.Player.Y]);
        Assert.Empty(g.VisibleFoes);
        // 瞄準、空白鍵、強制攻擊選格都不洩漏
        Assert.Null(g.DefaultAimTarget);
        Assert.Null(g.Aim(wolf.X, wolf.Y).Target);
        Assert.Null(g.AimThrow(wolf.X, wolf.Y).Target);
        Assert.DoesNotContain(villager, g.UsableNearby);
        Array.Clear(g.Zone.Seen);
        g.Wait();
        Assert.True(g.Seen[g.Player.X + 3, g.Player.Y]);
        Assert.False(g.Seen[g.Player.X + 4, g.Player.Y]);
        for (var i = 0; i < 4; i++) g.Wait();
        Assert.True(g.Visible[wolf.X, wolf.Y]);
    }

    [Fact]
    public void 失明不影響命中與閃避()
    {
        var g = Field();
        var before = ConditionTests.Numbers(g.Player);
        g.Player.ApplyEffect(new BlindEffect { Duration = 4 });
        Assert.Equal(before, ConditionTests.Numbers(g.Player));
    }
}
