namespace FantasyExploration.Engine;

// 從已經在區裡的門、木地板、箱子認出每一間屋子，再往裡面與門外擺東西。舊存檔補東西也用這些，所以不看 VillagePlan。
// 擺的東西都不放在門前後那一格
public static partial class VillageBuilder
{
    private static bool Indoors(Zone zone, int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).Any(o => o.Blueprint == "WoodFloor");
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

    // 火把架：每間屋子門外兩格內 1～2 盞、屋內角落 1～2 盞（Qud 的 PopulationTables：Torchpost，OutsideDoor:2 與 InsideCorner；
    // 每間都放是自訂）。舊存檔補燈也用這個
    public static void AddLamps(Zone zone, Random rng)
    {
        foreach (var room in Rooms(zone, elders: true))
        {
            var outside = new List<(int x, int y)>();
            foreach (var (x, y) in room.Where(p => HasDoor(zone, p.x, p.y)).OrderBy(p => p))
                foreach (var w in Roads.Ways.Where(w => Zone.Inside(x + w.DX, y + w.DY) && !Indoors(zone, x + w.DX, y + w.DY)))
                    // 門前那一格的左右兩側
                    outside.AddRange(new[] { -2, -1, 1, 2 }.Select(i => (x: x + w.DX + i * w.DY, y: y + w.DY + i * w.DX)));
            outside = outside.Distinct().Where(p => Bare(zone, p.x, p.y) && !Indoors(zone, p.x, p.y) && !ByDoor(zone, p.x, p.y)).ToList();
            var corners = room.Where(p => Bare(zone, p.x, p.y) && !ByDoor(zone, p.x, p.y) && (Walled(zone, p.x - 1, p.y) || Walled(zone, p.x + 1, p.y))
                && (Walled(zone, p.x, p.y - 1) || Walled(zone, p.x, p.y + 1))).OrderBy(p => p).ToList();
            foreach (var spots in new[] { outside, corners })
                for (var left = rng.Next(1, 3); left > 0 && spots.Count > 0; left--)
                {
                    var i = rng.Next(spots.Count);
                    Put(zone, "TorchSconce", spots[i].x, spots[i].y, rng);
                    spots.RemoveAt(i);
                }
        }
    }

    // 椅子用的 salt，跟商人一樣不動村子生成的亂數
    public const int ChairSalt = 10;

    // 椅子：每間屋子裡 0～1 張（Qud 的 PopulationTables：Villages_BuildingContents_Dwelling_House 的 *Seating，Hint 是 Inside）。舊存檔補椅子也用這個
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
