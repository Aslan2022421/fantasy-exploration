using System.Globalization;
using System.Text.Json;

namespace FantasyExploration.Engine;

// 存檔放在哪：死亡紀錄、備份、刪除、讀不了的移開
public static partial class SaveGame
{
    // 死亡紀錄：存檔旁邊的 deaths 資料夾，檔名是死亡的日期時間（到秒，同一分鐘死兩次也不會蓋掉）
    public static string DeathPath(string savePath, DateTime when) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(savePath))!, "deaths", when.ToString("yyyy-MM-dd-HHmmss") + ".json");

    // 冒險者死掉：把死掉當下的這一局另存成死亡紀錄（之後查得到發生什麼事），再刪掉存檔與備份，這個角色不能接著玩（照 Qud 經典模式）。
    // 回傳死亡紀錄的路徑
    public static string ArchiveDeath(GameState g, string savePath, DateTime when)
    {
        var record = DeathPath(savePath, when);
        Save(g, record);
        Delete(savePath);
        for (var n = 1; n <= MostBackups; n++) Delete(BackupPath(savePath, n));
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

    // 刪掉存檔；檔案已經不在就什麼都不做
    public static void Delete(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    // 讀不了的存檔（版本太舊、壞掉）不蓋掉：改名留在旁邊，回傳新的檔名；沒有檔案、讀得了就是 null
    public static string? SetAside(string path, DateTime when)
    {
        if (!File.Exists(path)) return null;
        var version = "broken";
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            var v = doc.RootElement.GetProperty("FormatVersion").GetInt32();
            if (v is >= OldestReadable and <= FormatVersion) return null;
            version = $"v{v}";
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { }
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var name = $"{Path.GetFileNameWithoutExtension(path)}-{version}-{when:yyyyMMdd}";
        var to = Path.Combine(dir, name + ".json");
        for (var n = 2; File.Exists(to); n++) to = Path.Combine(dir, $"{name}-{n}.json");
        File.Move(path, to);
        return to;
    }
}
