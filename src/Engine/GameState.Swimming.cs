namespace FantasyExploration.Engine;

// 冒險者下水游泳：從岸上走進深水之前先寫一句，再往同一個方向走一次才下去（照 Qud 的 GameObject.Move、MoveConfirmDirection）。
// 已經在游泳、混亂時不問
public sealed partial class GameState
{
    // 上次問過的方向；做了別的事就忘掉
    private (int dx, int dy)? swimConfirm;

    // 自動動作可不可以走進那一格：不會自己從岸上走進深水
    private bool AutoMayEnter(int x, int y) => Pathfinder.StaysAshore(Zone, Player, x, y);

    private bool AsksBeforeSwim(Zone zone, int x, int y, int dx, int dy)
    {
        if (!Options.AskBeforeSwimming || !zone.IsDeep(x, y) || swimConfirm == (dx, dy)
            || Player.HasEffect<SwimmingEffect>() || Player.HasEffect<ConfusedEffect>()) return false;
        swimConfirm = (dx, dy);
        AddLine(LogColor.Mark('W', $"{Compass(dx, dy)}邊是深水。再往{Compass(dx, dy)}走一次就下水游泳。"));
        return true;
    }
}
