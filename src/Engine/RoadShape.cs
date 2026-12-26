namespace FantasyExploration.Engine;

// 有路的一區（照 Qud 的 RoadBuilder）：每一邊的路口在兩區之間的邊界上，兩邊算出來同一格；兩個路口直接相連，
// 三個以上都接到中間一點，只有一個就走到區裡面停下。遇水是橋，牆繞不過去才打通
public static class RoadShape
{
    public const string Road = "DirtRoad", Bridge = "Bridge";

    // 路口離角落至少幾格（IConnectionBuilder.Range）；通往樓梯的岔路有多少機率（RoadBuilder 的 ScoreInterestingFeatures）
    private const int Range = 5, SpurPercent = 30;

    // 走法的花費照 Qud：水 40、牆 1000、靠近邊緣 20；自訂：每格再隨機加 0～2，路才不會筆直
    private const int Water = 40, Wall = 1000, NearEdge = 20;

    // 花費寫這個的格子完全不走
    public const int Blocked = -1;

    // 清掉路旁一格的東西的機率（RoadBuilder）
    private const int ClearPercent = 95;

    private static Random Dice(ZoneManager zm, int wx, int wy) => new(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, 21));

    // 這一區的路口，以及那一頭的路多寬：兩區取寬的那一邊。世界的路之外，同一個聚落有建築的區之間也有路
    public static List<(int x, int y, bool wide)> Mouths(ZoneManager zm, int wx, int wy)
    {
        var sides = zm.Roads.At(wx, wy) | zm.StreetsAt(wx, wy);
        var mouths = new List<(int x, int y, bool wide)>();
        int MouthX(int y) => new Random(zm.ZoneSeed(wx, y, Zone.SurfaceZ, 22)).Next(Range, Zone.Width - Range);
        int MouthY(int x) => new Random(zm.ZoneSeed(x, wy, Zone.SurfaceZ, 23)).Next(Range, Zone.Height - Range);
        bool Wide(int dx, int dy) => zm.Roads.IsWide(wx, wy) || zm.Roads.IsWide(wx + dx, wy + dy);
        if (sides.HasFlag(Roads.Sides.North)) mouths.Add((MouthX(wy), 0, Wide(0, -1)));
        if (sides.HasFlag(Roads.Sides.South)) mouths.Add((MouthX(wy + 1), Zone.Height - 1, Wide(0, 1)));
        if (sides.HasFlag(Roads.Sides.West)) mouths.Add((0, MouthY(wx), Wide(-1, 0)));
        if (sides.HasFlag(Roads.Sides.East)) mouths.Add((Zone.Width - 1, MouthY(wx + 1), Wide(1, 0)));
        return mouths;
    }

    // 野外：把路經過的地方清出來，回傳哪幾格是路（有水的那幾格是橋）；沒有路是 null
    public static bool[,]? Carve(ZoneManager zm, int wx, int wy, string land, string?[,] solid, bool[,] wet, (int x, int y)? stairs)
    {
        var mouths = Mouths(zm, wx, wy);
        if (mouths.Count == 0) return null;
        var rng = Dice(zm, wx, wy);
        var road = new bool[Zone.Width, Zone.Height];
        var rock = Terrains.Tag(land, "Rock");
        int Cost(int x, int y) => wet[x, y] ? Water : solid[x, y] != null && solid[x, y] == rock ? Wall : 0;
        void Put(int x, int y, bool center)
        {
            // 橋只有路中間那一格寬
            if (!center && wet[x, y]) return;
            road[x, y] = true;
            if (center || rng.Next(100) < ClearPercent) solid[x, y] = null;
            else if (solid[x, y] != null) road[x, y] = false;
        }

        var wide = zm.Roads.IsWide(wx, wy);
        var middle = mouths.Count == 1 && stairs is { } s ? s : (x: rng.Next(5, 76), y: rng.Next(5, 16));
        if (mouths.Count == 2) Draw(mouths[0], mouths[1], Cost, Put, rng);
        else foreach (var mouth in mouths) Draw((middle.x, middle.y, wide), mouth, Cost, Put, rng);
        if (mouths.Count > 1 && stairs is { } down && rng.Next(100) < SpurPercent)
            foreach (var (x, y) in Route((mouths[0].x, mouths[0].y), down, Cost, rng)) Put(x, y, true);
        return road;
    }

    // 村莊：每個路口都通到廣場。屋子、井、火把架這些東西一律繞開，只清掉樹
    public static void IntoVillage(ZoneManager zm, Zone zone, (int x, int y) square)
    {
        var mouths = Mouths(zm, zone.WX, zone.WY);
        if (mouths.Count == 0) return;
        var rng = Dice(zm, zone.WX, zone.WY);
        bool Free(int x, int y) => zone.ObjectsAt(x, y).All(o => o.IsCreature || o.HasTag("Tree") || (o.HasTag("Floor") && o.Blueprint != "WoodFloor"));
        void Put(int x, int y, bool center)
        {
            if (!Free(x, y) || (!center && zone.ObjectsAt(x, y).Any(o => o.HasTag("Tree")))) return;
            foreach (var old in zone.ObjectsAt(x, y).Where(o => !o.IsCreature).ToList()) zone.Remove(old);
            zone.Add(GameObjectFactory.Create(Road, rng), x, y);
        }

        var street = GameState.Around(square.x, square.y).First(p => Free(p.x, p.y));
        foreach (var mouth in mouths)
            Draw((street.x, street.y, zm.Roads.IsWide(zone.WX, zone.WY)), mouth, (x, y) => Free(x, y) ? 0 : Blocked, Put, rng);
    }

    // 從一頭畫到另一頭，粗細從這一頭的慢慢變成那一頭的：寬的是 3×3 格的筆，窄的是 2×2 格（路中間、北、東、東北）
    internal static void Draw((int x, int y, bool wide) from, (int x, int y, bool wide) to, Func<int, int, int> cost, Action<int, int, bool> put, Random rng)
    {
        var path = Route((from.x, from.y), (to.x, to.y), cost, rng);
        for (var i = 0; i < path.Count; i++)
        {
            var (x, y) = path[i];
            var wide = (i * 2 < path.Count ? from : to).wide;
            for (var dx = wide ? -1 : 0; dx <= 1; dx++)
                for (var dy = -1; dy <= (wide ? 1 : 0); dy++)
                    if ((dx, dy) != (0, 0) && Zone.Inside(x + dx, y + dy)) put(x + dx, y + dy, false);
        }
        foreach (var (x, y) in path) put(x, y, true);
    }

    // 最省的走法，只走上下左右；走不到是空的
    public static List<(int x, int y)> Route((int x, int y) from, (int x, int y) to, Func<int, int, int> cost, Random rng)
    {
        var came = new Dictionary<(int x, int y), (int x, int y)>();
        var queue = new PriorityQueue<((int x, int y) At, (int x, int y) From), int>();
        var price = new int[Zone.Width, Zone.Height];
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                price[x, y] = cost(x, y) is var c && c == Blocked ? Blocked
                    : c + 1 + rng.Next(3) + (x <= 3 || y <= 3 || x >= Zone.Width - 3 || y >= Zone.Height - 3 ? NearEdge : 0);
        queue.Enqueue((from, from), 0);
        while (queue.TryDequeue(out var step, out var spent))
        {
            if (!came.TryAdd(step.At, step.From)) continue;
            if (step.At == to)
            {
                var path = new List<(int x, int y)> { to };
                while (path[^1] != from) path.Add(came[path[^1]]);
                path.Reverse();
                return path;
            }
            foreach (var (_, _, dx, dy) in Roads.Ways)
            {
                var n = (x: step.At.x + dx, y: step.At.y + dy);
                if (Zone.Inside(n.x, n.y) && price[n.x, n.y] != Blocked && !came.ContainsKey(n)) queue.Enqueue((n, step.At), spent + price[n.x, n.y]);
            }
        }
        return new();
    }
}
