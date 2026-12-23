namespace FantasyExploration.Engine;

// 遊戲設定（先只有預設值，沒有設定畫面）。放在 GameState 上，測試可以各自增減
public sealed class GameOptions
{
    // 自動動作被敵人打斷的設定：null 表示不忽略（預設）。
    // IgnoreBelowDifficulty：難度（Difficulty.Value）小於這個值的敵人不會讓自動動作停下；休息時一律不停用這項
    public int? IgnoreBelowDifficulty { get; set; }

    // IgnoreBeyondDistance：距離超過這個格數的敵人不會讓自動動作停下；休息時一律不停用這項
    public int? IgnoreBeyondDistance { get; set; }

    // 自動探索每秒最多走幾格；0 表示不限（預設 20）
    public int AutoexploreRatePerSecond { get; set; } = 20;

    // 自動點熄火把：地表白天自動熄，晚上與地下自動點（Qud 的 OptionAutoTorch）
    public bool AutoTorch { get; set; } = true;

    // 手上拿著挖掘工具走向牆就挖（Qud 的 OptionDigOnMove）
    public bool DigOnMove { get; set; } = true;

    // 會自動撿的分類（物品的 Category 標籤）：預設只有任務物品，其他都要用動作選單逐種打開
    public HashSet<string> AutoPickCategories { get; } = new() { "任務物品" };

    // 生命從這個百分比以上掉到以下時跳警告（20～100）；null 表示不警告（預設 40）
    public int? LowHpWarningPercent { get; set; } = 40;
}
