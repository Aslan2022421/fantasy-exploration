namespace FantasyExploration.Engine;

// 走開那一格：卡住、動不了、躺著都在這裡擋。冒險者與生物每一種自己走開的方式（走路、換位、跨區、上下樓、
// 上世界地圖、躲進東西裡）都要先問，漏了一個就等於可以繞過去
public sealed partial class GameState
{
    // 送 LeavingCellEvent 給牠自己；回傳走不走得開
    private bool TryLeave(GameObject o)
    {
        if (!o.WantsEvent(LeavingCellEvent.TypeID)) return true;
        var e = LeavingCellEvent.FromPool();
        e.Rng = rng;
        var ok = o.FireEvent(e);
        e.Return();
        return ok;
    }

    // 冒險者走不走得開；走不開就用掉一個動作。只在確定要走、不會再有「不花時間」的拒絕時才呼叫
    private bool PlayerCanLeave()
    {
        if (TryLeave(Player)) return true;
        straightSteps = 0;
        InterruptAuto("你走不開");
        Spend(ActionManager.ActionCost);
        return false;
    }

    // 生物走進 (x, y)（可以是別區）；走不開也算這次行動做完了，花一個動作。回傳 false 是那一格進不去
    private bool CreatureStep(GameObject c, Zone zone, int x, int y)
    {
        if (!zone.CanEnter(c, x, y)) return false;
        if (!TryLeave(c)) { actCost = ActionManager.ActionCost; return true; }
        if (zone == c.Zone) return zone.TryMove(c, x, y);
        c.Zone!.Remove(c);
        ForgetPlaces(c);
        zone.Add(c, x, y);
        return true;
    }

    // 跟 o 換位置（照 Qud 的 CanBePositionSwapped）：NoSwap 標籤、走不動的都不行
    private static bool CanSwap(GameObject o) => !o.HasTag("NoSwap") && o.IsMobile;
}
