namespace FantasyExploration.Engine;

// 自動動作（等待、休息；S2 起中斷規則讓自動走路、探索、攻擊共用）。一次只跑一回合：
// 畫面每隔一段時間呼叫 TickAuto，跑完一回合就重畫，途中可以被打斷。
// 看得到敵人就不讓開始，訊息寫看到誰；進行的進度寫在 AutoProgress，做完在訊息寫結束
public enum AutoKind { None, Wait, Rest, RestToDay }

public sealed partial class GameState
{
    private AutoKind autoKind = AutoKind.None;
    private int autoTotal, autoDone;

    // 等 N 回合上次輸入的數字（等待視窗的預設值）
    public int LastWaitCount { get; set; } = 20;

    public AutoKind AutoKind => autoKind;
    public bool AutoRunning => autoKind != AutoKind.None;

    // 中断訊息裡「在做的事」
    public string AutoName => autoKind switch
    {
        AutoKind.Wait => "等待",
        AutoKind.Rest or AutoKind.RestToDay => "休息",
        _ => "",
    };

    // 最下面一行寫的進度
    public string AutoProgress => autoKind switch
    {
        AutoKind.Wait => $"等待中：第 {Math.Min(autoDone + 1, autoTotal)} 回合（剩 {Math.Max(0, autoTotal - autoDone)} 回合）",
        AutoKind.Rest => $"休息中：第 {autoDone} 回合",
        AutoKind.RestToDay => $"休息到天亮：還剩 {Now.TurnsUntilDay} 回合",
        _ => "",
    };

    // 看得到的敵對生物
    public List<GameObject> VisibleFoes => Zone.AllObjects()
        .Where(o => o.IsCreature && !o.IsDead && o.GetPart<Brain>()?.Hostile == true && Visible[o.X, o.Y])
        .OrderBy(o => Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y))).ToList();

    // 可以看到敵人就不讓開始等待或休息，寫看到誰
    private bool VisibleFoesBlock(string what)
    {
        var foes = VisibleFoes;
        if (foes.Count == 0) return false;
        Log.Add($"看到{string.Join("、", foes.Select(f => f.Name).Distinct())}，不能開始{what}。");
        return true;
    }

    // 等 turns 回合；0 或已經死了就不做
    public bool StartWait(int turns)
    {
        if (PlayerDead || turns <= 0) return false;
        if (VisibleFoesBlock("等待")) return false;
        LastWaitCount = turns;
        autoKind = AutoKind.Wait;
        autoTotal = turns;
        autoDone = 0;
        return true;
    }

    // 生命還會自然回復（有 NaturalHealing，而且每次輪到累積的量大於 0）
    private bool CanHealNaturally() => Player.GetPart<NaturalHealing>() is not null
        && 20 + 2 * Player.StatMod(Stats.Toughness) + 2 * Player.StatMod(Stats.Willpower) > 0;

    // 休息到回滿：生命滿了就停；本來就滿或不會自然回血，寫一句並不花時間
    public bool StartRest()
    {
        if (PlayerDead) return false;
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
        if (VisibleFoesBlock("休息")) return false;
        autoKind = AutoKind.Rest;
        autoTotal = 0;
        autoDone = 0;
        return true;
    }

    // 休息到天亮：已經是白天就寫現在是白天、不休息；否則等到 Now.IsDay 變成真
    public bool StartRestToDay()
    {
        if (PlayerDead) return false;
        if (Now.IsDay)
        {
            Log.Add("現在是白天。");
            return false;
        }
        if (VisibleFoesBlock("休息")) return false;
        autoKind = AutoKind.RestToDay;
        autoTotal = 0;
        autoDone = 0;
        return true;
    }

    // 中斷現在的自動動作，寫「你停下…，因為…」
    public void InterruptAuto(string reason)
    {
        if (autoKind == AutoKind.None) return;
        var name = AutoName;
        autoKind = AutoKind.None;
        Log.Add($"你停下{name}，因為{reason}。");
    }

    // 跑一回合；回傳自動動作是否還在進行
    public bool TickAuto()
    {
        if (autoKind == AutoKind.None) return false;
        if (PlayerDead) { autoKind = AutoKind.None; return false; }
        switch (autoKind)
        {
            case AutoKind.Wait:
                autoDone++;
                Wait();
                if (PlayerDead) { autoKind = AutoKind.None; return false; }
                if (autoDone >= autoTotal) { FinishAuto("你結束等待。"); return false; }
                return true;
            case AutoKind.Rest:
                autoDone++;
                Wait();
                if (PlayerDead) { autoKind = AutoKind.None; return false; }
                if (Player.GetStat(Stats.Hitpoints) is { Penalty: <= 0 }) { FinishAuto("你結束休息。"); return false; }
                return true;
            case AutoKind.RestToDay:
                autoDone++;
                Wait();
                if (PlayerDead) { autoKind = AutoKind.None; return false; }
                if (Now.IsDay) { FinishAuto("你結束休息。"); return false; }
                return true;
            default:
                autoKind = AutoKind.None;
                return false;
        }
    }

    private void FinishAuto(string message)
    {
        autoKind = AutoKind.None;
        Log.Add(message);
    }
}
