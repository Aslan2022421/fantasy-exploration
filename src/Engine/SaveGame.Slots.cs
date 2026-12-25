using System.Text.Json;
using System.Text.RegularExpressions;

namespace FantasyExploration.Engine;

// 一份存檔或一局結束的紀錄，清單上要寫的東西。Problem 有字就是讀不了，寫為什麼；
// Cause 是死因，還活著是空的；Level 是 0 表示存檔裡沒有記
public sealed record SaveInfo(string Path, DateTime When)
{
    public string Problem { get; init; } = "";
    public int Level { get; init; }
    public string Place { get; init; } = "";
    public string Date { get; init; } = "";
    public long Turns { get; init; }
    public string Cause { get; init; } = "";
    public List<string> Chronicle { get; init; } = new();
    public List<string> Messages { get; init; } = new();
}

// 多個角色（照 Qud 的 SavesAPI）：一個角色一個資料夾，名稱是開局的日期時間，裡面是 save.json 與它的備份。
// 直接放在 saves 底下的 save.json 是還沒有分資料夾時的那一份，照樣列出來、在原地接著玩
public static partial class SaveGame
{
    // 結束的那一局列最後幾則訊息
    public const int LastMessages = 30;
    private const string FileName = "save.json", DeathsFolder = "deaths";

    [GeneratedRegex(@"^\d{4}-\d\d-\d\d-\d{6}(-\d+)?$")]
    private static partial Regex SlotName();

    // 新的角色存在哪裡；資料夾第一次存檔時才建
    public static string NewSlot(string saves, DateTime when)
    {
        var name = when.ToString("yyyy-MM-dd-HHmmss");
        var folder = Path.Combine(saves, name);
        for (var n = 2; Directory.Exists(folder); n++) folder = Path.Combine(saves, $"{name}-{n}");
        return Path.Combine(folder, FileName);
    }

    // 這份存檔放在哪個 saves 資料夾底下
    private static string SavesOf(string savePath)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(savePath))!;
        return SlotName().IsMatch(Path.GetFileName(folder)) ? Path.GetDirectoryName(folder)! : folder;
    }

    // 可以接著玩的，剛存的在前
    public static List<SaveInfo> Slots(string saves) => !Directory.Exists(saves) ? new() : Directory.GetDirectories(saves)
        .Where(d => SlotName().IsMatch(Path.GetFileName(d))).Prepend(saves).Select(d => Path.Combine(d, FileName)).Where(File.Exists)
        .Select(p => ReadInfo(p, File.GetLastWriteTime(p))).OrderByDescending(i => i.When).ToList();

    // 結束過的局，新的在前；日期時間照檔名
    public static List<SaveInfo> Deaths(string saves)
    {
        var folder = Path.Combine(saves, DeathsFolder);
        return !Directory.Exists(folder) ? new() : Directory.GetFiles(folder, "*.json")
            .Select(p => ReadInfo(p, DateTime.TryParseExact(Path.GetFileNameWithoutExtension(p), "yyyy-MM-dd-HHmmss", null, default, out var when) ? when : File.GetLastWriteTime(p)))
            .OrderByDescending(i => i.When).ToList();
    }

    // 刪掉一個角色：存檔、備份，資料夾空了也刪
    public static void DeleteSlot(string savePath)
    {
        Delete(savePath);
        for (var n = 1; n <= MostBackups; n++) Delete(BackupPath(savePath, n));
        var folder = Path.GetDirectoryName(Path.GetFullPath(savePath))!;
        if (SlotName().IsMatch(Path.GetFileName(folder)) && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }

    // 摘要寫在存檔最前面，列清單時不用讀完整份
    private static void WriteInfo(Utf8JsonWriter w, GameState g, bool ended)
    {
        w.WriteStartObject("Info");
        w.WriteNumber("Level", g.Level);
        w.WriteString("Place", g.Zone.Location);
        w.WriteString("Date", $"{g.Now.Year} 年 {g.Now.DateText} {g.Now.TimeText}");
        w.WriteNumber("Turns", g.TurnsSurvived);
        if (ended)
        {
            // 放棄角色的死因照 Qud 的 AbandonHope 寫
            w.WriteString("Cause", g.PlayerDead ? g.DeathCause : "你放棄了所有希望");
            w.WriteStartArray("Chronicle");
            foreach (var e in g.Chronicle()) w.WriteStringValue(e.Text);
            w.WriteEndArray();
            w.WriteStartArray("Messages");
            foreach (var m in g.Log.TakeLast(LastMessages)) w.WriteStringValue(m);
            w.WriteEndArray();
        }
        w.WriteEndObject();
    }

    private static SaveInfo ReadInfo(string path, DateTime when)
    {
        var none = new SaveInfo(path, when);
        try
        {
            if (HeadInfo(path) is { } head)
            {
                using (head)
                {
                    var i = head.RootElement;
                    return none with
                    {
                        Problem = ProblemOf(FormatOf(path)), Level = i.GetProperty("Level").GetInt32(), Place = i.GetProperty("Place").GetString()!, Date = i.GetProperty("Date").GetString()!,
                        Turns = i.GetProperty("Turns").GetInt64(), Cause = i.TryGetProperty("Cause", out var cause) ? cause.GetString()! : "",
                        Chronicle = i.TryGetProperty("Chronicle", out var chronicle) ? chronicle.EnumerateArray().Select(m => m.GetString()!).ToList() : new(),
                        Messages = i.TryGetProperty("Messages", out var last) ? last.EnumerateArray().Select(m => m.GetString()!).ToList() : new(),
                    };
                }
            }
            return ReadWhole(none);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return none with { Problem = "檔案壞了" };
        }
    }

    private static string ProblemOf(int version) => version < OldestReadable ? "版本太舊" : version > FormatVersion ? "版本比遊戲新" : "";

    // 只讀開頭找摘要；沒有寫摘要的存檔回傳 null
    private const int HeadBytes = 64 * 1024;

    private static byte[] Head(string path)
    {
        using var stream = File.OpenRead(path);
        var bytes = new byte[HeadBytes];
        return bytes[..stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false)];
    }

    private static JsonDocument? HeadInfo(string path)
    {
        var reader = new Utf8JsonReader(Head(path), isFinalBlock: false, default);
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1) continue;
            if (reader.ValueTextEquals("Info")) return reader.Read() && JsonDocument.TryParseValue(ref reader, out var info) ? info : null;
            if (!reader.ValueTextEquals("FormatVersion") && !reader.ValueTextEquals("WorldSeed")) return null;
        }
        return null;
    }

    private static int FormatOf(string path)
    {
        var reader = new Utf8JsonReader(Head(path), isFinalBlock: false, default);
        while (reader.Read())
            if (reader.TokenType == JsonTokenType.PropertyName && reader.ValueTextEquals("FormatVersion") && reader.Read()) return reader.GetInt32();
        return 0;
    }

    // 沒有寫摘要的：整份讀進來，從冒險者與時間算
    private static SaveInfo ReadWhole(SaveInfo none)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(none.Path));
        var root = doc.RootElement;
        if (ProblemOf(root.GetProperty("FormatVersion").GetInt32()) is { Length: > 0 } problem) return none with { Problem = problem };
        var turns = root.GetProperty("Segments").GetInt64() / ActionManager.SegmentsPerTurn;
        var now = Calendar.At(root.GetProperty("WorldSeed").GetInt32(), turns);
        var current = root.GetProperty("CurrentZone").GetString();
        var info = none with
        {
            Turns = turns, Date = $"{now.Year} 年 {now.DateText} {now.TimeText}",
            Messages = root.GetProperty("Log").EnumerateArray().Select(m => m.GetString()!).TakeLast(LastMessages).ToList(),
        };
        foreach (var z in root.GetProperty("Zones").EnumerateArray())
        {
            var zone = new Zone { WX = z.GetProperty("WX").GetInt32(), WY = z.GetProperty("WY").GetInt32(), Z = z.GetProperty("Z").GetInt32(), Name = z.GetProperty("Name").GetString()! };
            if (zone.Id != current) continue;
            var me = z.GetProperty("Objects").EnumerateArray().FirstOrDefault(o => o.GetProperty("Blueprint").GetString() == "Adventurer");
            var level = me.ValueKind != JsonValueKind.Object ? 0 : me.GetProperty("Stats").TryGetProperty(Stats.Level, out var s) ? s[0].GetInt32() : 1;
            return info with { Place = zone.Location, Level = level };
        }
        return info;
    }
}
