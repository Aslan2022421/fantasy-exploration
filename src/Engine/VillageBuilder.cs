namespace FantasyExploration.Engine;

// 村莊：中間一條橫街，上下兩排房子，門都朝街；一間住一個人，第一間是村長的；街上有幾隻山羊。
// 往下的樓梯位置由區的編號決定，撞到樓梯的那間房子就不蓋
public static class VillageBuilder
{
    private const int Left = 15, Right = 65, Top = 1, Bottom = 23;
    private static readonly int[] Columns = { 17, 33, 49 };

    // 商人（V2）：開局村一定有，其他村 30%（照 Qud）。機率用 ZoneSeed 加沒用過的 salt 7，不動村子生成的亂數
    public const int MerchantChancePercent = 30;
    public const int MerchantSalt = 7;

    // 火把架用的 salt，跟商人一樣不動村子生成的亂數
    public const int LampSalt = 9;

    // 村子的範圍，生成草原時這裡不長樹
    public static bool Covers(int x, int y) => x >= Left && x <= Right && y >= Top && y <= Bottom;

    // merchantRng 不是 null 時再放一位商人（V2）；styleRng 不是 null 時每一間各抽方屋或圓屋；圓屋四個角削掉，屋裡的東西跟著往裡挪一格
    public static void Build(Zone zone, int stairsX, int stairsY, Random rng, Random? merchantRng = null, Random? styleRng = null)
    {
        var houses = new List<(int x, int y, int w, int h, int inset)>();
        foreach (var upper in new[] { true, false })
            foreach (var column in Columns)
            {
                int w = rng.Next(8, 12), h = rng.Next(5, 8);
                int x = column + rng.Next(0, 3), y = upper ? 9 - h : 15;
                if (stairsX >= x - 1 && stairsX <= x + w && stairsY >= y - 1 && stairsY <= y + h) continue;
                var round = styleRng != null && VillageHouses.IsRound(styleRng);
                House(zone, x, y, w, h, doorAtBottom: upper, round, rng);
                houses.Add((x, y, w, h, round ? 2 : 1));
            }

        for (var i = 0; i < houses.Count; i++)
        {
            var (x, y, w, h, inset) = houses[i];
            // 村長和一半的人在自家門口的街上，一進村就看得到；其他人在屋裡
            var outside = i % 2 == 0;
            var homeY = outside ? (y < 12 ? y + h + 1 : y - 2) : y + h / 2;
            Place(zone, i == 0 ? "VillageElder" : "Villager", x + w / 2 + (outside ? 2 : 0), homeY, rng);
            Put(zone, "Bed", x + inset, y + 1, rng);
            Put(zone, "Table", x + w - 1 - inset, y + 1, rng);
        }
        var (cx, cy, cw, ch, shift) = houses[0];
        Put(zone, "Chest", cx + cw - 1 - shift, cy + ch - 2, rng);
        for (var i = 0; i < 3; i++) Place(zone, "Goat", rng.Next(Left, Right), rng.Next(11, 14), rng);
        if (merchantRng != null) AddMerchant(zone, merchantRng);
    }

    // 商人在一間不是村長家的屋子裡，1% 在屋外牆邊（照 Qud 的 Village：PlaceObjectInBuilding，If.OneIn(100) 是 Outside）。
    // 用門和箱子認房子：有箱子的那一間是村長家。舊存檔補商人時也用這個，所以只看已經在區裡的門、地板和箱子
    public static void AddMerchant(Zone zone, Random rng)
    {
        var rooms = Rooms(zone, elders: false);
        if (rooms.Count == 0) return;
        var room = rooms[rng.Next(rooms.Count)];
        // 屋裡只剩地板的格子；屋外是貼著牆、什麼都沒有的格子
        var inside = room.Where(p => zone.ObjectsAt(p.x, p.y).Count == 1).ToList();
        var outside = OutsideWalls(zone, room);
        var spots = (rng.Next(100) == 0 ? outside : inside) is { Count: > 0 } wanted ? wanted : inside.Count > 0 ? inside : outside;
        if (spots.Count == 0) return;
        var (x, y) = spots.OrderBy(p => p).ElementAt(rng.Next(spots.Count));
        Place(zone, "Merchant", x, y, rng);
    }

    // 每一間屋子的格子（連牆和門），照門的位置排；elders 是要不要算村長家
    public static List<HashSet<(int x, int y)>> Rooms(Zone zone, bool elders)
    {
        var chest = zone.AllObjects().FirstOrDefault(o => o.Blueprint == "Chest");
        return zone.AllObjects().Where(o => o.HasPart<Door>() && zone.ObjectsAt(o.X, o.Y).Any(f => f.Blueprint == "WoodFloor")).OrderBy(o => o.X).ThenBy(o => o.Y)
            .Select(d => Room(zone, d.X, d.Y)).Where(r => elders || chest == null || !r.Contains((chest.X, chest.Y))).ToList();
    }

    // 屋裡的空格，靠牆的先、其他的後，門口那一格留著走路。PickSpot 拿走一格：靠牆的用完才拿其他的
    public static (List<(int x, int y)> Walls, List<(int x, int y)> Others) FreeSpots(Zone zone, HashSet<(int x, int y)> room)
    {
        bool Near(int x, int y, Func<GameObject, bool> what) => new[] { (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) }.Any(p => zone.ObjectsAt(p.Item1, p.Item2).Any(what));
        var free = room.Where(p => zone.ObjectsAt(p.x, p.y).Count == 1 && !Near(p.x, p.y, o => o.HasPart<Door>())).OrderBy(p => p).ToLookup(p => Near(p.x, p.y, o => o.HasTag("Wall")));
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

    // 貼著牆外面、什麼都沒有的格子
    public static List<(int x, int y)> OutsideWalls(Zone zone, HashSet<(int x, int y)> room) =>
        room.SelectMany(p => GameState.Neighbors(p.x, p.y)).Distinct().Where(p => !room.Contains(p) && zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor"))).OrderBy(p => p).ToList();

    // 開局村的商人固定賣一把鎬（Qud 只有 MafeoWares 那一位商人賣；放在開局村是自訂）。now 是現在就擺一把，不然等下次補貨
    public static void SellPickaxe(Zone zone, bool now)
    {
        if (zone.Creatures.FirstOrDefault(o => o.Blueprint == "Merchant") is not { } merchant) return;
        merchant.GetPart<Restocker>()!.Always = "Pickaxe";
        if (!now) return;
        var pick = GameObjectFactory.Create("Pickaxe");
        pick.Tags[Restocker.StockTag] = "1";
        merchant.GetPart<Inventory>()!.Add(pick);
    }

    // 火把架：每間屋子門外兩格內 1～2 盞、屋內角落 1～2 盞（Qud 的 PopulationTables：Torchpost，OutsideDoor:2 與 InsideCorner；
    // 每間都放是自訂）。只看已經在區裡的門和地板，舊存檔補燈也用這個
    public static void AddLamps(Zone zone, Random rng)
    {
        bool Floor(int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).Any(o => o.Blueprint == "WoodFloor");
        bool Wall(int x, int y) => zone.ObjectsAt(x, y).Any(o => o.HasTag("Wall"));
        bool Free(int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).All(o => o.HasTag("Floor") || o.IsCreature);
        foreach (var door in zone.AllObjects().Where(o => o.HasPart<Door>() && Floor(o.X, o.Y)).ToList())
        {
            var room = Room(zone, door.X, door.Y);
            // 門的哪一邊是外面：另一邊是屋裡的地板
            var out1 = Floor(door.X, door.Y + 1) ? -1 : 1;
            var outside = (from dx in new[] { -2, -1, 1, 2 } where Free(door.X + dx, door.Y + out1) && !Floor(door.X + dx, door.Y + out1) select (door.X + dx, door.Y + out1)).ToList();
            var corners = room.Where(p => Free(p.x, p.y) && (Wall(p.x - 1, p.y) || Wall(p.x + 1, p.y)) && (Wall(p.x, p.y - 1) || Wall(p.x, p.y + 1))).OrderBy(p => p).ToList();
            foreach (var spots in new[] { outside, corners })
                for (var left = rng.Next(1, 3); left > 0 && spots.Count > 0; left--)
                {
                    var i = rng.Next(spots.Count);
                    Put(zone, "TorchSconce", spots[i].Item1, spots[i].Item2, rng);
                    spots.RemoveAt(i);
                }
        }
    }

    // 決定每個人是兩國裡哪一國的人用的 salt（中立地帶的村子）
    public const int SideSalt = 40;

    // 還沒有種族的村民、村長、商人各是哪一族，照所在國家的比例。整個村子都放好了才套，用自己的亂數，房子、位置、物品不受影響。
    // other 是中立地帶的另一國：每個人先一半一半決定是哪一國的人，再照那一國的比例；sideRng 只用來決定是哪一國
    public static void AssignRaces(Zone zone, Nation nation, Random rng, Nation? other = null, Random? sideRng = null)
    {
        foreach (var o in zone.AllObjects().Where(o => o.HasPart<Talker>() && !o.HasPart<Species>()).ToList())
        {
            var home = other != null && sideRng!.Next(2) == 0 ? other : nation;
            var (one, two) = home.PickParents(rng);
            Species.Apply(o, one, two);
        }
    }

    // 椅子用的 salt，跟商人一樣不動村子生成的亂數
    public const int ChairSalt = 10;

    // 椅子：每間屋子裡 0～1 張（Qud 的 PopulationTables：Villages_BuildingContents_Dwelling_House 的 *Seating，Hint 是 Inside）。
    // 只看已經在區裡的門和地板，舊存檔補椅子也用這個
    public static void AddChairs(Zone zone, Random rng)
    {
        bool Floor(int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).Any(o => o.Blueprint == "WoodFloor");
        foreach (var door in zone.AllObjects().Where(o => o.HasPart<Door>() && Floor(o.X, o.Y)).ToList())
        {
            if (rng.Next(2) == 0) continue;
            var spots = Room(zone, door.X, door.Y).Where(p => zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor") || o.IsCreature)).OrderBy(p => p).ToList();
            if (spots.Count == 0) continue;
            var (x, y) = spots[rng.Next(spots.Count)];
            Put(zone, "Chair", x, y, rng);
        }
    }

    // 書用的 salt，跟商人一樣不動村子生成的亂數
    public const int BookSalt = 39;

    // 替人抄書的村子：每間屋子裡各一本舊書
    public static void AddBooks(Zone zone, Random rng)
    {
        bool Floor(int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).Any(o => o.Blueprint == "WoodFloor");
        foreach (var door in zone.AllObjects().Where(o => o.HasPart<Door>() && Floor(o.X, o.Y)).ToList())
        {
            var spots = Room(zone, door.X, door.Y).Where(p => zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor") || o.IsCreature)).OrderBy(p => p).ToList();
            if (spots.Count == 0) continue;
            var (x, y) = spots[rng.Next(spots.Count)];
            Put(zone, "OldBook", x, y, rng);
        }
    }

    // 碎石用的 salt，跟商人一樣不動村子生成的亂數
    public const int BurntSalt = 42;

    // 燒掉過、後來重蓋的村子：屋外的空地上零星有碎石堆，機會跟廢墟地上的一樣（RuinDamage 的十二分之一）
    public static void AddRubble(Zone zone, Random rng)
    {
        for (var x = Left; x <= Right; x++)
            for (var y = Top; y <= Bottom; y++)
            {
                var here = zone.ObjectsAt(x, y).ToList();
                if (here.Any(o => !o.HasTag("Floor") || o.Blueprint == "WoodFloor") || rng.Next(12) != 0) continue;
                foreach (var old in here) zone.Remove(old);
                zone.Add(GameObjectFactory.Create(RuinBuilder.Rubble, rng), x, y);
            }
    }

    // 從 (x, y) 只走木地板走得到的格子，就是那一間屋子（牆和門底下也鋪了地板）
    private static HashSet<(int x, int y)> Room(Zone zone, int x, int y)
    {
        var seen = new HashSet<(int x, int y)> { (x, y) };
        var queue = new Queue<(int x, int y)>(seen);
        while (queue.TryDequeue(out var at))
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var next = (x: at.x + dx, y: at.y + dy);
                if (Zone.Inside(next.x, next.y) && !seen.Contains(next) && zone.ObjectsAt(next.x, next.y).Any(o => o.Blueprint == "WoodFloor"))
                {
                    seen.Add(next);
                    queue.Enqueue(next);
                }
            }
        return seen;
    }

    // 圓屋照 Qud 的 FabricateHut：四個角空著，斜角各往裡補一格牆
    private static void House(Zone zone, int x0, int y0, int w, int h, bool doorAtBottom, bool round, Random rng)
    {
        int x1 = x0 + w - 1, y1 = y0 + h - 1, doorX = x0 + w / 2, doorY = doorAtBottom ? y1 : y0;
        bool Corner(int x, int y) => (x == x0 || x == x1) && (y == y0 || y == y1);
        bool Edge(int x, int y)
        {
            if (x < x0 || x > x1 || y < y0 || y > y1 || (round && Corner(x, y))) return false;
            return x == x0 || x == x1 || y == y0 || y == y1 || (round && (x == x0 + 1 || x == x1 - 1) && (y == y0 + 1 || y == y1 - 1));
        }
        for (var x = x0; x <= x1; x++)
            for (var y = y0; y <= y1; y++)
            {
                if (round && Corner(x, y)) continue;
                foreach (var old in zone.ObjectsAt(x, y).ToList()) zone.Remove(old);
                zone.Add(GameObjectFactory.Create("WoodFloor", rng), x, y);
                if (x == doorX && y == doorY) { zone.Add(GameObjectFactory.Create("Door", rng), x, y); continue; }
                if (!Edge(x, y)) continue;
                var wall = GameObjectFactory.Create("HouseWall", rng);
                // 接到哪幾邊的牆就畫哪一種
                wall.GetPart<Render>()!.RenderString = (Edge(x, y - 1), Edge(x, y + 1), Edge(x - 1, y), Edge(x + 1, y)) switch
                {
                    (false, true, false, true) => "╔",
                    (false, true, true, false) => "╗",
                    (true, false, false, true) => "╚",
                    (true, false, true, false) => "╝",
                    (true, true, _, _) => "║",
                    _ => "═",
                };
                wall.GetPart<Physics>()!.Owner = Factions.OfVillage(zone.WX, zone.WY);
                zone.Add(wall, x, y);
            }
    }

    // 屋裡的東西都是這個村子那一派的，連裡面裝的一起；牆也是，挖了算動別人的東西
    internal static void Put(Zone zone, string blueprint, int x, int y, Random rng)
    {
        var o = GameObjectFactory.Create(blueprint, rng, zone.Tier);
        foreach (var owned in (o.GetPart<Inventory>()?.Objects ?? new()).Append(o)) owned.GetPart<Physics>()!.Owner = Factions.OfVillage(zone.WX, zone.WY);
        zone.Add(o, x, y);
    }

    // 生物放在指定的格子，進不去就放旁邊；tier 是身上的貨照第幾階
    internal static GameObject Place(Zone zone, string blueprint, int x, int y, Random rng, int tier = 1)
    {
        var c = GameObjectFactory.Create(blueprint, rng, tier);
        // 村民、村長、商人是這個村子的人
        if (c.HasPart<Talker>()) c.GetPart<Brain>()!.Faction = Factions.OfVillage(zone.WX, zone.WY);
        for (var r = 0; r < 5; r++)
            for (var dx = -r; dx <= r; dx++)
                for (var dy = -r; dy <= r; dy++)
                    if (zone.CanEnter(c, x + dx, y + dy))
                    {
                        zone.Add(c, x + dx, y + dy);
                        c.GetStat(Stats.Energy)!.BaseValue = rng.Next(1000);
                        return c;
                    }
        return c;
    }
}
