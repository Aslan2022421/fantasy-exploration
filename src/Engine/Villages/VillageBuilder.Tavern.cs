namespace FantasyExploration.Engine;

// 旅店：每個聚落的中心一間，佔廣場以外最大的一塊地（VillagePlan）。樓下整間是大廳，有老闆、桌子與客人坐的椅子；客房在二樓（InnUpstairs）
// （規格見 design/plan/world.md「聚落的房間」）。村民來坐下喝酒在 GameState.Tavern
public static partial class VillageBuilder
{
    public const string Innkeeper = "Innkeeper", InnClerk = "InnClerk", TavernChair = "TavernChair", InnBed = "InnBed";

    // 顧旅店櫃台的：老闆與夜班的
    public static bool IsInnStaff(GameObject o) => o.Blueprint is Innkeeper or InnClerk;

    // 用自己的亂數，不動村子生成的
    public const int TavernSalt = 127;

    // 椅子 8 張，傍晚坐得下多數人（使用者定；舊版 v0.1.7 的酒館是桌子 2、椅子 4，照同樣的比例加桌子）
    private const int Tables = 4, Seats = 8;

    // 旅店外牆長的那邊至少多長，二樓才排得出三間房間（自訂）
    public const int InnLength = 11;

    public static void AddTavern(Zone zone, VillagePlan plan, Random rng)
    {
        if (plan.HouseOf(Innkeeper) is not { } inn) return;
        var hall = inn.Cells.ToHashSet();
        var spots = FreeSpots(zone, hall);
        if (PickSpot(spots, rng) is not { } stand) return;
        Place(zone, Innkeeper, stand.x, stand.y, rng, zone.Tier);
        // 桌子擺在廳裡，椅子靠著桌子
        for (var i = 0; i < Tables; i++)
        {
            var middle = FreeSpots(zone, hall).Others.Where(p => GameState.Neighbors(p.x, p.y).All(n => zone.ObjectsAt(n.x, n.y).All(o => o.HasTag("Floor") || o.IsCreature || o.HasTag("Wall")))).ToList();
            if (middle.Count == 0) break;
            var (tx, ty) = middle[rng.Next(middle.Count)];
            Put(zone, "Table", tx, ty, rng);
            foreach (var dx in new[] { -1, 1 })
                if (FreeSpots(zone, hall) is var left && (left.Walls.Contains((tx + dx, ty)) || left.Others.Contains((tx + dx, ty)))) Put(zone, TavernChair, tx + dx, ty, rng);
        }
        // 廳太小擺不下桌邊的，椅子靠牆放
        var edge = FreeSpots(zone, hall);
        for (var short_ = Seats - hall.Count(p => zone.ObjectsAt(p.x, p.y).Any(o => o.Blueprint == TavernChair)); short_ > 0 && PickSpot(edge, rng) is { } at; short_--)
            Put(zone, TavernChair, at.x, at.y, rng);
        // 夜班的站在老闆旁邊
        var (walls, others) = FreeSpots(zone, hall);
        var (cx, cy) = walls.Concat(others).OrderBy(p => (p.x - stand.x) * (p.x - stand.x) + (p.y - stand.y) * (p.y - stand.y)).ThenBy(p => p).FirstOrDefault(stand);
        Place(zone, InnClerk, cx, cy, rng, zone.Tier).GetPart<Brain>()!.WatchesNights();
    }
}
