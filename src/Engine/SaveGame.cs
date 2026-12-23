using System.Globalization;
using System.Text.Json;

namespace FantasyExploration.Engine;

// 存檔直接存世界狀態（照 Qud）：去過的每一區、區裡每個物件的藍圖、位置、數值、標籤，
// 以及每個零件的可存屬性（GameObjectFactory.SavedProperties）、背包與裝備裡的東西。讀檔時照存下來的原樣放回去，不重新生成。
// 跟藍圖一樣的數值、標籤、屬性不寫（一區有兩千多樣東西，大多是沒變過的地面），讀檔時照藍圖補
public static class SaveGame
{
    // 存檔的形狀改了就加一。OldestReadable 以後的舊版本讀得進來，差別在 ReadObject 補上；更舊的不讀，開新的一局。
    // 第 10 版世界變大（80×25 格、每格 3×3 區），之前的 9×9 區接不上；第 11 版起壞掉、裝備組、裝填、筆記、鎖、躲藏是新的零件與資料；
    // 第 18 版起多了狀態效果，第 19 版起多了生物的習性，第 20 版起多了商人與 Restocker（讀更舊的存檔時，開局村沒有商人就補一位）；
    // 第 22 版起多了每一行訊息的顏色（LogColors，沒有就都是灰的）；
    // 第 23 版起多了派系聲望、恩怨、物件編號（更舊的在 AdoptFactions 轉換）；
    // 第 24 版起不存每一區看得多遠，看得到哪裡照光線；
    // 第 25 版起村莊有火把架（更舊的，已經生成過的村莊補上）；
    // 第 28 版起世界地圖有 18 種地形（更舊的重鋪地圖，去過的區照舊）。第 26 版起屋子的牆有主人、開局村的商人固定賣鎬（更舊的在 AdoptWalls 補上）
    public const int FormatVersion = 28;
    public const int OldestReadable = 10;
    public const int LogKept = 200;

    // 存檔放在 exe 旁邊的 saves 資料夾；存檔、讀檔與死亡時刪檔都用同一個路徑
    public static string DefaultPath => Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, "saves", "save.json");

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
            w.WriteString("MapReturn", g.MapReturn);
            w.WriteStartArray("Log");
            foreach (var m in g.Log.Skip(Math.Max(0, g.Log.Count - LogKept))) w.WriteStringValue(m);
            w.WriteEndArray();
            w.WriteStartArray("LogColors");
            for (var i = Math.Max(0, g.Log.Count - LogKept); i < g.Log.Count; i++) w.WriteStringValue(g.ColorsOf(i) is var c && c.All(x => x == LogColor.Default) ? "" : c);
            w.WriteEndArray();
            w.WritePropertyName("Quests");
            JsonSerializer.Serialize(w, g.Quests);
            w.WritePropertyName("KnownVillages");
            JsonSerializer.Serialize(w, g.KnownVillages);
            w.WritePropertyName("AutoPickOverrides");
            JsonSerializer.Serialize(w, g.AutoPickOverrides);
            w.WritePropertyName("Loadouts");
            JsonSerializer.Serialize(w, g.Loadouts);
            w.WritePropertyName("Reputations");
            JsonSerializer.Serialize(w, g.Reputations);
            w.WritePropertyName("Understanding");
            JsonSerializer.Serialize(w, g.Understanding);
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
        if (o.Id != 0) w.WriteNumber("Id", o.Id);
        w.WriteNumber("X", o.X);
        w.WriteNumber("Y", o.Y);
        var fresh = GameObjectFactory.Template(o.Blueprint);
        w.WriteStartObject("Stats");
        foreach (var s in o.Statistics.Values)
        {
            if (fresh?.GetStat(s.Name) is { } f && (f.BaseValue, f.Bonus, f.Penalty, f.Min, f.Max) == (s.BaseValue, s.Bonus, s.Penalty, s.Min, s.Max)) continue;
            w.WriteStartArray(s.Name);
            foreach (var v in new[] { s.BaseValue, s.Bonus, s.Penalty, s.Min, s.Max }) w.WriteNumberValue(v);
            w.WriteEndArray();
        }
        w.WriteEndObject();
        if (fresh == null || fresh.Tags.Count != o.Tags.Count || o.Tags.Any(kv => fresh.Tags.GetValueOrDefault(kv.Key) != kv.Value))
        {
            w.WriteStartObject("Tags");
            foreach (var kv in o.Tags) w.WriteString(kv.Key, kv.Value);
            w.WriteEndObject();
        }
        w.WriteStartArray("Parts");
        foreach (var p in o.Parts)
        {
            w.WriteStartObject();
            w.WriteString("Type", p.GetType().Name);
            var same = fresh?.Parts.FirstOrDefault(f => f.GetType() == p.GetType());
            foreach (var prop in GameObjectFactory.SavedProperties(p.GetType()))
                if (same == null || !Equals(prop.GetValue(p), prop.GetValue(same))) w.WriteString(prop.Name, Convert.ToString(prop.GetValue(p), CultureInfo.InvariantCulture) ?? "");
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
        var angry = new List<GameObject>();
        foreach (var ze in root.GetProperty("Zones").EnumerateArray())
        {
            var zone = new Zone
            {
                WX = ze.GetProperty("WX").GetInt32(), WY = ze.GetProperty("WY").GetInt32(), Z = ze.GetProperty("Z").GetInt32(),
                Name = ze.GetProperty("Name").GetString()!,
                SurfaceTier = ze.GetProperty("Z").GetInt32() == Zone.WorldMapZ ? 1 : world.SurfaceTierAt(ze.GetProperty("WX").GetInt32(), ze.GetProperty("WY").GetInt32()),
                // 沒寫這一項的存檔照樣能讀，當成那一區已經停了
                ActiveUntil = ze.TryGetProperty("ActiveUntil", out var until) ? until.GetInt64() : -1,
            };
            if (zone.IsWorldMap) zone.SightRadius = ZoneManager.WorldMapSight;
            var seen = ze.GetProperty("Seen").GetString()!;
            for (var i = 0; i < seen.Length; i++) zone.Seen[i % Zone.Width, i / Zone.Width] = seen[i] == '1';
            foreach (var oe in ze.GetProperty("Objects").EnumerateArray())
            {
                var o = ReadObject(oe, angry);
                zone.Add(o, oe.GetProperty("X").GetInt32(), oe.GetProperty("Y").GetInt32());
                if (o.HasTag("Player")) player = o;
            }
            world.Restore(zone);
        }
        if (root.GetProperty("FormatVersion").GetInt32() < 28 && world.Zones.Values.FirstOrDefault(z => z.IsWorldMap) is { } map) world.DrawTerrain(map);
        if (root.GetProperty("FormatVersion").GetInt32() < 23) AdoptFactions(world);
        // 第 20 版以前沒有商人：開局村的地表已經生成過、而且沒有商人，就補一位（V2）
        if (root.GetProperty("FormatVersion").GetInt32() < 20 && world.Zones.TryGetValue(ZoneManager.MakeId(world.Villages[0].x, world.Villages[0].y, Zone.SurfaceZ), out var home)
            && !home.AllObjects().Any(o => o.Blueprint == "Merchant"))
            VillageBuilder.AddMerchant(home, new Random(world.ZoneSeed(home.WX, home.WY, Zone.SurfaceZ, VillageBuilder.MerchantSalt + 1)));
        if (root.GetProperty("FormatVersion").GetInt32() < 25)
            foreach (var village in world.Zones.Values.Where(z => z.Z == Zone.SurfaceZ && world.IsVillage(z.WX, z.WY)))
                VillageBuilder.AddLamps(village, new Random(world.ZoneSeed(village.WX, village.WY, village.Z, VillageBuilder.LampSalt)));
        if (root.GetProperty("FormatVersion").GetInt32() < 26) AdoptWalls(world);
        if (player == null || player.IsDead) return null;
        var current = world.Zones[root.GetProperty("CurrentZone").GetString()!];
        var gait = Gait.Find(root.GetProperty("Gait").GetString()!) ?? Gait.Walk;
        var log = root.GetProperty("Log").EnumerateArray().Select(e => e.GetString()!);
        var game = new GameState(world, current, player, root.GetProperty("Segments").GetInt64(), gait, log,
            root.GetProperty("Quests").Deserialize<List<Quest>>()!, root.GetProperty("KnownVillages").Deserialize<List<string>>()!,
            root.GetProperty("AutoPickOverrides").Deserialize<Dictionary<string, bool>>()!,
            root.TryGetProperty("Loadouts", out var loadouts) ? loadouts.Deserialize<List<Loadout>>() : null)
            { MapReturn = root.GetProperty("MapReturn").GetString()! };
        if (root.TryGetProperty("LogColors", out var colors)) game.RestoreColors(colors.EnumerateArray().Select(c => c.GetString()!));
        foreach (var (faction, value) in root.TryGetProperty("Reputations", out var reputations) ? reputations.Deserialize<Dictionary<string, int>>()! : new())
            game.Reputations[faction] = value;
        // 沒寫這一項的存檔照樣能讀，當成什麼都還不認得
        foreach (var (blueprint, level) in root.TryGetProperty("Understanding", out var understanding) ? understanding.Deserialize<Dictionary<string, int>>()! : new())
            game.Understanding[blueprint] = level;
        game.RestoreGrudges(angry);
        return game;
    }

    // 第 22 版以前沒有派系：會說話的人算進最近的那個村子（追人追到隔壁區的也認得回來），「村民」的東西改記那個村子
    private static void AdoptFactions(ZoneManager world)
    {
        foreach (var zone in world.Zones.Values.Where(z => !z.IsWorldMap))
        {
            var (vx, vy) = world.Villages.MinBy(v => Math.Max(Math.Abs(v.x - zone.WX), Math.Abs(v.y - zone.WY)));
            var faction = Factions.OfVillage(vx, vy);
            foreach (var o in zone.AllObjects()) Adopt(o, faction);
        }

        static void Adopt(GameObject o, string faction)
        {
            if (o.HasPart<Talker>() && o.GetPart<Brain>() is { } brain) brain.Faction = faction;
            if (o.GetPart<Physics>() is { Owner: "村民" } body) body.Owner = faction;
            foreach (var item in o.GetPart<Inventory>()?.Objects ?? new()) Adopt(item, faction);
        }
    }

    // 第 25 版以前屋子的牆沒有主人，開局村的商人要等下次補貨才有鎬
    private static void AdoptWalls(ZoneManager world)
    {
        foreach (var village in world.Zones.Values.Where(z => z.Z == Zone.SurfaceZ && world.IsVillage(z.WX, z.WY)))
        {
            foreach (var wall in village.AllObjects().Where(o => o.Blueprint == "HouseWall")) wall.GetPart<Physics>()!.Owner = Factions.OfVillage(village.WX, village.WY);
            if ((village.WX, village.WY) == world.Villages[0]) VillageBuilder.SellPickaxe(village, now: false);
        }
    }

    // angry 收第 22 版以前已經翻臉的生物（Brain 存著 Hostile）
    private static GameObject ReadObject(JsonElement oe, List<GameObject>? angry = null)
    {
        var o = new GameObject { Blueprint = oe.GetProperty("Blueprint").GetString()! };
        if (oe.TryGetProperty("Id", out var id)) GameObject.SeenId(o.Id = id.GetInt32());
        var fresh = GameObjectFactory.Template(o.Blueprint);
        foreach (var pe in oe.GetProperty("Parts").EnumerateArray())
        {
            var attrs = pe.EnumerateObject().Where(p => p.Name != "Type" && p.Name[0] != '@').ToDictionary(p => p.Name, p => p.Value.GetString()!);
            var type = pe.GetProperty("Type").GetString()!;
            if (type == nameof(Brain) && attrs.GetValueOrDefault("Hostile") == "True") angry?.Add(o);
            // 已經沒有的屬性略過
            var known = GameObjectFactory.SavedProperties(GameObjectFactory.PartType(type)).Select(p => p.Name).ToHashSet();
            // 沒寫的屬性跟藍圖一樣
            var full = GameObjectFactory.Has(o.Blueprint)
                ? new Dictionary<string, string>(GameObjectFactory.Get(o.Blueprint).Parts.FirstOrDefault(p => p.Name == type).Attrs ?? new()) : new();
            foreach (var (key, value) in attrs)
                if (known.Contains(key)) full[key] = value;
            var part = o.AddPart(GameObjectFactory.CreatePart(type, full));
            if (part is Inventory bag)
                foreach (var item in pe.GetProperty("@Objects").EnumerateArray().Select(e => ReadObject(e)))
                {
                    item.Holder = o;
                    bag.Objects.Add(item);
                }
            if (part is Body body)
                foreach (var slot in pe.GetProperty("@Equipped").EnumerateObject())
                {
                    var item = ReadObject(slot.Value);
                    item.Holder = o;
                    body.Equipped[slot.Name] = item;
                }
        }
        // 第 17 版以前的床沒有這個零件，不能睡
        if (fresh?.HasPart<Bed>() == true && !o.HasPart<Bed>()) o.AddPart(new Bed());
        foreach (var se in oe.GetProperty("Stats").EnumerateObject())
        {
            var v = se.Value.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            o.Statistics[se.Name] = new Statistic { Name = se.Name, BaseValue = v[0], Bonus = v[1], Penalty = v[2], Min = v[3], Max = v[4] };
        }
        GameObjectFactory.AddMissingStats(o);
        if (oe.TryGetProperty("Tags", out var tags))
            foreach (var te in tags.EnumerateObject()) o.Tags[te.Name] = te.Value.GetString()!;
        else
            foreach (var kv in fresh?.Tags ?? new()) o.Tags[kv.Key] = kv.Value;
        return o;
    }
}
