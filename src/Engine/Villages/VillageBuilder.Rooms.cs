namespace FantasyExploration.Engine;

// 從已經在區裡的門、木地板、箱子認出每一間屋子，再往裡面與門外擺東西，不看 VillagePlan。
// 擺的東西都不放在門前後那一格
public static partial class VillageBuilder
{
    // 在屋子裡（鋪木地板的格子）
    internal static bool Indoors(Zone zone, int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).Any(o => o.Blueprint == "WoodFloor");
    private static bool Walled(Zone zone, int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).Any(o => o.HasTag("Wall"));
    private static bool HasDoor(Zone zone, int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).Any(o => o.HasPart<Door>());
    private static bool ByDoor(Zone zone, int x, int y) => Roads.Ways.Any(w => HasDoor(zone, x + w.DX, y + w.DY));

    // 只有地面，頂多站著人
    private static bool Bare(Zone zone, int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).All(o => o.HasTag("Floor") || o.IsCreature);

    // 每一間屋子的格子（連牆和門），照第一扇門的位置排；elders 是要不要算村長家（有箱子的那一間）
    public static List<HashSet<(int x, int y)>> Rooms(Zone zone, bool elders)
    {
        var chest = zone.AllObjects().FirstOrDefault(o => o.Blueprint == "Chest");
        var rooms = new List<HashSet<(int x, int y)>>();
        foreach (var d in zone.AllObjects().Where(o => o.HasPart<Door>() && Indoors(zone, o.X, o.Y)).OrderBy(o => o.X).ThenBy(o => o.Y))
            if (!rooms.Any(r => r.Contains((d.X, d.Y)))) rooms.Add(Room(zone, d.X, d.Y));
        return rooms.Where(r => elders || chest == null || !r.Contains((chest.X, chest.Y))).ToList();
    }

    // 從門口往屋裡走得到的木地板，加上圍著它的牆和門。兩間屋子的牆貼在一起時不會走到隔壁
    private static HashSet<(int x, int y)> Room(Zone zone, int x, int y)
    {
        var room = new HashSet<(int x, int y)> { (x, y) };
        var queue = new Queue<(int x, int y)>(Roads.Ways.Select(w => (x: x + w.DX, y: y + w.DY)).Where(p => Indoors(zone, p.x, p.y) && !Walled(zone, p.x, p.y) && !HasDoor(zone, p.x, p.y)));
        room.UnionWith(queue);
        while (queue.TryDequeue(out var at))
            foreach (var n in GameState.Neighbors(at.x, at.y))
                if (Indoors(zone, n.x, n.y) && room.Add(n) && !Walled(zone, n.x, n.y) && !HasDoor(zone, n.x, n.y)) queue.Enqueue(n);
        return room;
    }

    // 屋裡的空格，靠牆的先、其他的後，門口那一格留著走路。PickSpot 拿走一格：靠牆的用完才拿其他的
    public static (List<(int x, int y)> Walls, List<(int x, int y)> Others) FreeSpots(Zone zone, IEnumerable<(int x, int y)> room)
    {
        var free = Empty(zone, room).Where(p => !ByDoor(zone, p.x, p.y)).ToLookup(p => Roads.Ways.Any(w => Walled(zone, p.x + w.DX, p.y + w.DY)));
        return (free[true].ToList(), free[false].ToList());
    }

    public static (int x, int y)? PickSpot((List<(int x, int y)> Walls, List<(int x, int y)> Others) free, Random rng)
    {
        var from = free.Walls.Count > 0 ? free.Walls : free.Others;
        if (from.Count == 0) return null;
        var at = from[rng.Next(from.Count)];
        from.Remove(at);
        return at;
    }

    // 貼著牆外面、什麼都沒有的格子，不含門前那一格
    public static List<(int x, int y)> OutsideWalls(Zone zone, HashSet<(int x, int y)> room) =>
        room.SelectMany(p => GameState.Neighbors(p.x, p.y)).Distinct()
            .Where(p => !room.Contains(p) && !Indoors(zone, p.x, p.y) && !ByDoor(zone, p.x, p.y) && zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor"))).OrderBy(p => p).ToList();

    // 屋裡的火把架放在角落，照 Qud 的 Torchpost InsideCorner。戶外的在 AddStreetLamps
    public static void AddLamps(Zone zone, Random rng)
    {
        foreach (var room in Rooms(zone, elders: true))
        {
            var corners = room.Where(p => !ByDoor(zone, p.x, p.y) && (Walled(zone, p.x - 1, p.y) || Walled(zone, p.x + 1, p.y))
                && (Walled(zone, p.x, p.y - 1) || Walled(zone, p.x, p.y + 1))).OrderBy(p => p).ToArray();
            // 先依房間形狀排出順序，再跳過被家具占用的角落，讀舊檔補燈也能沿用同一順序。
            var left = rng.Next(1, 3);
            rng.Shuffle(corners);
            foreach (var (x, y) in corners)
            {
                if (!Bare(zone, x, y)) continue;
                Put(zone, "TorchSconce", x, y, rng);
                if (--left == 0) break;
            }
        }
    }

    // 戶外的火把架用的 salt
    public const int StreetLampSalt = 129;

    // 離廣場的角、離門最多幾格（自訂）；門前的大路有 3 格寬
    private const int CornerReach = 2, DoorReach = 3;

    // 門外有火把架的房子（使用者同意）：公用的，還有衛兵與守望的人在的
    private static readonly string[] LitOutside = { Innkeeper, "Hall", WorkHouses.Barracks, WorkHouses.Castle, "Watchtower" };

    // 戶外的火把架：廣場四個角各一盞，公用的房子門旁貼著外牆一盞。路鋪好之後才放，不放在路上與門前
    public static void AddStreetLamps(Zone zone, VillagePlan plan, Random rng)
    {
        var square = plan.Square;
        bool Clear((int x, int y) p) => Bare(zone, p.x, p.y) && plan.HouseAt(p.x, p.y) == null && !ZoneBuilder.IsRoad(zone, p.x, p.y) && !ByDoor(zone, p.x, p.y);
        static int Gap((int x, int y) a, (int x, int y) b) => (a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y);
        static bool Near((int x, int y) a, (int x, int y) b, int reach) => Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y)) <= reach;
        // 角落那一格有路或東西就用附近最近的空地，附近都是路就不放，才不會兩盞擠在一起
        foreach (var corner in new[] { (square.X1, square.Y1), (square.X2, square.Y1), (square.X1, square.Y2), (square.X2, square.Y2) })
            if (square.Shrink(-CornerReach).Cells.Where(p => Near(p, corner, CornerReach) && Clear(p)).OrderBy(p => Gap(p, corner)).ThenBy(p => p).Cast<(int x, int y)?>().FirstOrDefault() is { } at) Put(zone, "TorchSconce", at.x, at.y, rng);
        foreach (var house in plan.Houses.Where(h => LitOutside.Contains(h.Use)))
        {
            var door = plan.Doors.First(d => house.OnWall(d.x, d.y));
            var beside = house.Cells.SelectMany(p => Roads.Ways.Select(w => (x: p.x + w.DX, y: p.y + w.DY))).Distinct().Where(p => !house.Covers(p.x, p.y) && Clear(p));
            // 門旁的牆邊都是路，就放在門附近離牆一點的地方
            if (!beside.Any(p => Near(p, door, DoorReach)) && new Rect(door.x, door.y, door.x, door.y).Shrink(-DoorReach).Cells.Where(Clear).ToList() is { Count: > 0 } open) beside = open;
            if (beside.OrderBy(p => Gap(p, door)).ThenBy(p => p).Cast<(int x, int y)?>().FirstOrDefault() is { } at) Put(zone, "TorchSconce", at.x, at.y, rng);
        }
    }

    // 椅子用的 salt，跟商人一樣不動村子生成的亂數
    public const int ChairSalt = 10;

    // 椅子：每間屋子裡 0～1 張（Qud 的 PopulationTables：Villages_BuildingContents_Dwelling_House 的 *Seating，Hint 是 Inside）
    public static void AddChairs(Zone zone, Random rng)
    {
        foreach (var room in Rooms(zone, elders: true))
            if (rng.Next(2) == 1) PutInside(zone, room, "Chair", rng);
    }

    // 書用的 salt，跟商人一樣不動村子生成的亂數
    public const int BookSalt = 39;

    // 替人抄書的村子：每間屋子裡各一本舊書
    public static void AddBooks(Zone zone, Random rng)
    {
        foreach (var room in Rooms(zone, elders: true)) PutInside(zone, room, "OldBook", rng);
    }

    private static void PutInside(Zone zone, HashSet<(int x, int y)> room, string blueprint, Random rng)
    {
        var spots = room.Where(p => Bare(zone, p.x, p.y) && !ByDoor(zone, p.x, p.y)).OrderBy(p => p).ToList();
        if (spots.Count == 0) return;
        var (x, y) = spots[rng.Next(spots.Count)];
        Put(zone, blueprint, x, y, rng);
    }

    // 碎石用的 salt，跟商人一樣不動村子生成的亂數
    public const int BurntSalt = 42;

    // 燒掉過、後來重蓋的村子：屋外的空地上零星有碎石堆，機會跟廢墟地上的一樣（RuinDamage 的十二分之一）
    public static void AddRubble(Zone zone, Random rng)
    {
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                var here = zone.ObjectsAt(x, y).ToList();
                if (here.Any(o => !o.HasTag("Floor") || o.Blueprint == "WoodFloor") || ByDoor(zone, x, y) || rng.Next(12) != 0) continue;
                foreach (var old in here) zone.Remove(old);
                zone.Add(GameObjectFactory.Create(RuinBuilder.Rubble, rng), x, y);
            }
    }
}
