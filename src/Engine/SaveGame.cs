using System.Globalization;
using System.Text.Json;

namespace FantasyExploration.Engine;

// 存檔直接存世界狀態（照 Qud）：去過的每一區、區裡每個物件的藍圖、位置、數值、標籤，
// 以及每個零件的可存屬性（GameObjectFactory.SavedProperties）、背包與裝備裡的東西。讀檔時照存下來的原樣放回去，不重新生成
public static class SaveGame
{
    // 存檔的形狀改了就加一。OldestReadable 以後的舊版本讀得進來，差別在 ReadObject 補上；更舊的不讀，開新的一局
    // 第 10 版：加 AutoPickOverrides（自動撿分類的這一局開關）；第 9 版以前沒有，讀進來是空的
    public const int FormatVersion = 10;
    public const int OldestReadable = 8;
    public const int LogKept = 200;

    // 存檔放在 exe 旁邊的 saves 資料夾；存檔、讀檔與死亡時刪檔都用同一個路徑
    public static string DefaultPath => Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, "saves", "save.json");

    // 死亡紀錄：存檔旁邊的 deaths 資料夾，檔名是死亡的日期時間（到秒，同一分鐘死兩次也不會蓋掉）
    public static string DeathPath(string savePath, DateTime when) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(savePath))!, "deaths", when.ToString("yyyy-MM-dd-HHmmss") + ".json");

    // 冒險者死掉：把死掉當下的這一局另存成死亡紀錄（之後查得到發生什麼事），再刪掉存檔，這個角色不能接著玩（照 Qud 經典模式）。
    // 回傳死亡紀錄的路徑
    public static string ArchiveDeath(GameState g, string savePath, DateTime when)
    {
        var record = DeathPath(savePath, when);
        Save(g, record);
        Delete(savePath);
        return record;
    }

    // 刪掉存檔；檔案已經不在就什麼都不做
    public static void Delete(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    public static void Save(GameState g, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        using (var stream = File.Create(tmp))
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteNumber("FormatVersion", FormatVersion);
            w.WriteNumber("WorldSeed", g.World.WorldSeed);
            w.WriteNumber("Segments", g.Actions.Segments);
            w.WriteString("Gait", g.Gait.Name);
            w.WriteString("CurrentZone", g.Zone.Id);
            w.WriteStartArray("Log");
            foreach (var m in g.Log.Skip(Math.Max(0, g.Log.Count - LogKept))) w.WriteStringValue(m);
            w.WriteEndArray();
            w.WritePropertyName("Quests");
            JsonSerializer.Serialize(w, g.Quests);
            w.WritePropertyName("KnownVillages");
            JsonSerializer.Serialize(w, g.KnownVillages);
            w.WritePropertyName("AutoPickOverrides");
            JsonSerializer.Serialize(w, g.AutoPickOverrides);
            w.WriteStartArray("Zones");
            foreach (var z in g.World.Zones.Values) WriteZone(w, z);
            w.WriteEndArray();
            w.WriteEndObject();
        }
        File.Move(tmp, path, overwrite: true);
    }

    private static void WriteZone(Utf8JsonWriter w, Zone z)
    {
        w.WriteStartObject();
        w.WriteNumber("WX", z.WX);
        w.WriteNumber("WY", z.WY);
        w.WriteNumber("Z", z.Z);
        w.WriteString("Name", z.Name);
        w.WriteNumber("SightRadius", z.SightRadius);
        w.WriteNumber("ActiveUntil", z.ActiveUntil);
        var seen = new char[Zone.Width * Zone.Height];
        for (var i = 0; i < seen.Length; i++) seen[i] = z.Seen[i % Zone.Width, i / Zone.Width] ? '1' : '0';
        w.WriteString("Seen", new string(seen));
        w.WriteStartArray("Objects");
        foreach (var o in z.AllObjects()) WriteObject(w, o);
        w.WriteEndArray();
        w.WriteEndObject();
    }

    private static void WriteObject(Utf8JsonWriter w, GameObject o)
    {
        w.WriteStartObject();
        w.WriteString("Blueprint", o.Blueprint);
        w.WriteNumber("X", o.X);
        w.WriteNumber("Y", o.Y);
        w.WriteStartObject("Stats");
        foreach (var s in o.Statistics.Values)
        {
            w.WriteStartArray(s.Name);
            foreach (var v in new[] { s.BaseValue, s.Bonus, s.Penalty, s.Min, s.Max }) w.WriteNumberValue(v);
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteStartObject("Tags");
        foreach (var kv in o.Tags) w.WriteString(kv.Key, kv.Value);
        w.WriteEndObject();
        w.WriteStartArray("Parts");
        foreach (var p in o.Parts)
        {
            w.WriteStartObject();
            w.WriteString("Type", p.GetType().Name);
            foreach (var prop in GameObjectFactory.SavedProperties(p.GetType()))
                w.WriteString(prop.Name, Convert.ToString(prop.GetValue(p), CultureInfo.InvariantCulture) ?? "");
            if (p is Inventory bag)
            {
                w.WriteStartArray("@Objects");
                foreach (var item in bag.Objects) WriteObject(w, item);
                w.WriteEndArray();
            }
            if (p is Body body)
            {
                w.WriteStartObject("@Equipped");
                foreach (var (slot, item) in body.Equipped)
                {
                    w.WritePropertyName(slot);
                    WriteObject(w, item);
                }
                w.WriteEndObject();
            }
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteEndObject();
    }

    // 讀檔；沒有存檔、版本不同、或冒險者已經死了，回傳 null（開新的一局）
    public static GameState? Load(string path)
    {
        if (!File.Exists(path)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        if (root.GetProperty("FormatVersion").GetInt32() is < OldestReadable or > FormatVersion) return null;
        var world = new ZoneManager(root.GetProperty("WorldSeed").GetInt32());
        GameObject? player = null;
        foreach (var ze in root.GetProperty("Zones").EnumerateArray())
        {
            var zone = new Zone
            {
                WX = ze.GetProperty("WX").GetInt32(), WY = ze.GetProperty("WY").GetInt32(), Z = ze.GetProperty("Z").GetInt32(),
                Name = ze.GetProperty("Name").GetString()!, SightRadius = ze.GetProperty("SightRadius").GetInt32(),
                // 沒寫這一項的存檔照樣能讀，當成那一區已經停了
                ActiveUntil = ze.TryGetProperty("ActiveUntil", out var until) ? until.GetInt64() : -1,
            };
            var seen = ze.GetProperty("Seen").GetString()!;
            for (var i = 0; i < seen.Length; i++) zone.Seen[i % Zone.Width, i / Zone.Width] = seen[i] == '1';
            foreach (var oe in ze.GetProperty("Objects").EnumerateArray())
            {
                var o = ReadObject(oe);
                zone.Add(o, oe.GetProperty("X").GetInt32(), oe.GetProperty("Y").GetInt32());
                if (o.HasTag("Player")) player = o;
            }
            world.Restore(zone);
        }
        if (player == null || player.IsDead) return null;
        var current = world.Zones[root.GetProperty("CurrentZone").GetString()!];
        var gait = Gait.Find(root.GetProperty("Gait").GetString()!) ?? Gait.Walk;
        var log = root.GetProperty("Log").EnumerateArray().Select(e => e.GetString()!);
        // 第 10 版以前沒有自動撿分類的開關
        var autoPick = root.TryGetProperty("AutoPickOverrides", out var apo) ? apo.Deserialize<Dictionary<string, bool>>() : null;
        return new GameState(world, current, player, root.GetProperty("Segments").GetInt64(), gait, log,
            root.GetProperty("Quests").Deserialize<List<Quest>>()!, root.GetProperty("KnownVillages").Deserialize<List<string>>()!, autoPick);
    }

    private static GameObject ReadObject(JsonElement oe)
    {
        // 第 8 版：開局的箭另有一個藍圖
        var blueprint = oe.GetProperty("Blueprint").GetString()!;
        var o = new GameObject { Blueprint = blueprint == "StartingArrows" ? "WoodenArrow" : blueprint };
        foreach (var pe in oe.GetProperty("Parts").EnumerateArray())
        {
            var attrs = pe.EnumerateObject().Where(p => p.Name != "Type" && p.Name[0] != '@').ToDictionary(p => p.Name, p => p.Value.GetString()!);
            var type = pe.GetProperty("Type").GetString()!;
            // 第 8 版：一疊幾支箭記在 Ammo；其他已經沒有的屬性略過
            if (type == nameof(Ammo) && attrs.TryGetValue("Count", out var arrows))
                o.AddPart(new Stacker { Count = int.Parse(arrows, CultureInfo.InvariantCulture) });
            var known = GameObjectFactory.SavedProperties(GameObjectFactory.PartType(type)).Select(p => p.Name).ToHashSet();
            var part = o.AddPart(GameObjectFactory.CreatePart(type, attrs.Where(a => known.Contains(a.Key)).ToDictionary(a => a.Key, a => a.Value)));
            if (part is Inventory bag) bag.Objects.AddRange(pe.GetProperty("@Objects").EnumerateArray().Select(ReadObject));
            if (part is Body body)
                foreach (var slot in pe.GetProperty("@Equipped").EnumerateObject()) body.Equipped[slot.Name] = ReadObject(slot.Value);
        }
        foreach (var se in oe.GetProperty("Stats").EnumerateObject())
        {
            var v = se.Value.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            o.Statistics[se.Name] = new Statistic { Name = se.Name, BaseValue = v[0], Bonus = v[1], Penalty = v[2], Min = v[3], Max = v[4] };
        }
        GameObjectFactory.AddMissingStats(o);
        // 第 8 版沒有這兩種零件，照藍圖補上
        if (GameObjectFactory.Has(o.Blueprint))
            foreach (var (name, attrs) in GameObjectFactory.Get(o.Blueprint).Parts)
                if ((name == nameof(Stacker) && !o.HasPart<Stacker>()) || (name == nameof(Commerce) && !o.HasPart<Commerce>()))
                    o.AddPart(GameObjectFactory.CreatePart(name, attrs));
        foreach (var te in oe.GetProperty("Tags").EnumerateObject()) o.Tags[te.Name] = te.Value.GetString()!;
        return o;
    }
}
