namespace FantasyExploration.Engine;

// 存檔的檔案：死亡紀錄、備份、刪除
public static partial class SaveGame
{
    // 死亡紀錄：saves 底下的 deaths 資料夾，檔名是死亡的日期時間（到秒，同一分鐘死兩次也不會蓋掉）
    public static string DeathPath(string savePath, DateTime when) => Path.Combine(SavesOf(savePath), DeathsFolder, when.ToString("yyyy-MM-dd-HHmmss") + ".json");

    // 冒險者死掉：把死掉當下的這一局另存成死亡紀錄（之後查得到發生什麼事），再刪掉存檔與備份，這個角色不能接著玩（照 Qud 經典模式）。
    // 回傳死亡紀錄的路徑
    public static string ArchiveDeath(GameState g, string savePath, DateTime when)
    {
        var record = DeathPath(savePath, when);
        Save(g, record, ended: true);
        DeleteSlot(savePath);
        return record;
    }

    // 備份（照 Qud 的 XRLGame.StartSession）：開遊戲接著玩時，把那一份存檔輪成 save.1.json，更早的往後挪到 save.2.json、save.3.json，
    // 留幾份照選項（預設 3），多的刪掉。之後存檔只蓋 save.json。讀檔只讀 save.json，備份要自己改名
    public const int MostBackups = 9;

    public static string BackupPath(string savePath, int n) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(savePath))!, $"{Path.GetFileNameWithoutExtension(savePath)}.{n}.json");

    public static void RollBackups(string savePath, int keep = 3)
    {
        if (!File.Exists(savePath)) return;
        for (var n = Math.Max(0, keep) + 1; n <= MostBackups; n++) Delete(BackupPath(savePath, n));
        if (keep <= 0) return;
        for (var n = keep; n > 1; n--)
            if (File.Exists(BackupPath(savePath, n - 1))) File.Move(BackupPath(savePath, n - 1), BackupPath(savePath, n), overwrite: true);
        File.Copy(savePath, BackupPath(savePath, 1), overwrite: true);
    }

    // ---- 測試模式的存取點：跟那一份存檔放在同一個資料夾，想留幾個就幾個 ----

    private const string PointPrefix = "point-";
    private static string FolderOf(string savePath) => Path.GetDirectoryName(Path.GetFullPath(savePath))!;

    public static string NewPoint(string savePath, DateTime when)
    {
        var name = Path.Combine(FolderOf(savePath), PointPrefix + when.ToString("yyyyMMdd-HHmmss"));
        var path = name + ".json";
        for (var n = 2; File.Exists(path); n++) path = $"{name}-{n}.json";
        return path;
    }

    // 剛記下的在前
    public static List<SaveInfo> Points(string savePath) => !Directory.Exists(FolderOf(savePath)) ? new() : Directory.GetFiles(FolderOf(savePath), PointPrefix + "*.json")
        .Select(p => ReadInfo(p, File.GetLastWriteTime(p))).OrderByDescending(i => i.When).ThenByDescending(i => i.Path, StringComparer.Ordinal).ToList();

    // 刪掉存檔；檔案已經不在就什麼都不做
    public static void Delete(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }
}
