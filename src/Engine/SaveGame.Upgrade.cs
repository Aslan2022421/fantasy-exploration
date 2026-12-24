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

    private static string NewName(string blueprint, int version) => version < 29 ? OldBlueprints.GetValueOrDefault(blueprint, blueprint) : blueprint;

    // 自動撿的開關：兩種併成一種時，任何一種開著就算開
    private static Dictionary<string, bool> AdoptAutoPicks(Dictionary<string, bool> picks, int version) =>
        picks.GroupBy(kv => NewName(kv.Key, version)).ToDictionary(g => g.Key, g => g.Any(kv => kv.Value));

    private static List<Loadout> AdoptLoadouts(List<Loadout> loadouts, int version)
    {
        foreach (var l in loadouts) l.Slots = l.Slots.ToDictionary(kv => kv.Key, kv => NewName(kv.Value, version));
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
