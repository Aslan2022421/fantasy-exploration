namespace FantasyExploration.Engine;

// 遊戲設定（先只有預設值，沒有設定畫面）。放在 GameState 上，測試可以各自增減
public sealed class GameOptions
{
    // 自動動作被敵人打斷的設定：null 表示不忽略（預設）。
    // IgnoreBelowDifficulty：難度（Difficulty.Value）小於這個值的敵人不會讓自動動作停下；休息時一律不停用這項
    public int? IgnoreBelowDifficulty { get; set; }

    // IgnoreBeyondDistance：距離超過這個格數的敵人不會讓自動動作停下；休息時一律不停用這項
    public int? IgnoreBeyondDistance { get; set; }
}
