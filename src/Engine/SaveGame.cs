using System.Globalization;
using System.Text.Json;

namespace FantasyExploration.Engine;

// 存檔直接存世界狀態（照 Qud）：去過的每一區、區裡每個物件的藍圖、位置、數值、標籤，
// 以及每個零件的可存屬性（GameObjectFactory.SavedProperties）、背包與裝備裡的東西。讀檔時照存下來的原樣放回去，不重新生成。
// 跟藍圖一樣的數值、標籤、屬性不寫（一區有兩千多樣東西，大多是沒變過的地面），讀檔時照藍圖補
public static partial class SaveGame
{
    // 存檔的形狀改了就加一。OldestReadable 以後的舊版本讀得進來，差別在 ReadObject 補上；更舊的不讀，開新的一局。
    // 第 10 版世界變大（80×25 格、每格 3×3 區），之前的 9×9 區接不上；第 11 版起壞掉、裝備組、裝填、筆記、鎖、躲藏是新的零件與資料；
    // 第 18 版起多了狀態效果，第 19 版起多了生物的習性，第 20 版起多了商人與 Restocker（讀更舊的存檔時，開局村沒有商人就補一位）；
    // 第 22 版起多了每一行訊息的顏色（LogColors，沒有就都是灰的）；
    // 第 23 版起多了派系聲望、恩怨、物件編號（更舊的在 AdoptFactions 轉換）；
    // 第 24 版起不存每一區看得多遠，看得到哪裡照光線；
    // 第 25 版起村莊有火把架（更舊的，已經生成過的村莊補上）；
    // 第 28 版起世界地圖有 18 種地形（更舊的重鋪地圖，去過的區照舊）；
    // 第 29 版起裝備一階一種金屬，藍圖換了名字（更舊的照 OldBlueprints 換）。第 26 版起屋子的牆有主人、開局村的商人固定賣鎬（更舊的在 AdoptWalls 補上）
    // 第 30 版起換掉 4 種生物（更舊的照 OldCreatures 換，屍體在 AdoptCorpse）
    // 第 31 版起有據點（更舊的，已經去過的地方不放，見 AdoptLairs）。路不用存，沒去過的區生成時才有
    // 第 32 版起有遺跡與史事（更舊的，已經去過的地方不放，見 AdoptRuins）
    // 第 33 版起遺跡裡面蓋好了，樓梯換了位置（第 32 版去過的那幾座保持原樣，也當成沒有遺跡）
    // 第 34 版起村莊的洞口移到村外的另一區（地表或地下第 1 層已經去過的村莊維持原樣，見 AdoptVillages）
    // 第 35 版起生物多了一溫度零件 Thermal、著火由體溫決定（舊存檔沒有 Thermal 就用平常的 25；熾血藥水舊的 Heat 屬性不讀，忽略）
    // 第 36 版起多了流血（BleedingOnHit，更舊的照藍圖補）、椅子（更舊的，已經生成過的村莊補上）、涉水與游泳；老虎不再撲倒（ProneOnHit 略過）
    // 第 37 版起村民有種族（Species；更舊的，已經生成過的村莊維持原樣）
    // 第 38 版起村民有混血（Species 的 Race2；更舊的當成不是混血）
    // 第 39 版起村民有名字與脾氣（Person；更舊的說話時當場取）、冒險者做過的事（Deeds）
    // 第 40 版起地表有植株與礦坑（Harvestable、Mine；更舊的，已經生成過的區維持原樣）
    // 第 41 版起國家與村莊照 WorldCards 設置；更舊的世界維持原樣（Plain）
    // 第 42 版起村莊照 VillagePlan 切地，人數跟房子無關（更舊的，已經生成過的村莊維持原樣）
    // 第 43 版起上鎖的門記著機關射過了沒有（Door.Sprung）、找地點的任務（Quest 的 Site 種類與 SiteOffers；更舊的當成沒射過、沒開過口）
    // 第 44 版起有血、黏液這些液體，生物與東西會沾到、染到（LiquidCoveredEffect、LiquidStainedEffect；更舊的讀進來就是乾的）
    // 第 45 版起有氣體（Gas）、噴孢菇會噴（SporePuffer）、會繁殖的生物（Breeder）；更舊的噴孢菇補上會噴
    // 第 46 版起有學會的配方，樹砍得倒、鐵砧能用（更舊的照藍圖補零件，配方當成都還沒學會）
    // 第 47 版起做買賣的村莊外圍有市集（更舊的，已經生成過的區維持原樣）
    // 第 48 版起記著哪些外圍區是有市集以前生成的（OldWilds；更舊的在 AdoptMarkets 找出來）
    // 第 49 版起聚落分大中小，占哪幾區由種子決定；據點避開每個聚落的郊外（更舊的在 AdoptSettlements：已經生成過的區維持原樣，據點照舊的規則）
    // 第 50 版起有房子的區有一個灶台或鍋爐、有些食物能醃（更舊的，已經生成過的村莊補一個，食物照藍圖補零件）
    // 第 51 版起有學會的菜（KnownDishes）與食譜書（Cookbook 零件記哪幾道菜；更舊的沒有，當成還沒學會任何菜）
    // 第 52 版起田有農夫與藥師在採、哥布林的任務在郊外（Quest.Thieves）、不只村長會託事、多了跑腿的事（Offers、Quest.GiverId；更舊的，已經生成過的郊外沒有補人，田改成 25 天再長）
    // 第 53 版起六項屬性採用新名稱，舊檔同步轉換數值、裝備加成與餐點效果。
    public const int FormatVersion = 53;
    public const int OldestReadable = 10;
    public const int LogKept = 200;

    // 存檔放在 exe 旁邊的 saves 資料夾，一個角色一個子資料夾（見 SaveGame.Slots.cs）
    public static string DefaultFolder => Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, "saves");

    public static void Save(GameState g, string path, bool ended = false)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        using (var stream = File.Create(tmp))
        using (var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = false }))
        {
            w.WriteStartObject();
            w.WriteNumber("FormatVersion", FormatVersion);
            WriteInfo(w, g, ended);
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
            w.WritePropertyName("Offers");
            JsonSerializer.Serialize(w, g.Offers);
            w.WritePropertyName("KnownVillages");
            JsonSerializer.Serialize(w, g.KnownVillages);
            w.WritePropertyName("KnownLairs");
            JsonSerializer.Serialize(w, g.KnownLairs);
            w.WriteBoolean("Plain", g.World.Plain);
            w.WritePropertyName("LostLairs");
            JsonSerializer.Serialize(w, g.World.LostLairs);
            w.WritePropertyName("KnownRuins");
            JsonSerializer.Serialize(w, g.KnownRuins);
            w.WritePropertyName("LostRuins");
            JsonSerializer.Serialize(w, g.World.LostRuins);
            w.WritePropertyName("OldVillages");
            JsonSerializer.Serialize(w, g.World.OldVillages);
            w.WritePropertyName("OldWilds");
            JsonSerializer.Serialize(w, g.World.OldWilds);
            w.WritePropertyName("OldMarkets");
            JsonSerializer.Serialize(w, g.World.OldMarkets);
            w.WriteBoolean("OldLairSpots", g.World.OldLairSpots);
            w.WritePropertyName("Deeds");
            JsonSerializer.Serialize(w, g.Deeds);
            w.WritePropertyName("KnownFacts");
            JsonSerializer.Serialize(w, g.KnownFacts);
            w.WritePropertyName("KnownRecipes");
            JsonSerializer.Serialize(w, g.KnownRecipes);
            w.WritePropertyName("KnownDishes");
            JsonSerializer.Serialize(w, g.KnownDishes);
            WriteJournal(w, g);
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
        var version = root.GetProperty("FormatVersion").GetInt32();
        if (version is < OldestReadable or > FormatVersion) return null;
        var world = new ZoneManager(root.GetProperty("WorldSeed").GetInt32()) { Plain = version < 41 || root.GetProperty("Plain").GetBoolean(), OldLairSpots = version < 49 || root.GetProperty("OldLairSpots").GetBoolean() };
        // 舊存檔先當成每個聚落都只有中心一區，洞口挑好了才排（AdoptSettlements）
        if (version < 49) BlockOutskirts(world);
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
            foreach (var oe in ze.GetProperty("Objects").EnumerateArray().Where(e => !IsGone(e)))
            {
                var o = ReadObject(oe, version, angry);
                zone.Add(o, oe.GetProperty("X").GetInt32(), oe.GetProperty("Y").GetInt32());
                if (o.HasTag("Player")) player = o;
            }
            world.Restore(zone);
        }
        if (version < 28 && world.Zones.Values.FirstOrDefault(z => z.IsWorldMap) is { } map) world.DrawTerrain(map);
        if (version < 23) AdoptFactions(world);
        // 第 20 版以前沒有商人：開局村的地表已經生成過、而且沒有商人，就補一位（V2）
        if (version < 20 && world.Zones.TryGetValue(ZoneManager.MakeId(world.Villages[0].x, world.Villages[0].y, Zone.SurfaceZ), out var home)
            && !home.AllObjects().Any(o => o.Blueprint == "Merchant"))
            VillageBuilder.AddMerchant(home, new Random(world.ZoneSeed(home.WX, home.WY, Zone.SurfaceZ, VillageBuilder.MerchantSalt + 1)));
        if (version < 25)
            foreach (var village in world.Zones.Values.Where(z => z.Z == Zone.SurfaceZ && world.IsVillage(z.WX, z.WY)))
                VillageBuilder.AddLamps(village, new Random(world.ZoneSeed(village.WX, village.WY, village.Z, VillageBuilder.LampSalt)));
        if (version < 26) AdoptWalls(world);
        if (version < 36)
            foreach (var village in world.Zones.Values.Where(z => z.Z == Zone.SurfaceZ && world.IsVillage(z.WX, z.WY)))
                VillageBuilder.AddChairs(village, new Random(world.ZoneSeed(village.WX, village.WY, village.Z, VillageBuilder.ChairSalt)));
        AdoptGoods(world);
        AdoptLairs(world, root.TryGetProperty("LostLairs", out var lost) ? lost.Deserialize<List<string>>()! : null);
        AdoptRuins(world, version >= 33 && root.TryGetProperty("LostRuins", out var gone) ? gone.Deserialize<List<string>>()! : null);
        if (version < 34) AdoptVillages(world);
        else if (root.TryGetProperty("OldVillages", out var oldVillages)) world.OldVillages.UnionWith(oldVillages.Deserialize<List<string>>()!);
        if (version < 49) AdoptSettlements(world, version == 48 ? root.GetProperty("OldWilds").Deserialize<HashSet<string>>()! : null);
        else
        {
            world.OldWilds.UnionWith(root.GetProperty("OldWilds").Deserialize<List<string>>()!);
            world.OldMarkets.UnionWith(root.GetProperty("OldMarkets").Deserialize<List<string>>()!);
        }
        if (version < 50)
            foreach (var village in world.Zones.Values.Where(z => z.Z == Zone.SurfaceZ && world.HasHouses(z.WX, z.WY)).ToList())
                VillageBuilder.AddKitchen(village, new Random(world.ZoneSeed(village.WX, village.WY, village.Z, VillageBuilder.KitchenSalt)));
        if (player == null || player.IsDead) return null;
        var current = world.Zones[root.GetProperty("CurrentZone").GetString()!];
        var gait = Gait.Find(root.GetProperty("Gait").GetString()!) ?? Gait.Walk;
        var log = root.GetProperty("Log").EnumerateArray().Select(e => e.GetString()!);
        var game = new GameState(world, current, player, root.GetProperty("Segments").GetInt64(), gait, log,
            root.GetProperty("Quests").Deserialize<List<Quest>>()!, root.GetProperty("KnownVillages").Deserialize<List<string>>()!,
            AdoptAutoPicks(root.GetProperty("AutoPickOverrides").Deserialize<Dictionary<string, bool>>()!, version),
            root.TryGetProperty("Loadouts", out var loadouts) ? AdoptLoadouts(loadouts.Deserialize<List<Loadout>>()!, version) : null)
            { MapReturn = root.GetProperty("MapReturn").GetString()! };
        if (root.TryGetProperty("LogColors", out var colors)) game.RestoreColors(colors.EnumerateArray().Select(c => c.GetString()!));
        foreach (var (faction, value) in root.TryGetProperty("Reputations", out var reputations) ? reputations.Deserialize<Dictionary<string, int>>()! : new())
            game.Reputations[faction] = value;
        // 沒寫這一項的存檔照樣能讀，當成什麼都還不認得
        foreach (var (blueprint, level) in root.TryGetProperty("Understanding", out var understanding) ? understanding.Deserialize<Dictionary<string, int>>()! : new())
            game.Understanding[blueprint] = level;
        game.RestoreGrudges(angry);
        if (root.TryGetProperty("KnownLairs", out var heard)) game.KnownLairs.UnionWith(heard.Deserialize<List<string>>()!);
        if (root.TryGetProperty("KnownRuins", out var known)) game.KnownRuins.UnionWith(known.Deserialize<List<string>>()!);
        if (root.TryGetProperty("Deeds", out var deeds)) game.Deeds.AddRange(deeds.Deserialize<List<Deed>>()!);
        if (root.TryGetProperty("KnownFacts", out var facts)) game.KnownFacts.UnionWith(facts.Deserialize<List<string>>()!);
        // 第 51 版以前只存找地點的，都是村長託的（GameState.StillNeeded 補上是誰）
        if (root.TryGetProperty(version < 52 ? "SiteOffers" : "Offers", out var offers)) game.Offers.AddRange(offers.Deserialize<List<Quest>>()!);
        if (root.TryGetProperty("KnownRecipes", out var recipes)) game.KnownRecipes.UnionWith(recipes.Deserialize<List<string>>()!);
        if (root.TryGetProperty("KnownDishes", out var dishes)) game.KnownDishes.UnionWith(dishes.Deserialize<List<string>>()!);
        ReadJournal(root, game);
        // 站在世界地圖上存的檔：後來才有的路這時候就畫出來
        if (game.OnWorldMap) game.RefreshWorldMap();
        return game;
    }

    // angry 收第 22 版以前已經翻臉的生物（Brain 存著 Hostile）
    private static GameObject ReadObject(JsonElement oe, int version, List<GameObject>? angry = null)
    {
        var o = new GameObject { Blueprint = NewName(oe.GetProperty("Blueprint").GetString()!, version) };
        if (oe.TryGetProperty("Id", out var id)) GameObject.SeenId(o.Id = id.GetInt32());
        var fresh = GameObjectFactory.Template(o.Blueprint);
        foreach (var pe in oe.GetProperty("Parts").EnumerateArray())
        {
            var attrs = pe.EnumerateObject().Where(p => p.Name != "Type" && p.Name[0] != '@').ToDictionary(p => AttributeKey(p.Name), p => p.Value.GetString()!);
            if (version < 53)
                foreach (var field in new[] { "Stat", "AimStat", "PenetrationStat", "Which" })
                    if (attrs.TryGetValue(field, out var old)) attrs[field] = AttributeKey(old);
            var type = pe.GetProperty("Type").GetString()!;
            if (GoneParts.Contains(type)) continue;
            if (type == nameof(Brain) && attrs.GetValueOrDefault("Hostile") == "True") angry?.Add(o);
            // 已經沒有的屬性略過
            var known = GameObjectFactory.SavedProperties(GameObjectFactory.PartType(type)).Select(p => p.Name).ToHashSet();
            // 沒寫的屬性跟藍圖一樣
            var full = GameObjectFactory.Has(o.Blueprint)
                ? new Dictionary<string, string>(GameObjectFactory.Get(o.Blueprint).Parts.FirstOrDefault(p => p.Name == type).Attrs ?? new()) : new();
            foreach (var (key, value) in attrs)
                if (known.Contains(key)) full[key] = key is nameof(MissileWeapon.LoadedAmmo) or nameof(Door.Key) or nameof(FleeEffect.SourceBlueprint) ? NewName(value, version)
                    // 第 51 版以前沒採過的植株是 -1
                    : version < 52 && key == nameof(Harvestable.PickedTurn) && value == "-1" ? Harvestable.NeverPicked.ToString(CultureInfo.InvariantCulture) : value;
            var part = o.AddPart(GameObjectFactory.CreatePart(type, full));
            if (part is Inventory bag)
                foreach (var item in pe.GetProperty("@Objects").EnumerateArray().Where(e => !IsGone(e)).Select(e => ReadObject(e, version)))
                {
                    item.Holder = o;
                    bag.Objects.Add(item);
                }
            if (part is Body body)
                foreach (var slot in pe.GetProperty("@Equipped").EnumerateObject().Where(s => !IsGone(s.Value)))
                {
                    var item = ReadObject(slot.Value, version);
                    item.Holder = o;
                    body.Equipped[slot.Name] = item;
                }
        }
        // 第 17 版以前的床沒有這個零件，不能睡
        if (fresh?.HasPart<Bed>() == true && !o.HasPart<Bed>()) o.AddPart(new Bed());
        if (fresh?.HasPart<Book>() == true && !o.HasPart<Book>()) o.AddPart(new Book());
        foreach (var se in oe.GetProperty("Stats").EnumerateObject())
        {
            var v = se.Value.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            var stat = AttributeKey(se.Name);
            o.Statistics[stat] = new Statistic { Name = stat, BaseValue = v[0], Bonus = v[1], Penalty = v[2], Min = v[3], Max = v[4] };
        }
        GameObjectFactory.AddMissingStats(o);
        if (oe.TryGetProperty("Tags", out var tags))
            foreach (var te in tags.EnumerateObject()) o.Tags[te.Name] = te.Value.GetString()!;
        else
            foreach (var kv in fresh?.Tags ?? new()) o.Tags[kv.Key] = kv.Value;
        // 第 51 版以前田裡的跟野生的一樣 30 天再長
        if (version < 52 && o.Tags.ContainsKey("Field") && o.GetPart<Harvestable>() is { } crop) crop.RegrowDays = VillageOutskirts.FieldRegrowDays;
        // 第 28 版以前沒有這兩個標籤；補上才能跟新的併成一疊
        if (version < 29)
            foreach (var tag in new[] { "Tier", "Mods" })
                if (fresh?.Tags.GetValueOrDefault(tag) is { } value) o.Tags[tag] = value;
        if (version < 30)
        {
            // 有自己一份標籤的（例如已經改過的），補上新的那一種的
            if (OldCreatures.ContainsKey(oe.GetProperty("Blueprint").GetString()!))
                foreach (var kv in fresh!.Tags) o.Tags.TryAdd(kv.Key, kv.Value);
            AdoptCorpse(o);
        }
        // 缺了才補，新的存檔不會有變化
        if (fresh?.HasTag("Metal") == true) o.Tags.TryAdd("Metal", "");
        AddNewParts(o);
        o.GetPart<Body>()?.RefreshGear();
        return o;
    }
}
