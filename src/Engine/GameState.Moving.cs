namespace FantasyExploration.Engine;

// 走開那一格：卡住、動不了、躺著都在這裡擋。冒險者與生物每一種自己走開的方式（走路、換位、跨區、上下樓、
// 上世界地圖、躲進東西裡）都要先問，漏了一個就等於可以繞過去
public sealed partial class GameState
{
    // 送 LeavingCellEvent 給牠自己；回傳走不走得開
    private bool TryLeave(GameObject o)
    {
        var e = LeavingCellEvent.FromPool();
        e.Rng = rng;
        var ok = o.FireEvent(e);
        e.Return();
        if (!ok) return false;
        o.GetEffect<ProneEffect>()?.StandUpToWalk();
        o.GetEffect<SittingEffect>()?.StandUp();
        return true;
    }

    // 送 StartingAttackEvent 給牠自己；回傳打不打得出手（近戰）
    private bool TryStrike(GameObject o)
    {
        var e = StartingAttackEvent.FromPool();
        e.Rng = rng;
        var ok = o.FireEvent(e);
        e.Return();
        return ok;
    }

    // 冒險者近戰攻擊的每一個入口都走這裡：卡住時先掙扎，沒掙脫就用掉一個動作
    private void PlayerAttack(GameObject target)
    {
        straightSteps = 0;
        if (TryStrike(Player))
            Attack(Player, target);
        else InterruptAuto("你打不到");
        Spend(ActionManager.ActionCost);
    }

    // 換了一區：卡住之類留在原地的效果解除
    private static void LeftZone(GameObject o) => o.RemoveEffects(e => e.EndsOnZoneChange);

    // 冒險者走不走得開；走不開就用掉一個動作。只在確定要走、不會再有「不花時間」的拒絕時才呼叫
    private bool PlayerCanLeave()
    {
        if (TryLeave(Player)) return true;
        straightSteps = 0;
        InterruptAuto("你走不開");
        Spend(ActionManager.ActionCost);
        return false;
    }

    private static int MoveCostOf(GameObject c) => ActionManager.MoveCost(c.Stat(Stats.MoveSpeed, 100));

    // 生物走進 (x, y)（可以是別區），花的能量照移動速度；走不開也算這次行動做完了，花一個動作。回傳 false 是那一格進不去
    private bool CreatureStep(GameObject c, Zone zone, int x, int y)
    {
        if (c.Rooted || !zone.CanEnter(c, x, y)) return false;
        if (!TryLeave(c)) return true;
        actCost = MoveCostOf(c);
        if (zone == c.Zone) return zone.TryMove(c, x, y);
        c.Zone!.Remove(c);
        ForgetPlaces(c);
        zone.Add(c, x, y);
        return true;
    }

    // 跟 o 換位置（照 Qud 的 CanBePositionSwapped）：NoSwap 標籤、走不動的都不行
    private static bool CanSwap(GameObject o) => !o.HasTag("NoSwap") && o.IsMobile;

    // 冒險者自動走路時，繞過那一格不敵對生物的權重（照 Qud 的 Combat.HandleEvent(GetNavigationWeightEvent)）：
    // 正貼著牠的目標打、或跟冒險者打同一個目標的 95；有目標但還沒貼上的 3；沒有目標（或沒腦）的 2。
    // 敵對的不會走到那一格，回傳 0
    internal int SwapWeight(GameObject mover, GameObject c)
    {
        if (mover != Player || c == Player || IsHostile(c)) return 0;
        if (c.GetPart<Brain>() is not { } brain || brain.TargetId == 0) return 2;
        if (brain.TargetId == Brain.PlayerTarget) return 95;
        var target = Find(brain.TargetId);
        if (target != null && (target == Target || Steps(c, target) <= 1)) return 95;
        return 3;
    }
}
