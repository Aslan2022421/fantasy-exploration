namespace FantasyExploration.Engine;

// 冒險者下水游泳：從岸上走進深水之前先寫一句，再往同一個方向走一次才下去（照 Qud 的 GameObject.Move、MoveConfirmDirection）。
// 已經在游泳、混亂時不問
public sealed partial class GameState
{
    // 上次問過的方向；做了別的事就忘掉
    private (int dx, int dy)? swimConfirm;

    // 做了別的事，或換了方向，剛才問的就不算
    internal void ForgetSwimQuestion() => swimConfirm = null;
    internal void KeepSwimQuestion(int dx, int dy)
    {
        if (swimConfirm != (dx, dy)) swimConfirm = null;
    }

    // 自動動作可不可以走進那一格：不會自己從岸上走進深水
    internal bool AutoMayEnter(int x, int y) => Pathfinder.StaysAshore(Zone, Player, x, y);

    internal bool AsksBeforeSwim(Zone zone, int x, int y, int dx, int dy)
    {
        if (!zone.IsDeep(x, y) || Player.HasEffect<SwimmingEffect>()) return AsksBeforeDanger(zone, x, y, dx, dy);
        if (!Options.AskBeforeSwimming || !zone.IsDeep(x, y) || swimConfirm == (dx, dy)
            || Player.HasEffect<SwimmingEffect>() || Player.HasEffect<ConfusedEffect>()) return false;
        swimConfirm = (dx, dy);
        AddLine(LogColor.Mark('W', $"{Compass(dx, dy)}邊是深水。再往{Compass(dx, dy)}走一次就下水游泳。"));
        return true;
    }

    // 走進碰到就會出事的液體（Liquid.DangerousToTouch）：同樣先寫一句，再走一次才進去（Qud 的 OptionConfirmDangerousLiquid）
    private bool AsksBeforeDanger(Zone zone, int x, int y, int dx, int dy)
    {
        if (!Options.AskBeforeDangerousLiquid || swimConfirm == (dx, dy) || Player.HasEffect<ConfusedEffect>() || zone.DangerousPoolAt(x, y) is not { } pool) return false;
        swimConfirm = (dx, dy);
        AddLine(LogColor.Mark('R', $"{Compass(dx, dy)}邊是{pool.Parent.Name}，看起來很危險。再往{Compass(dx, dy)}走一次就走進去。"));
        return true;
    }
}
