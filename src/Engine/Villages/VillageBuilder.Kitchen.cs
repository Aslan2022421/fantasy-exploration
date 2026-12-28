namespace FantasyExploration.Engine;

// 廚房：住家裡的一角，一個灶台或鍋爐、一張桌子。有房子的每一區放一個，抽一種，隨機挑一間屋（Qud 的 Village.generateVillageOven、PlaceObjectInBuilding；
// 那裡有十分之一放在屋外，我們的廚房一定在屋裡）。它擋路，所以屋裡其他東西都擺好了才放；大家都能用，沒有主人
public static partial class VillageBuilder
{
    public const string Oven = "Oven", Boiler = "Boiler";

    // 用自己的亂數，不動村子生成的
    public const int KitchenSalt = 46;

    // 舊存檔補廚房也用這個。住家認床；桌子用屋裡原本的，沒有才補一張
    public static void AddKitchen(Zone zone, Random rng)
    {
        if (zone.AllObjects().Any(o => o.HasPart<Oven>())) return;
        var homes = Rooms(zone, elders: true).Where(r => HasIn(zone, r, "Bed").Any());
        foreach (var room in Ruins.Shuffled(homes, rng))
        {
            var tables = HasIn(zone, room, "Table").Select(o => (o.X, o.Y)).ToList();
            int Away((int x, int y) p) => tables.Count == 0 ? 0 : tables.Min(t => Math.Abs(t.X - p.x) + Math.Abs(t.Y - p.y));
            // 靠牆、離桌子最近的；擋住別的東西就換下一格
            var spots = Ruins.Shuffled(FreeSpots(zone, room).Walls, rng).OrderBy(Away);
            if (spots.Where(p => LeavesRoom(zone, room, p)).Cast<(int x, int y)?>().FirstOrDefault() is not { } at) continue;
            zone.Add(GameObjectFactory.Create(rng.Next(2) == 0 ? Oven : Boiler, rng), at.x, at.y);
            if (tables.Count == 0 && PickSpot(FreeSpots(zone, room), rng) is { } desk) Put(zone, "Table", desk.x, desk.y, rng);
            return;
        }
    }

    private static IEnumerable<GameObject> HasIn(Zone zone, HashSet<(int x, int y)> room, string blueprint) =>
        room.SelectMany(p => zone.ObjectsAt(p.x, p.y)).Where(o => o.Blueprint == blueprint);

    // 這一格擋住之後，從門口照樣走得到屋裡其他每一格（只走上下左右）
    private static bool LeavesRoom(Zone zone, HashSet<(int x, int y)> room, (int x, int y) blocked)
    {
        var left = room.Where(p => p != blocked && !Walled(zone, p.x, p.y) && zone.ObjectsAt(p.x, p.y).All(o => o.IsCreature || o.HasPart<Door>() || o.GetPart<Physics>()?.Solid != true)).ToHashSet();
        var queue = new Queue<(int x, int y)>(left.Where(p => HasDoor(zone, p.x, p.y)).Take(1));
        foreach (var p in queue) left.Remove(p);
        while (queue.TryDequeue(out var at))
            foreach (var w in Roads.Ways)
                if (left.Remove((at.x + w.DX, at.y + w.DY))) queue.Enqueue((at.x + w.DX, at.y + w.DY));
        return left.Count == 0;
    }
}
