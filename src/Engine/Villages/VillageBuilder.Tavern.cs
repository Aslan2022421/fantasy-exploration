namespace FantasyExploration.Engine;

// 旅店：每個聚落的中心一間，佔廣場以外最大的一塊地（VillagePlan）。大廳有老闆、桌子與客人坐的椅子，另一頭用牆隔出客房
// （規格見 design/plan/world.md「聚落的房間」）。村民來坐下喝酒在 GameState.Tavern
public static partial class VillageBuilder
{
    public const string Innkeeper = "Innkeeper", TavernChair = "TavernChair", InnBed = "InnBed";

    // 用自己的亂數，不動村子生成的
    public const int TavernSalt = 127;

    // 桌子 2、椅子 4、床 3：舊版 v0.1.7 的酒館與旅店（settle-buildings.js 的 tavern、inn）
    private const int Tables = 2, Seats = 4, GuestBeds = 3;

    // 客房裡面多寬；大廳至少要留多寬才隔（自訂）
    private const int GuestWidth = 3, HallWidth = 5;

    // 隔得出客房的旅店，外牆長的那邊至少多長：兩邊外牆、客房、隔牆、大廳
    public const int InnLength = GuestWidth + HallWidth + 3;

    public static void AddTavern(Zone zone, VillagePlan plan, Random rng)
    {
        if (plan.HouseOf(Innkeeper) is not { } inn) return;
        var hall = inn.Cells.ToHashSet();
        if (PartOff(zone, plan, inn, rng) is var (guests, entry))
        {
            hall.ExceptWith(guests);
            // 入口與裡外各一格不擺東西
            hall.ExceptWith(entry);
            var beds = FreeSpots(zone, guests);
            for (var i = 0; i < GuestBeds && PickSpot(beds, rng) is { } at; i++) Put(zone, InnBed, at.x, at.y, rng);
        }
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
    }

    // 在長的那一頭隔出客房，中間留一格當入口（不裝門，整間照樣算一間屋子）；回傳客房裡面的格子，與入口前後的格子。
    // 隔牆頂到的地方是外面的門、或地方不夠就不隔
    private static (List<(int x, int y)> Guests, List<(int x, int y)> Entry)? PartOff(Zone zone, VillagePlan plan, House inn, Random rng)
    {
        var r = inn.Walls;
        // a 是長的那個方向，b 是短的
        var wide = r.Width >= r.Height;
        (int x, int y) At(int a, int b) => wide ? (a, b) : (b, a);
        var (a1, a2, b1, b2) = wide ? (r.X1, r.X2, r.Y1, r.Y2) : (r.Y1, r.Y2, r.X1, r.X2);
        if (a2 - a1 - 1 < GuestWidth + 1 + HallWidth) return null;
        var sides = new[] { (Wall: a1 + GuestWidth + 1, In: -1), (Wall: a2 - GuestWidth - 1, In: 1) };
        rng.Shuffle(sides);
        foreach (var (at, inward) in sides)
        {
            if (plan.Doors.Any(d => Enumerable.Range(-1, 3).Any(n => d == At(at + n, b1) || d == At(at + n, b2)))) continue;
            var gap = (b1 + b2) / 2;
            for (var b = b1 + 1; b < b2; b++)
            {
                if (b == gap) continue;
                var (x, y) = At(at, b);
                foreach (var old in zone.ObjectsAt(x, y).Where(o => !o.HasTag("Floor")).ToList())
                {
                    var (ox, oy) = At(at - inward, b);
                    // 原本在那一格的人與東西挪到廳裡
                    zone.Remove(old);
                    zone.Add(old, ox, oy);
                }
                var wall = GameObjectFactory.Create("HouseWall", rng);
                wall.GetPart<Render>()!.RenderString = wide ? "║" : "═";
                wall.GetPart<Physics>()!.Owner = zone.VillageFaction;
                zone.Add(wall, x, y);
            }
            var entry = Enumerable.Range(-1, 3).Select(n => At(at + n, gap)).ToList();
            return ((from n in Enumerable.Range(1, GuestWidth) from b in Enumerable.Range(b1 + 1, b2 - b1 - 1)
                    where n > 1 || b != gap select At(at + inward * n, b)).ToList(), entry);
        }
        return null;
    }
}
