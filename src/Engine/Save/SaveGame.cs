using System.Text.Json;

namespace FantasyExploration.Engine;

// 存檔直接存世界狀態（照 Qud）：去過的每一區、區裡每個物件的藍圖、位置、數值、標籤，
// 以及每個零件的可存屬性（GameObjectFactory.SavedProperties）、背包與裝備裡的東西。讀檔時照存下來的原樣放回去，不重新生成。
// 跟藍圖一樣的數值、標籤、屬性不寫（一區有兩千多樣東西，大多是沒變過的地面），讀檔時照藍圖補
public static partial class SaveGame
{
    // 存檔的形狀改了就加一；OldestReadable 是還讀得進來的最舊的一版，更舊的在清單上寫「版本太舊」，檔案不動。
    // 第 61 版起礦藏在岩石裡（OreRock），一區的岩石照產的礦上色（Zone.RockColor）；更舊的世界裡是看得到的礦岩或一整座的礦坑。
    public const int FormatVersion = 61;
    public const int OldestReadable = 61;
    public const int LogKept = 200;

    // 存檔放在 exe 旁邊的 saves 資料夾，一個角色一個子資料夾（見 SaveGame.Slots.cs）
    public static string DefaultFolder => Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, "saves");

    // 讀檔；沒有存檔、版本不同、或冒險者已經死了，回傳 null（開新的一局）
    public static GameState? Load(string path)
    {
        if (!File.Exists(path)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        var version = root.GetProperty("FormatVersion").GetInt32();
        if (version is < OldestReadable or > FormatVersion) return null;
        var world = new ZoneManager(root.GetProperty("WorldSeed").GetInt32());
        GameObject? player = null;
        foreach (var ze in root.GetProperty("Zones").EnumerateArray())
        {
            var zone = new Zone
            {
                WX = ze.GetProperty("WX").GetInt32(), WY = ze.GetProperty("WY").GetInt32(), Z = ze.GetProperty("Z").GetInt32(),
                Name = world.NameOnLoad(ze.GetProperty("WX").GetInt32(), ze.GetProperty("WY").GetInt32(), ze.GetProperty("Z").GetInt32(), ze.GetProperty("Name").GetString()!),
                SurfaceTier = ze.GetProperty("Z").GetInt32() == Zone.WorldMapZ ? 1 : world.SurfaceTierAt(ze.GetProperty("WX").GetInt32(), ze.GetProperty("WY").GetInt32()),
                ActiveUntil = ze.GetProperty("ActiveUntil").GetInt64(),
                RockColor = ze.TryGetProperty("RockColor", out var rock) ? (DfColor)rock.GetInt32() : null,
            };
            // 遺跡各層的階級不存檔，照世界種子算回來
            zone.TierOverride = world.RuinLevel(zone.WX, zone.WY, zone.Z)?.Tier;
            if (zone.IsWorldMap) zone.SightRadius = ZoneManager.WorldMapSight;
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
        var log = root.GetProperty("Log").EnumerateArray().Select(e => e.GetString()!);
        var game = new GameState(world, current, player, root.GetProperty("Segments").GetInt64(), log,
            root.GetProperty("Quests").Deserialize<List<Quest>>()!, root.GetProperty("KnownVillages").Deserialize<List<string>>()!,
            root.GetProperty("AutoPickOverrides").Deserialize<Dictionary<string, bool>>()!, root.GetProperty("Loadouts").Deserialize<List<Loadout>>()!)
            { MapReturn = root.GetProperty("MapReturn").GetString()! };
        T Read<T>(string name) => root.GetProperty(name).Deserialize<T>()!;
        game.RestoreColors(Read<List<string>>("LogColors"));
        foreach (var (faction, value) in Read<Dictionary<string, int>>("Reputations")) game.Reputations[faction] = value;
        foreach (var (blueprint, level) in Read<Dictionary<string, int>>("Understanding")) game.Understanding[blueprint] = level;
        game.KnownLairs.UnionWith(Read<List<string>>("KnownLairs"));
        game.KnownRuins.UnionWith(Read<List<string>>("KnownRuins"));
        game.Deeds.AddRange(Read<List<Deed>>("Deeds"));
        game.KnownFacts.UnionWith(Read<List<string>>("KnownFacts"));
        game.Offers.AddRange(Read<List<Quest>>("Offers"));
        if (root.TryGetProperty("Economy", out var economy))
        {
            game.Harvested = economy.GetProperty("Harvested").Deserialize<RecentAmounts>()!;
            game.SoldGoods = economy.GetProperty("SoldGoods").Deserialize<RecentAmounts>()!;
            if (economy.TryGetProperty("DeliveredGoods", out var supplied)) game.DeliveredGoods = supplied.Deserialize<Dictionary<string, double>>()!;
            if (economy.TryGetProperty("SeenPrices", out var prices)) game.SeenPrices = prices.Deserialize<Dictionary<string, SeenPrice>>()!;
            game.StockedAt = economy.GetProperty("StockedAt").Deserialize<Dictionary<string, long>>()!;
        }
        game.KnownRecipes.UnionWith(Read<List<string>>("KnownRecipes"));
        if (game.KnownRecipes.Remove("Staff")) game.KnownRecipes.Add("Club");
        game.KnownDishes.UnionWith(Read<List<string>>("KnownDishes"));
        ReadJournal(root, game);
        Leaders.Settle(world);
        return game;
    }

    // 合併掉的木材與獸皮換成現在那一種，不然配方不認；舊的肉照樣能吃能烤，屍體還要靠它認有沒有皮，不換
    private static string Merged(string blueprint) => GameObjectFactory.Has(blueprint) && GameObjectFactory.Get(blueprint).Tags is var tags
        && tags.ContainsKey("Legacy") && tags.GetValueOrDefault("Material") is "Wood" or "Pelt" ? tags["Material"] : blueprint;

    private static GameObject ReadObject(JsonElement oe)
    {
        var o = new GameObject { Blueprint = Merged(oe.GetProperty("Blueprint").GetString()!) };
        if (oe.TryGetProperty("Id", out var id)) GameObject.SeenId(o.Id = id.GetInt32());
        foreach (var pe in oe.GetProperty("Parts").EnumerateArray())
        {
            var type = pe.GetProperty("Type").GetString()!;
            // 已經沒有的屬性略過
            var known = GameObjectFactory.SavedProperties(GameObjectFactory.PartType(type)).Select(p => p.Name).ToHashSet();
            // 沒寫的屬性跟藍圖一樣
            var full = GameObjectFactory.Has(o.Blueprint)
                ? new Dictionary<string, string>(GameObjectFactory.Get(o.Blueprint).Parts.FirstOrDefault(p => p.Name == type).Attrs ?? new()) : new();
            foreach (var attr in pe.EnumerateObject())
                if (known.Contains(attr.Name)) full[attr.Name] = attr.Value.GetString()!;
            var part = o.AddPart(GameObjectFactory.CreatePart(type, full));
            if (part is Choppable tree) tree.Wood = "Wood";
            if (part is Schematic { Recipe: "Staff" } plan) plan.Recipe = "Club";
            if (part is Restocker { Always: "Pickaxe" } shop) shop.Always = "CopperPickaxe";
            if (part is Inventory bag)
                foreach (var item in pe.GetProperty("@Objects").EnumerateArray().Select(ReadObject))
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
        foreach (var se in oe.GetProperty("Stats").EnumerateObject())
        {
            var v = se.Value.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            o.Statistics[se.Name] = new Statistic { Name = se.Name, BaseValue = v[0], Bonus = v[1], Penalty = v[2], Min = v[3], Max = v[4] };
        }
        // 舊鐵鎬沒有價格零件。
        if (o.Blueprint == "Pickaxe" && !o.HasPart<Commerce>())
            o.AddPart(new Commerce { Value = GameObjectFactory.Template("Pickaxe")!.ValueEach });
        GameObjectFactory.AddMissingStats(o);
        if (oe.TryGetProperty("Tags", out var tags))
            foreach (var te in tags.EnumerateObject()) o.Tags[te.Name] = te.Value.GetString()!;
        else
            foreach (var kv in GameObjectFactory.Template(o.Blueprint)?.Tags ?? new()) o.Tags[kv.Key] = kv.Value;
        o.GetPart<Body>()?.RefreshGear();
        return o;
    }
}
