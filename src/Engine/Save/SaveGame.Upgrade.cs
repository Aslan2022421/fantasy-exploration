using System.Globalization;
using System.Text.Json;

namespace FantasyExploration.Engine;

// 讀到舊版存檔時補上後來才有的東西
public static partial class SaveGame
{
    // 第 28 版以前的裝備 → 現在的同一件。有幾個代號（BronzeDagger）現在是更高階的東西，所以照存檔版本換，不能只看代號在不在。
    // 鐵長劍沒有了，換成同一階的銅長劍
    private static readonly Dictionary<string, string> OldBlueprints = new()
    {
        ["BronzeDagger"] = "CopperDagger", ["BronzeLongSword"] = "CopperLongSword", ["IronLongSword"] = "CopperLongSword", ["IronArrow"] = "BronzeArrow",
    };

    // 第 29 版以前的生物 → 換掉牠的那一種
    private static readonly Dictionary<string, string> OldCreatures = new()
    {
        ["CyclopsApe"] = "Ogre", ["WaterSprite"] = "LizardMan", ["SultanCroc"] = "Hydra", ["CrystalBeast"] = "AmethystMan",
    };

    // 同一批生物的屍體：屍體上寫著死的是誰
    private static readonly Dictionary<string, string> OldCorpses = new()
    {
        ["獨眼猿的屍體"] = "Ogre", ["水妖的屍體"] = "LizardMan", ["巨鱷的屍體"] = "Hydra", ["水晶獸的屍體"] = "AmethystMan",
    };

    private static string NewName(string blueprint, int version)
    {
        // 第 47 版的獨立市集在世界地圖上的那一格，換回原本的地形
        if (version < 48 && blueprint == "WorldMarket") return "WorldDesert";
        if (version < 29) blueprint = OldBlueprints.GetValueOrDefault(blueprint, blueprint);
        return version < 30 ? OldCreatures.GetValueOrDefault(blueprint, blueprint) : blueprint;
    }

    // 每個聚落中心以外的 8 區
    private static IEnumerable<(int x, int y)> Outskirts(ZoneManager world) =>
        from v in world.Villages from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 } where (dx, dy) != (0, 0) select (v.x + dx, v.y + dy);

    private static void BlockOutskirts(ZoneManager world) => world.OldWilds.UnionWith(Outskirts(world).Select(p => $"{p.x}.{p.y}"));

    // 第 48 版以前的聚落只有中心一區，做買賣的（WorldCards 的 market）外圍各區是市集。已經生成過的照舊：
    // 有帳篷的還是市集，其他的是野外；據點、遺跡、洞口那幾區也是野外。只去過地下的，照那時候是不是市集，地表的樓梯才對得起來。
    // 剩下沒去過的才照大小蓋。oldWilds 是第 48 版記著的野外，更舊的沒有市集是 null
    private static void AdoptSettlements(ZoneManager world, HashSet<string>? oldWilds)
    {
        var (wilds, markets) = (new List<string>(), new List<string>());
        foreach (var (x, y) in Outskirts(world))
        {
            var id = $"{x}.{y}";
            var taken = world.Lairs.At(x, y) != null || world.Ruins.At(x, y) != null || world.IsVillageCave(x, y);
            var center = (x: x / ZoneManager.ZonesPerCell * ZoneManager.ZonesPerCell + 1, y: y / ZoneManager.ZonesPerCell * ZoneManager.ZonesPerCell + 1);
            var surface = world.Zones.GetValueOrDefault(ZoneManager.MakeId(x, y, Zone.SurfaceZ));
            var below = world.Zones.ContainsKey(ZoneManager.MakeId(x, y, Zone.SurfaceZ + 1));
            var market = surface != null ? surface.AllObjects().Any(o => o.Blueprint == MarketBuilder.Canvas)
                : below && !taken && oldWilds?.Contains(id) == false && world.Cards?.Village(center.x, center.y)?.Place.Id == "market";
            if (market) markets.Add(id);
            else if (taken || surface != null || below) wilds.Add(id);
        }
        world.OldWilds.Clear();
        world.OldWilds.UnionWith(wilds);
        world.OldMarkets.UnionWith(markets);
        world.ForgetSettlements();
    }

    // 第 29 版以前的屍體：名字、顏色、重量、切得到的肉都換成新的那一種
    private static void AdoptCorpse(GameObject o)
    {
        if (!o.HasTag("Corpse") || o.GetPart<Render>() is not { } look || !OldCorpses.TryGetValue(look.DisplayName, out var kind)) return;
        var dead = GameObjectFactory.Template(kind)!;
        (look.DisplayName, look.Color) = (dead.Name + "的屍體", dead.GetPart<Render>()!.Color);
        var corpse = dead.GetPart<Corpse>()!;
        o.GetPart<Physics>()!.Weight = corpse.Weight;
        if (o.GetPart<Butcherable>() is not { } cut) return;
        if (corpse.Meat == "") o.RemovePart(cut);
        else cut.Meat = corpse.Meat;
    }

    // 存檔的時候這種生物還沒有的零件，照藍圖補上
    private static void AddNewParts(GameObject o)
    {
        if (!GameObjectFactory.Has(o.Blueprint)) return;
        foreach (var (name, attrs) in GameObjectFactory.Get(o.Blueprint).Parts)
            if (LaterParts.Contains(name) && o.Parts.All(p => p.GetType().Name != name)) o.AddPart(GameObjectFactory.CreatePart(name, attrs));
    }

    private static readonly HashSet<string> LaterParts = new() { nameof(ReflectDamage), nameof(Stinger), nameof(BleedingOnHit), nameof(SelfPreservation), nameof(SporePuffer), nameof(Choppable), nameof(Anvil), nameof(Preservable) };

    // 存檔裡有、現在已經沒有的零件：讀到就略過（第 35 版以前的老虎有 ProneOnHit，第 54 版以前的冒險者有飽食與水分、會極餓、會變成吸血鬼）
    private static readonly HashSet<string> GoneParts = new() { "ProneOnHit", "Stomach", "FamishedEffect", "VampireEffect" };

    // 存檔裡有、現在已經沒有的東西：讀到就略過，地上、背包、身上的都一樣（第 49 版以前有發光菇）
    private static readonly HashSet<string> GoneBlueprints = new() { "GlowMushroom", "GlowMushroomPlant", "ShadeLens" };
    private static bool IsGone(JsonElement oe) => GoneBlueprints.Contains(oe.GetProperty("Blueprint").GetString()!);

    // 自動撿的開關：兩種併成一種時，任何一種開著就算開
    private static Dictionary<string, bool> AdoptAutoPicks(Dictionary<string, bool> picks, int version) =>
        picks.GroupBy(kv => NewName(kv.Key, version)).ToDictionary(g => g.Key, g => g.Any(kv => kv.Value));

    private static List<Loadout> AdoptLoadouts(List<Loadout> loadouts, int version)
    {
        foreach (var l in loadouts) l.Slots = l.Slots.Where(kv => kv.Key != "Floating" && !GoneBlueprints.Contains(kv.Value)).ToDictionary(kv => kv.Key, kv => NewName(kv.Value, version));
        return loadouts;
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

    // 第 30 版以前沒有據點：地表或底下任何一層已經去過的，那一處就沒有，去過的區才不會跟洞口打架。
    // lost 是存檔記著哪幾處沒有；null 是更舊的存檔，照現在去過的區算
    private static void AdoptLairs(ZoneManager world, List<string>? lost)
    {
        foreach (var lair in world.Lairs.All.ToList())
            if (lost?.Contains(lair.Id) ?? Enumerable.Range(Zone.SurfaceZ, lair.Below.Count + 1).Any(z => world.Zones.ContainsKey(ZoneManager.MakeId(lair.WX, lair.WY, z))))
                world.LoseLair(lair);
    }

    // 第 31 版以前沒有遺跡、第 32 版的遺跡裡面還是天然洞穴：做法同上。留下來的遺跡，已經生成的每一層照遺跡的階級
    private static void AdoptRuins(ZoneManager world, List<string>? lost)
    {
        foreach (var ruin in world.Ruins.All.ToList())
        {
            var levels = Enumerable.Range(Zone.SurfaceZ, ruin.Below.Count + 1).Select(z => world.Zones.GetValueOrDefault(ZoneManager.MakeId(ruin.WX, ruin.WY, z))).Where(z => z != null).ToList();
            if (lost?.Contains(ruin.Id) ?? levels.Count > 0) world.LoseRuin(ruin);
            else foreach (var level in levels) level!.TierOverride = ruin.Tier;
        }
    }

    // 第 33 版以前村莊底下一定有樓梯：地表或地下第 1 層已經去過的村莊維持原樣（樓梯還在），
    // 其他村莊的洞口改到村外（VillageCave）。
    // 挑中的洞口區已經去過、那裡沒有樓梯的，也照舊放在村子底下；少一座會影響別座挑哪一區，所以重挑到沒有為止
    private static void AdoptVillages(ZoneManager world)
    {
        foreach (var v in world.Villages)
            if (world.Zones.ContainsKey(ZoneManager.MakeId(v.x, v.y, Zone.SurfaceZ)) || world.Zones.ContainsKey(ZoneManager.MakeId(v.x, v.y, Zone.SurfaceZ + 1)))
                world.OldVillages.Add($"{v.x}.{v.y}");
        while (true)
        {
            world.ForgetVillageCaves();
            var stuck = world.Villages.Where(v => world.VillageCave(v.x, v.y) is { } cave
                && (Lacks<StairsDown>(cave, Zone.SurfaceZ) || Lacks<StairsUp>(cave, Zone.SurfaceZ + 1))).ToList();
            if (stuck.Count == 0) return;
            foreach (var v in stuck) world.OldVillages.Add($"{v.x}.{v.y}");
        }

        bool Lacks<T>((int x, int y) cave, int z) where T : Part =>
            world.Zones.GetValueOrDefault(ZoneManager.MakeId(cave.x, cave.y, z)) is { } zone && !zone.AllObjects().Any(o => o.HasPart<T>());
    }

    // 村民身上本來沒有東西（沒有 Inventory 零件）的存檔：村子裡的人照新的村莊補上，也補上鐵匠與藥師。有沒有這個零件就看得出來，不必看版本
    private static void AdoptGoods(ZoneManager world)
    {
        foreach (var village in world.Zones.Values.Where(z => z.Z == Zone.SurfaceZ && world.IsVillage(z.WX, z.WY)).ToList())
        {
            if (village.AllObjects().All(o => !o.HasPart<Talker>() || o.HasPart<Inventory>())) continue;
            VillageTrades.Fill(world, village, world.TerrainAt(village.WX, village.WY));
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
}
