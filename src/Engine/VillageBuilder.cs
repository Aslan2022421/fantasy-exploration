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

    // 村子的範圍，生成草原時這裡不長樹
    public static bool Covers(int x, int y) => x >= Left && x <= Right && y >= Top && y <= Bottom;

    // merchantRng 不是 null 時再放一位商人（V2）
    public static void Build(Zone zone, int stairsX, int stairsY, Random rng, Random? merchantRng = null)
    {
        var houses = new List<(int x, int y, int w, int h)>();
        foreach (var upper in new[] { true, false })
            foreach (var column in Columns)
            {
                int w = rng.Next(8, 12), h = rng.Next(5, 8);
                int x = column + rng.Next(0, 3), y = upper ? 9 - h : 15;
                if (stairsX >= x - 1 && stairsX <= x + w && stairsY >= y - 1 && stairsY <= y + h) continue;
                House(zone, x, y, w, h, doorAtBottom: upper, rng);
                houses.Add((x, y, w, h));
            }

        for (var i = 0; i < houses.Count; i++)
        {
            var (x, y, w, h) = houses[i];
            // 村長和一半的人在自家門口的街上，一進村就看得到；其他人在屋裡
            var outside = i % 2 == 0;
            var homeY = outside ? (y < 12 ? y + h + 1 : y - 2) : y + h / 2;
            Place(zone, i == 0 ? "VillageElder" : "Villager", x + w / 2 + (outside ? 2 : 0), homeY, rng);
            Put(zone, "Bed", x + 1, y + 1, rng);
            Put(zone, "Table", x + w - 2, y + 1, rng);
        }
        var (cx, cy, cw, ch) = houses[0];
        Put(zone, "Chest", cx + cw - 2, cy + ch - 2, rng);
        for (var i = 0; i < 3; i++) Place(zone, "Goat", rng.Next(Left, Right), rng.Next(11, 14), rng);
        if (merchantRng != null) AddMerchant(zone, merchantRng);
    }

    // 商人站在一間不是村長家的屋子門口外面（V2），讓開門的正前方：自動走路把有人的格子當成走不過去，站在正前方會把屋子堵住。
    // 用門和箱子認房子：有箱子的那一間是村長家。
    // 舊存檔補商人時也用這個，所以只看已經在區裡的門、地板和箱子
    public static void AddMerchant(Zone zone, Random rng)
    {
        var chest = zone.AllObjects().FirstOrDefault(o => o.Blueprint == "Chest");
        var doors = zone.AllObjects().Where(o => o.HasPart<Door>()).OrderBy(o => o.X).ThenBy(o => o.Y).ToList();
        var spots = new List<(int x, int y)>();
        foreach (var door in doors)
        {
            bool Floor(int x, int y) => zone.ObjectsAt(x, y).Any(o => o.Blueprint == "WoodFloor");
            // 門在屋子的上邊或下邊：哪邊有地板就是屋內，另一邊是門外
            (int x, int y) inside, outside;
            if (zone.ObjectsAt(door.X, door.Y - 1).Any() && Floor(door.X, door.Y - 1)) (inside, outside) = ((door.X, door.Y - 1), (door.X, door.Y + 1));
            else if (Floor(door.X, door.Y + 1)) (inside, outside) = ((door.X, door.Y + 1), (door.X, door.Y - 1));
            else continue;
            if (chest != null && SameRoom(zone, inside, (chest.X, chest.Y))) continue;
            if (Zone.Inside(outside.x + 1, outside.y)) spots.Add((outside.x + 1, outside.y));
        }
        if (spots.Count == 0) return;
        var (x, y) = spots[rng.Next(spots.Count)];
        Place(zone, "Merchant", x, y, rng);
    }

    // 兩格是不是同一間屋子：只走木地板走得到就是
    private static bool SameRoom(Zone zone, (int x, int y) from, (int x, int y) to)
    {
        var seen = new HashSet<(int x, int y)> { from };
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                var next = (x + dx, y + dy);
                if (!Zone.Inside(next.Item1, next.Item2) || !seen.Add(next)) continue;
                if (!zone.ObjectsAt(next.Item1, next.Item2).Any(o => o.Blueprint == "WoodFloor")) continue;
                if (next == to) return true;
                queue.Enqueue(next);
            }
        }
        return false;
    }

    private static void House(Zone zone, int x0, int y0, int w, int h, bool doorAtBottom, Random rng)
    {
        int x1 = x0 + w - 1, y1 = y0 + h - 1, doorX = x0 + w / 2, doorY = doorAtBottom ? y1 : y0;
        for (var x = x0; x <= x1; x++)
            for (var y = y0; y <= y1; y++)
            {
                foreach (var old in zone.ObjectsAt(x, y).ToList()) zone.Remove(old);
                bool side = x == x0 || x == x1, end = y == y0 || y == y1;
                zone.Add(GameObjectFactory.Create("WoodFloor", rng), x, y);
                if (x == doorX && y == doorY) { zone.Add(GameObjectFactory.Create("Door", rng), x, y); continue; }
                if (!side && !end) continue;
                var wall = GameObjectFactory.Create("HouseWall", rng);
                wall.GetPart<Render>()!.RenderString = side && end
                    ? (x == x0 ? (y == y0 ? "╔" : "╚") : y == y0 ? "╗" : "╝")
                    : end ? "═" : "║";
                zone.Add(wall, x, y);
            }
    }

    // 屋裡的東西都是村民的，連裡面裝的一起
    private static void Put(Zone zone, string blueprint, int x, int y, Random rng)
    {
        var o = GameObjectFactory.Create(blueprint, rng, zone.Tier);
        foreach (var owned in (o.GetPart<Inventory>()?.Objects ?? new()).Append(o)) owned.GetPart<Physics>()!.Owner = "村民";
        zone.Add(o, x, y);
    }

    // 生物放在指定的格子，進不去就放旁邊
    private static void Place(Zone zone, string blueprint, int x, int y, Random rng)
    {
        var c = GameObjectFactory.Create(blueprint, rng);
        for (var r = 0; r < 5; r++)
            for (var dx = -r; dx <= r; dx++)
                for (var dy = -r; dy <= r; dy++)
                    if (zone.CanEnter(c, x + dx, y + dy))
                    {
                        zone.Add(c, x + dx, y + dy);
                        c.GetStat(Stats.Energy)!.BaseValue = rng.Next(1000);
                        return;
                    }
    }
}
