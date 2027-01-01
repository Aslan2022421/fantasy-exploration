namespace FantasyExploration.Engine;

// 旅店的二樓：地表的上一層，外牆跟樓下對齊，屋外是半空中。長的那一邊一條走廊，樓梯在走廊的一頭，
// 旁邊一排房間：離樓梯最遠的是老闆與夜班的，其他是客房。只看村莊的格局算出來，樓上樓下的樓梯在同一格
public sealed class InnUpstairs
{
    public const int Z = Zone.SurfaceZ - 1;
    public const string GoingUp = "InnStairsUp", GoingDown = "InnStairsDown", Air = "OpenAir";

    // 用自己的亂數，不動村子生成的
    private const int Salt = 130;

    // 客床 3 張照舊版 v0.1.7 的 inn；房間最多幾間、一間連隔牆至少佔幾格是自訂
    private const int GuestBeds = 3, MostRooms = 4, RoomSpan = 3;

    // First、Last 是沿著走廊的範圍，都是房間裡面的格子
    private sealed record Room(int First, int Last)
    {
        public int Door => First + (Last - First + 1) / 2;
    }

    private readonly Rect walls;
    private readonly bool wide, low;
    private readonly List<Room> rooms = new();
    private readonly int keeper, corridor, partition, near, far, start, end;

    public (int x, int y) Stairs { get; }

    // 老闆的床、夜班的床在哪一格
    public (int x, int y) KeeperBed => At(rooms[keeper].First, far);
    public (int x, int y) ClerkBed => At(rooms[keeper].Last, far);

    public static InnUpstairs? Of(VillagePlan plan) => plan.HouseOf(VillageBuilder.Innkeeper) is { } inn ? new InnUpstairs(plan, inn.Walls) : null;

    // a 是長的那個方向，b 是短的
    private (int x, int y) At(int a, int b) => wide ? (a, b) : (b, a);

    private InnUpstairs(VillagePlan plan, Rect walls)
    {
        this.walls = walls;
        wide = walls.Width >= walls.Height;
        var (a1, a2, b1, b2) = wide ? (walls.X1, walls.X2, walls.Y1, walls.Y2) : (walls.Y1, walls.Y2, walls.X1, walls.X2);
        (start, end) = (a1 + 1, a2 - 1);
        // 樓梯在四個角挑一個不堵住樓下門口的
        bool ByDoor((int x, int y) p) => plan.Doors.Any(d => Math.Abs(d.x - p.x) + Math.Abs(d.y - p.y) <= 1);
        var corners = from side in new[] { true, false } from first in new[] { true, false } select (side, first);
        bool atStart;
        (low, atStart) = corners.OrderBy(c => ByDoor(At(c.first ? start : end, c.side ? b1 + 1 : b2 - 1))).First();
        (corridor, partition, near, far) = low ? (b1 + 1, b1 + 2, b1 + 3, b2 - 1) : (b2 - 1, b2 - 2, b2 - 3, b1 + 1);
        Stairs = At(atStart ? start : end, corridor);
        var count = Math.Min(MostRooms, (end - start + 2) / RoomSpan);
        var inside = end - start + 1 - (count - 1);
        for (int i = 0, from = start; i < count; i++)
        {
            var width = inside / count + (i < inside % count ? 1 : 0);
            rooms.Add(new Room(from, from + width - 1));
            from += width + 1;
        }
        keeper = atStart ? count - 1 : 0;
    }

    public static Zone Build(ZoneManager zm, int wx, int wy)
    {
        var up = Of(VillagePlan.Of(zm, wx, wy))!;
        var rng = new Random(zm.ZoneSeed(wx, wy, Z, Salt));
        var zone = new Zone { WX = wx, WY = wy, Z = Z, Home = zm.HomeOf(wx, wy), Name = "旅店", SurfaceTier = zm.SurfaceTierAt(wx, wy) };
        up.Fill(zone, rng);
        return zone;
    }

    private void Fill(Zone zone, Random rng)
    {
        var doors = rooms.Select(r => At(r.Door, partition)).ToHashSet();
        var inner = Enumerable.Range(start, end - start + 1).Select(a => At(a, partition))
            .Concat(rooms.Skip(1).SelectMany(r => Enumerable.Range(Math.Min(near, far), Math.Abs(far - near) + 1).Select(b => At(r.First - 1, b)))).ToHashSet();
        bool Wall(int x, int y) => walls.Contains(x, y) && (walls.OnEdge(x, y) || inner.Contains((x, y)));
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (!walls.Contains(x, y)) { zone.Add(GameObjectFactory.Create(Air, rng), x, y); continue; }
                zone.Add(GameObjectFactory.Create("WoodFloor", rng), x, y);
                if (doors.Contains((x, y))) { zone.Add(GameObjectFactory.Create("Door", rng), x, y); continue; }
                if (!Wall(x, y)) continue;
                var (cx, cy) = (x, y);
                var wall = GameObjectFactory.Create("HouseWall", rng);
                wall.GetPart<Render>()!.RenderString = SurfaceShapes.Joint((dx, dy) => Wall(cx + dx, cy + dy));
                wall.GetPart<Physics>()!.Owner = zone.VillageFaction;
                zone.Add(wall, x, y);
            }
        void Put(string blueprint, (int x, int y) at) => VillageBuilder.Put(zone, blueprint, at.x, at.y, rng);
        zone.Add(GameObjectFactory.Create(GoingDown, rng), Stairs.x, Stairs.y);
        // 走廊另一頭與每間房間各一盞
        Put("TorchSconce", At(Stairs == At(start, corridor) ? end : start, corridor));
        foreach (var room in rooms) Put("TorchSconce", At(room.First, near));
        foreach (var at in new[] { KeeperBed, ClerkBed })
        {
            Put("Bed", at);
            zone.ObjectsAt(at.x, at.y).Single(o => o.HasPart<Bed>()).Tags[VillageBuilder.TakenBed] = "1";
        }
        // 旅店外牆短的那邊至少 7 格，房間至少三排深，中間那一排放得下
        Put("Basket", At(rooms[keeper].First, far + Math.Sign(near - far)));
        // 客床一間一張輪著放，多的放第二張；只有一張的那間多一張桌子
        var guests = rooms.Where((_, i) => i != keeper).ToList();
        for (var i = 0; i < GuestBeds; i++)
            if (i < guests.Count * 2) Put(VillageBuilder.InnBed, At(i < guests.Count ? guests[i].First : guests[i - guests.Count].Last, far));
        foreach (var room in guests.Skip(Math.Max(0, GuestBeds - guests.Count))) Put("Table", At(room.Last, far));
    }
}
