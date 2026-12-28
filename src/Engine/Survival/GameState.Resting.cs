namespace FantasyExploration.Engine;

// 等很多回合與休息：開始之前的檢查，休息到回滿、同伴也回滿、天亮；一回合一回合怎麼跑在 GameState.Auto
public sealed partial class GameState
{
    // 著火時不能開始等很多回合、休息、睡覺
    internal bool BurningBlock(string what)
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
    internal bool CanHealNaturally() => Player.GetPart<NaturalHealing>() is not null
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
    internal bool PartyHeals => Player.GetStat(Stats.Hitpoints) is { Penalty: > 0 } && CanHealNaturally()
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
}
