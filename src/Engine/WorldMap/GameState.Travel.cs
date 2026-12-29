namespace FantasyExploration.Engine;

// 走一趟要多久
public sealed partial class GameState
{
    // 在世界地圖上走到那一區大約幾回合：直直走，經過的每一格照地形算，迅捷 100（同 WorldStep）；中間隔著深海就算繞過去最省的走法
    public int TravelTurns(int wx, int wy) => TravelTurns((Zone.WX, Zone.WY), (wx, wy));

    public int TravelTurns((int x, int y) from, (int x, int y) to)
    {
        const int size = ZoneManager.ZonesPerCell;
        var (x0, y0, dx, dy) = (from.x / size, from.y / size, to.x / size - from.x / size, to.y / size - from.y / size);
        var steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
        var straight = Enumerable.Range(1, steps).Select(i => (x: x0 + (int)Math.Round(dx * i / (double)steps), y: y0 + (int)Math.Round(dy * i / (double)steps))).ToList();
        bool Deep((int x, int y) p) => World.TerrainAt(p.x * size, p.y * size) == TerrainFeatures.DeepSea;
        int Turns((int x, int y) p) => 300 * GameObjectFactory.Template(World.TerrainAt(p.x * size, p.y * size))!.GetPart<TerrainTravel>()!.Segments / 1000;
        return straight.Any(Deep) && Around() is { } way ? way : straight.Sum(Turns);

        int? Around()
        {
            var (seen, queue, goal) = (new HashSet<(int x, int y)>(), new PriorityQueue<(int x, int y), int>(), (x0 + dx, y0 + dy));
            queue.Enqueue((x0, y0), 0);
            while (queue.TryDequeue(out var at, out var spent))
            {
                if (at == goal) return spent;
                if (!seen.Add(at)) continue;
                foreach (var n in Neighbors(at.x, at.y))
                    if (!seen.Contains(n) && !Deep(n)) queue.Enqueue(n, spent + Turns(n));
            }
            return null;
        }
    }
}
