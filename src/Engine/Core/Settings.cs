using System.Text.Json;

namespace FantasyExploration.Engine;

// 玩家的設定（選項與按鍵）：跟存檔分開，存在 exe 旁邊的 settings.json，換一局、換角色都照用
public sealed class Settings
{
    public GameOptions Options { get; private set; } = new();
    public KeyBindings Keys { get; } = new();

    public static string DefaultPath => Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, "settings.json");

    private sealed record File(GameOptions? Options, Dictionary<string, string[]>? Keys);

    public void Save(string path)
    {
        var tmp = path + ".tmp";
        System.IO.File.WriteAllText(tmp, JsonSerializer.Serialize(new File(Options, Keys.Changed()), new JsonSerializerOptions { WriteIndented = true }));
        System.IO.File.Move(tmp, path, overwrite: true);
    }

    // 沒有設定檔、壞掉就用預設的；少了幾項的，那幾項用預設
    public static Settings Load(string path)
    {
        var settings = new Settings();
        try
        {
            if (!System.IO.File.Exists(path) || JsonSerializer.Deserialize<File>(System.IO.File.ReadAllText(path)) is not { } file) return settings;
            settings.Options = file.Options ?? new();
            settings.Keys.Apply(file.Keys ?? new());
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return new Settings(); }
        return settings;
    }
}

// 選項畫面的一列：分類、名稱、有哪些選擇，現在是第幾個、換成第幾個
public sealed record OptionRow(string Category, string Name, string[] Choices, Func<GameOptions, int> Get, Action<GameOptions, int> Set)
{
    private const string Auto = "自動動作", Screen = "畫面", Fight = "戰鬥", Prompt = "提示", Save = "存檔";

    private static OptionRow Switch(string category, string name, Func<GameOptions, bool> get, Action<GameOptions, bool> set) =>
        new(category, name, ["關", "開"], o => get(o) ? 1 : 0, (o, i) => set(o, i == 1));

    // 數字的選項：設定檔裡的值不在清單上時，算最接近的那一個
    private static OptionRow Number(string category, string name, int[] values, Func<int, string> label, Func<GameOptions, int> get, Action<GameOptions, int> set) =>
        new(category, name, values.Select(label).ToArray(), o => Array.IndexOf(values, values.MinBy(v => Math.Abs((long)v - get(o)))), (o, i) => set(o, values[i]));

    private const int None = int.MaxValue;

    public static readonly IReadOnlyList<OptionRow> All = new[]
    {
        Switch(Auto, "自動點熄火把", o => o.AutoTorch, (o, v) => o.AutoTorch = v),
        Switch(Auto, "自動喝水", o => o.AutoDrink, (o, v) => o.AutoDrink = v),
        Number(Auto, "什麼時候自動喝水", [1000, 10000, 20000, 30000], v => v <= 1000 ? "快脫水" : Stomach.NameOf(new Stomach { Water = v }.WaterStage), o => o.AutoDrinkLevel, (o, v) => o.AutoDrinkLevel = v),
        Switch(Auto, "拿著挖掘工具走向牆就挖", o => o.DigOnMove, (o, v) => o.DigOnMove = v),
        Switch(Auto, "走上去就採熟的植株", o => o.AutoHarvest, (o, v) => o.AutoHarvest = v),
        Switch(Auto, "自動撿錢幣", o => o.AutoPickCoins, (o, v) => o.AutoPickCoins = v),
        Switch(Auto, "自動撿沒有重量的東西", o => o.AutoPickWeightless, (o, v) => o.AutoPickWeightless = v),
        Switch(Auto, "自動探索時開箱子", o => o.ExploreOpensChests, (o, v) => o.ExploreOpensChests = v),
        Number(Auto, "忽略弱於這個難度的敵人", [None, -10, -5, 5], v => v == None ? "不忽略" : Difficulty.Text(v), o => o.IgnoreBelowDifficulty ?? None, (o, v) => o.IgnoreBelowDifficulty = v == None ? null : v),
        Number(Auto, "忽略這麼遠以外的敵人", [None, 40, 20, 10, 5], v => v == None ? "不忽略" : $"{v} 格", o => o.IgnoreBeyondDistance ?? None, (o, v) => o.IgnoreBeyondDistance = v == None ? null : v),
        Switch(Auto, "看到敵人時中斷按住的移動", o => o.StopHeldMoveOnFoe, (o, v) => o.StopHeldMoveOnFoe = v),
        Switch(Auto, "進沒去過的區時中斷按住的移動", o => o.StopHeldMoveOnNewZone, (o, v) => o.StopHeldMoveOnNewZone = v),
        Number(Auto, "自動移動每秒幾格", [5, 10, 20, 40, 0], v => v == 0 ? "不限" : $"{v} 格", o => o.AutoexploreRatePerSecond, (o, v) => o.AutoexploreRatePerSecond = v),
        Switch(Auto, "走去樓梯前先問", o => o.AskBeforeStairs, (o, v) => o.AskBeforeStairs = v),
        Switch(Auto, "去世界地圖前先問", o => o.AskBeforeWorldMap, (o, v) => o.AskBeforeWorldMap = v),
        Switch(Auto, "下水游泳前先問", o => o.AskBeforeSwimming, (o, v) => o.AskBeforeSwimming = v),
        Switch(Auto, "碰、喝危險的液體前先問", o => o.AskBeforeDangerousLiquid, (o, v) => o.AskBeforeDangerousLiquid = v),
        Switch(Auto, "全部拿走時拿屍體", o => o.TakeAllCorpses, (o, v) => o.TakeAllCorpses = v),

        Number(Fight, "生命警告門檻", [0, 20, 30, 40, 50, 60, 80], v => v == 0 ? "不警告" : $"{v}%", o => o.LowHpWarningPercent ?? 0, (o, v) => o.LowHpWarningPercent = v == 0 ? null : v),
        Switch(Fight, "戰鬥每回合加分隔線", o => o.TurnSeparator, (o, v) => o.TurnSeparator = v),
        Switch(Fight, "武器名寫詳細穿透與傷害", o => o.DetailedWeaponNames, (o, v) => o.DetailedWeaponNames = v),
        Switch(Fight, "飄傷害數字", o => o.FloatingDamage, (o, v) => o.FloatingDamage = v),

        Switch(Screen, "冒險者的字依生命變色", o => o.HpColor, (o, v) => o.HpColor = v),
        Switch(Screen, "地圖底色跟著時刻與深度", o => o.MapBackground, (o, v) => o.MapBackground = v),
        Switch(Screen, "樓梯一直標亮", o => o.HighlightStairs, (o, v) => o.HighlightStairs = v),
        Switch(Screen, "右欄顯示小地圖", o => o.ShowMiniMap, (o, v) => o.ShowMiniMap = v),
        Switch(Screen, "右欄顯示附近物品", o => o.ShowNearby, (o, v) => o.ShowNearby = v),

        Switch(Prompt, "記日誌時跳視窗", o => o.PopupJournal, (o, v) => o.PopupJournal = v),

        Number(Save, "換區幾次自動存檔", [1, 3, 5, 10, 20, 0], v => v == 0 ? "不自動存" : $"{v} 次", o => o.ZonesPerAutoSave, (o, v) => o.ZonesPerAutoSave = v),
        Number(Save, "備份幾份", [0, 1, 3, 5, 9], v => $"{v} 份", o => o.Backups, (o, v) => o.Backups = v),
    };
}
