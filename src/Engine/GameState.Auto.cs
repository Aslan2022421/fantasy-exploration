namespace FantasyExploration.Engine;

// 自動動作（等待、休息；S2 起中斷規則讓自動走路、探索、攻擊共用）。一次只跑一回合：
// 畫面每隔一段時間呼叫 TickAuto，跑完一回合就重畫，途中可以被打斷。
// 看得到敵人就不讓開始，訊息寫看到誰；進行的進度寫在 AutoProgress，做完在訊息寫結束
public enum AutoKind { None, Wait, Rest, RestToDay, Walk, Explore, AutoAttack, Sleep, Dig, RestParty, Write }

public sealed partial class GameState
{
    private AutoKind autoKind = AutoKind.None;
    private int autoTotal, autoDone;
    private int autoLastHp;
    // 上一次被打斷的自動動作（自動走路、探索、休息），等待選單的「繼續剛才的事」用
    private AutoKind pausedKind = AutoKind.None;
    private int pausedWalkX, pausedWalkY;
    private GameObject? pausedUseTarget;

    public bool CanResume => pausedKind != AutoKind.None;

    // 繼續剛才的事的說明
    public string ResumeText => pausedKind switch
    {
        AutoKind.Walk => $"繼續走到（{pausedWalkX}, {pausedWalkY}）",
        AutoKind.Explore => "繼續探索",
        AutoKind.Rest or AutoKind.RestToDay or AutoKind.RestParty => "繼續休息",
        _ => "",
    };

    // 等 N 回合上次輸入的數字（等待視窗的預設值）
    public int LastWaitCount { get; set; } = 20;

    public AutoKind AutoKind => autoKind;
    public bool AutoRunning => autoKind != AutoKind.None;

    // 中斷訊息裡「在做的事」
    public string AutoName => autoKind switch
    {
        AutoKind.Wait => "等待",
        AutoKind.Rest or AutoKind.RestToDay or AutoKind.RestParty => "休息",
        AutoKind.Walk => "走路",
        AutoKind.Explore => "探索",
        AutoKind.AutoAttack => "攻擊",
        AutoKind.Sleep => "睡覺",
        AutoKind.Dig => "挖掘",
        AutoKind.Write => writing == WritingKind.Poem ? "寫詩" : "作曲",
        _ => "",
    };

    // 畫面每隔幾毫秒呼叫一次 TickAuto：等待與休息 20ms，會動的照 GameOptions.AutoexploreRatePerSecond（0 是不限）
    public int AutoStepMs => autoKind switch
    {
        AutoKind.Walk or AutoKind.AutoAttack or AutoKind.Dig or AutoKind.Explore => Options.AutoexploreRatePerSecond > 0 ? 1000 / Options.AutoexploreRatePerSecond : 0,
        _ => 20,
    };

    // 最下面一行寫的進度
    public string AutoProgress => autoKind switch
    {
        AutoKind.Wait => $"等待中：第 {Math.Min(autoDone + 1, autoTotal)} 回合（剩 {Math.Max(0, autoTotal - autoDone)} 回合）",
        AutoKind.Rest => $"休息中：第 {autoDone} 回合",
        AutoKind.RestToDay => $"休息到天亮：還剩 {Now.TurnsUntilDay} 回合",
        AutoKind.Walk => $"走路中：還剩 {Math.Max(Math.Abs(walkX - Player.X), Math.Abs(walkY - Player.Y))} 格",
        AutoKind.Explore => "探索中",
        AutoKind.Dig => $"挖掘中：還剩 {digLine.Count} 格",
        AutoKind.Sleep => $"睡覺中：還剩 {VoluntarySleep?.Duration ?? 0} 回合",
        AutoKind.AutoAttack => Target != null ? $"攻擊中：還剩 {Math.Max(Math.Abs(Target.X - Player.X), Math.Abs(Target.Y - Player.Y))} 格" : "攻擊中",
        AutoKind.Write => $"{AutoName}中：還剩 {Math.Max(0, autoTotal - autoDone)} 回合",
        _ => "",
    };

    // 打斷自動動作的那一格（看到敵人時），畫面閃紅框用
    public (int x, int y)? InterruptCell { get; private set; }

    public void ClearInterruptCell() => InterruptCell = null;

    // 看得到的敵對生物
    public List<GameObject> VisibleFoes => Zone.Creatures
        .Where(o => IsFoe(o) && Visible[o.X, o.Y])
        .OrderBy(o => Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y))).ToList();

    // 會打斷自動動作的敵人：照選項忽略弱於某難度或遠於某格的；休息時一律不忽略
    private List<GameObject> InterruptingFoes(bool resting)
    {
        var foes = VisibleFoes;
        if (resting) return foes;
        foes.RemoveAll(o => o == walkTowardFoe);
        if (Options.IgnoreBeyondDistance is { } far)
            foes = foes.Where(o => Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y)) <= far).ToList();
        if (Options.IgnoreBelowDifficulty is { } weak)
            foes = foes.Where(o => Difficulty.Value(Player, o) >= weak).ToList();
        return foes;
    }

    // 可以看到敵人就不讓開始等待或休息，寫看到誰
    private bool VisibleFoesBlock(string what, bool resting)
    {
        var foes = InterruptingFoes(resting);
        if (foes.Count == 0) return false;
        Log.Add($"看到{string.Join("、", foes.Select(f => f.Name).Distinct())}，不能開始{what}。");
        return true;
    }

    private void BeginAuto(AutoKind kind, int total = 0)
    {
        autoKind = kind;
        autoTotal = total;
        autoDone = 0;
        autoLastHp = CurrentHp;
        InterruptCell = null;
        pausedKind = AutoKind.None;
        if (kind != AutoKind.Walk) walkTowardFoe = null;
    }

    // 現在的生命（沒有這項數值算 0）
    private int CurrentHp => Player.GetStat(Stats.Hitpoints)?.Value ?? 0;

    // 著火時不能開始等很多回合、休息、睡覺
    private bool BurningBlock(string what)
    {
        if (!Player.HasEffect<BurningEffect>()) return false;
        Log.Add($"你著火了，不能{what}。");
        return true;
    }

    // 等 turns 回合；0 或已經死了就不做；著火時只能等 1 回合（拍火在 WaitOrBeatFire）
    public bool StartWait(int turns)
    {
        if (PlayerDead || turns <= 0) return false;
        if (turns > 1 && BurningBlock("等待")) return false;
        if (VisibleFoesBlock("等待", resting: false)) return false;
        LastWaitCount = turns;
        BeginAuto(AutoKind.Wait, turns);
        return true;
    }

    // 生命還會自然回復（有 NaturalHealing、沒有中毒、生病或脫水，而且每次輪到累積的量大於 0）
    private bool CanHealNaturally() => Player.GetPart<NaturalHealing>() is not null
        && Player.HealsNaturally && Player.GetPart<Stomach>() is not { Dehydrated: true } && 20 + 2 * Player.StatMod(Stats.Constitution) + 2 * Player.StatMod(Stats.Perception) > 0;

    // 休息到回滿：生命滿了就停；本來就滿或不會自然回血，寫一句並不花時間
    public bool StartRest()
    {
        if (PlayerDead) return false;
        if (BurningBlock("休息")) return false;
        if (Player.GetStat(Stats.Hitpoints) is { Penalty: <= 0 })
        {
            Log.Add("你的生命是滿的。");
            return false;
        }
        if (!CanHealNaturally())
        {
            Log.Add("你不會自然回復生命。");
            return false;
        }
        if (VisibleFoesBlock("休息", resting: true)) return false;
        BeginAuto(AutoKind.Rest);
        return true;
    }

    // 冒險者或兩個區寬以內的同伴受了傷，而且會自然回復（ActionManager 的 r+）
    private bool PartyHeals => Player.GetStat(Stats.Hitpoints) is { Penalty: > 0 } && CanHealNaturally()
        || CompanionsNearby.Any(o => o.GetStat(Stats.Hitpoints) is { Penalty: > 0 } && o.HasPart<NaturalHealing>() && o.HealsNaturally);

    // 休息到同伴也回滿
    public bool StartRestParty()
    {
        if (PlayerDead || BurningBlock("休息")) return false;
        if (!PartyHeals)
        {
            Log.Add("沒有人需要休息。");
            return false;
        }
        if (VisibleFoesBlock("休息", resting: true)) return false;
        BeginAuto(AutoKind.RestParty);
        return true;
    }

    // 休息到天亮：已經是白天就寫現在是白天、不休息；否則等到 Now.IsDay 變成真
    public bool StartRestToDay()
    {
        if (PlayerDead) return false;
        if (BurningBlock("休息")) return false;
        if (Now.IsDay)
        {
            Log.Add("現在是白天。");
            return false;
        }
        if (VisibleFoesBlock("休息", resting: true)) return false;
        BeginAuto(AutoKind.RestToDay);
        return true;
    }

    // 中斷現在的自動動作，寫「你停下…，因為…」；自動走路、探索、休息記得起來，以後可以接著做
    // threat 是因為有敵人（Qud 用暗紅寫）
    public void InterruptAuto(string reason, bool threat = false)
    {
        if (autoKind == AutoKind.None) return;
        var name = AutoName;
        if (autoKind is AutoKind.Walk or AutoKind.Explore or AutoKind.Rest or AutoKind.RestToDay or AutoKind.RestParty)
        {
            pausedKind = autoKind;
            pausedWalkX = walkX;
            pausedWalkY = walkY;
            pausedUseTarget = walkUseTarget;
        }
        autoKind = AutoKind.None;
        AddLine(LogColor.Mark(threat ? 'r' : LogColor.Default, $"你停下{name}，因為{reason}。"));
        if (name == "睡覺") WakePlayer();
    }

    // 冒險者中了負面效果：自動動作停下；睡著的時候只有受傷才會醒，著火也一定會中斷
    internal void InterruptedBy(GameObject who, Effect effect)
    {
        if (who == Player && !(autoKind == AutoKind.Sleep && VoluntarySleep != null && effect is not BurningEffect))
            InterruptAuto(effect.StartText != "" ? $"你{effect.StartText.TrimEnd('！', '。')}" : $"你{effect.Name}");
    }

    // 接著做上一次被打斷的自動走路、探索或休息；沒有就回傳 false
    public bool ResumePaused()
    {
        if (pausedKind == AutoKind.None || PlayerDead) return false;
        var kind = pausedKind;
        var (x, y, use) = (pausedWalkX, pausedWalkY, pausedUseTarget);
        pausedKind = AutoKind.None;
        return kind switch
        {
            AutoKind.Walk => StartWalkTo(x, y, use),
            AutoKind.Explore => StartExplore(),
            AutoKind.Rest => StartRest(),
            AutoKind.RestToDay => StartRestToDay(),
            AutoKind.RestParty => StartRestParty(),
            _ => false,
        };
    }

    // 跑一回合；回傳自動動作是否還在進行。
    // 一次一回合，跑完檢查中斷條件：不能行動、看到敵人、受傷；死了就停（不寫訊息）
    public bool TickAuto()
    {
        if (autoKind == AutoKind.None) return false;
        if (PlayerDead) { autoKind = AutoKind.None; return false; }
        var kind = autoKind;
        autoDone++;
        Actions.PlayerSkipped = false;
        switch (kind)
        {
            case AutoKind.Wait or AutoKind.Rest or AutoKind.RestToDay or AutoKind.RestParty or AutoKind.Sleep or AutoKind.Write:
                Wait();
                break;
            case AutoKind.Walk:
                if (!WalkStep()) return false;
                break;
            case AutoKind.Explore:
                if (!ExploreStep()) return false;
                break;
            case AutoKind.Dig:
                if (!DigStep()) return false;
                break;
            case AutoKind.AutoAttack:
                if (!AttackStep()) return false;
                break;
            default:
                autoKind = AutoKind.None;
                return false;
        }
        if (PlayerDead) { autoKind = AutoKind.None; return false; }
        // 途中已經停下來了（中了負面效果、走不開）
        if (autoKind != kind) return false;
        if (kind == AutoKind.Sleep) return SleepTicked();
        // 這一回合之後有輪到自己卻動不了（昏迷、睡著）：時間已經過了，停下來讓玩家知道
        if (Actions.PlayerSkipped)
        {
            InterruptAuto("你不能行動");
            return false;
        }
        if (kind != AutoKind.AutoAttack && CheckInterrupt(kind)) return false;
        autoLastHp = CurrentHp;
        switch (kind)
        {
            case AutoKind.Wait when autoDone >= autoTotal:
                FinishAuto("你結束等待。");
                return false;
            case AutoKind.Rest when Player.GetStat(Stats.Hitpoints) is { Penalty: <= 0 }:
                FinishAuto("你結束休息。");
                return false;
            // 休息到一半中毒變成生病之類：再等也不會回滿
            case AutoKind.Rest when !CanHealNaturally():
                InterruptAuto("你不會自然回復生命");
                return false;
            case AutoKind.RestToDay when Now.IsDay:
            case AutoKind.RestParty when !PartyHeals:
                FinishAuto("你結束休息。");
                return false;
            case AutoKind.Write when autoDone >= autoTotal:
                FinishWriting();
                return false;
            default:
                return true;
        }
    }

    // 看到敵人（照選項忽略的以外）、生命變少就中斷；回傳有沒有中斷
    private bool CheckInterrupt(AutoKind kind)
    {
        var resting = kind is AutoKind.Rest or AutoKind.RestToDay or AutoKind.RestParty;
        if (InterruptingFoes(resting) is { Count: > 0 } foes)
        {
            var first = foes[0];
            InterruptCell = (first.X, first.Y);
            InterruptAuto($"看到{string.Join("、", foes.Select(f => f.Name).Distinct())}", threat: true);
            return true;
        }
        if (CurrentHp < autoLastHp)
        {
            InterruptAuto("你受傷了");
            return true;
        }
        return false;
    }

    private void FinishAuto(string message)
    {
        autoKind = AutoKind.None;
        Log.Add(message);
    }
}
