namespace FantasyExploration.Engine;

// 酒館兼旅館：每個聚落的中心挑一間不是村長家、也還沒有人開店的屋子，最大的那一間；老闆站在裡面，再擺客人坐的椅子與桌子
// （規格見 design/plan/world.md「聚落的房間」）。村民來坐下喝酒在 GameState.Tavern
public static partial class VillageBuilder
{
    public const string Innkeeper = "Innkeeper", TavernChair = "TavernChair";

    // 用自己的亂數，不動村子生成的
    public const int TavernSalt = 127;

    // 椅子 2～4 張照 Qud 坐人的屋子（Villages_BuildingTheme_Standard）；桌子原本就有一張，再加一張（自訂）
    private const int FewestChairs = 2, MostChairs = 4;

    public static void AddTavern(Zone zone, Random rng)
    {
        var rooms = Rooms(zone, elders: false);
        var free = rooms.Where(r => !zone.Creatures.Any(o => o.IsTrader && r.Contains((o.X, o.Y)))).ToList();
        // 屋子不夠就跟別家店擠
        if ((free.Count > 0 ? free : rooms).MaxBy(r => r.Count) is not { } room) return;
        var spots = FreeSpots(zone, room);
        if (PickSpot(spots, rng) is not { } stand) return;
        Place(zone, Innkeeper, stand.x, stand.y, rng, zone.Tier);
        foreach (var thing in Enumerable.Repeat(TavernChair, rng.Next(FewestChairs, MostChairs + 1)).Append("Table"))
            if (PickSpot(spots, rng) is { } at && (thing != "Table" || LeavesRoom(zone, room, at))) Put(zone, thing, at.x, at.y, rng);
    }
}
