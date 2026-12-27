using System.Text.Json.Serialization;

namespace FantasyExploration.Engine;

// 遊戲選項：預設值照 Qud 的 Options；選項畫面有哪些列在 OptionRow.All，跟按鍵一起存在 Settings
public sealed class GameOptions
{
    // 自動動作被敵人打斷的設定：null 表示不忽略（預設）。
    // IgnoreBelowDifficulty：難度（Difficulty.Value）小於這個值的敵人不會讓自動動作停下；休息時一律不停用這項
    public int? IgnoreBelowDifficulty { get; set; }

    // IgnoreBeyondDistance：距離超過這個格數的敵人不會讓自動動作停下；休息時一律不停用這項
    public int? IgnoreBeyondDistance { get; set; }

    // 自動走路、探索、攻擊、挖掘每秒最多走幾格；0 表示不限（預設 20）
    public int AutoexploreRatePerSecond { get; set; } = 20;

    // 自動點熄火把：地表白天自動熄，晚上與地下自動點（Qud 的 OptionAutoTorch）
    public bool AutoTorch { get; set; } = true;

    // 自動喝水與門檻：水分不到這麼多就從身上的容器喝一口（Qud 的 OptionAutoSip、OptionAutoSipLevel）
    public bool AutoDrink { get; set; } = true;
    public int AutoDrinkLevel { get; set; } = 20000;

    // 手上拿著挖掘工具走向牆就挖（Qud 的 OptionDigOnMove）
    public bool DigOnMove { get; set; } = true;

    // 走上去就採熟的、沒主人的植株（R6）；自動走路經過時不採
    public bool AutoHarvest { get; set; } = true;

    // 自動撿錢幣、沒有重量的東西（Qud 的 OptionAutogetNuggets、OptionAutogetZeroWeight）
    public bool AutoPickCoins { get; set; } = true;
    public bool AutoPickWeightless { get; set; } = true;

    // 另外會自動撿的分類（物品的 Category 標籤）：預設有任務物品、食物（Qud 的 OptionAutogetFood）與寶石（R14，Qud 的 OptionAutogetTradeGoods 預設打開，
    // 拿來賣錢的寶石原石），其他要用動作選單逐種打開
    [JsonIgnore]
    public HashSet<string> AutoPickCategories { get; } = new() { "任務物品", "食物", "寶石" };

    // 自動探索時開看得到、沒主人的箱子
    public bool ExploreOpensChests { get; set; } = true;

    // 按住方向鍵時，看到新的敵人、走進沒去過的區要不要停下來
    public bool StopHeldMoveOnFoe { get; set; } = true;
    public bool StopHeldMoveOnNewZone { get; set; }

    // 不在樓梯上按上下樓，要不要先問再走過去；上到世界地圖前要不要先問
    public bool AskBeforeStairs { get; set; } = true;
    public bool AskBeforeWorldMap { get; set; }

    // 從岸上走進深水前先問（Qud 的 OptionConfirmSwimming）
    public bool AskBeforeSwimming { get; set; } = true;

    // 走進、喝下危險的液體前先問（Qud 的 OptionConfirmDangerousLiquid）
    public bool AskBeforeDangerousLiquid { get; set; } = true;

    // 全部拿走時連屍體一起
    public bool TakeAllCorpses { get; set; }

    // 看得到敵人時，每次輪到自己在訊息紀錄加一條分隔線
    public bool TurnSeparator { get; set; }

    // 武器的名字後面寫穿透與傷害
    public bool DetailedWeaponNames { get; set; }

    // 畫面：飄傷害數字、冒險者的字依生命變色、樓梯一直標亮、右欄的小地圖與附近物品（Qud 右欄兩樣預設關，我們開，自訂）
    public bool FloatingDamage { get; set; } = true;
    // 地圖底色跟著時刻與深度變（R9，照 QudHack）
    public bool MapBackground { get; set; } = true;
    public bool HpColor { get; set; } = true;
    public bool HighlightStairs { get; set; }
    public bool ShowMiniMap { get; set; } = true;
    public bool ShowNearby { get; set; } = true;

    // 記日誌時跳視窗（Qud 的 OptionPopupJournalNote）
    public bool PopupJournal { get; set; } = true;

    // 裝備那一欄用清單，不用人形圖（Qud 的 EquipmentScreenListMode，預設人形）；在裝備頁按 Tab 換
    public bool EquipmentAsList { get; set; }

    // 換區幾次自動存檔（0 是不自動存）、開遊戲時留幾份備份
    public int ZonesPerAutoSave { get; set; } = 5;
    public int Backups { get; set; } = 3;

    // 生命從這個百分比以上掉到以下時跳警告（20～100）；null 表示不警告（預設 40）
    public int? LowHpWarningPercent { get; set; } = 40;
}
