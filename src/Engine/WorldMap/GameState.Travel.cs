namespace FantasyExploration.Engine;

// 走一趟要多久
public sealed partial class GameState
{
    // 在世界地圖上直直走到那一區大約幾回合：經過的每一格照地形算，迅捷 100（同 WorldStep）
    public int TravelTurns(int wx, int wy) => TravelTurns((Zone.WX, Zone.WY), (wx, wy));

    public int TravelTurns((int x, int y) from, (int x, int y) to)
    {
        const int size = ZoneManager.ZonesPerCell;
        var (x0, y0, dx, dy) = (from.x / size, from.y / size, to.x / size - from.x / size, to.y / size - from.y / size);
        var steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
        return Enumerable.Range(1, steps).Sum(i =>
        {
            var (x, y) = (x0 + (int)Math.Round(dx * i / (double)steps), y0 + (int)Math.Round(dy * i / (double)steps));
            return 300 * GameObjectFactory.Template(World.TerrainAt(x * size, y * size))!.GetPart<TerrainTravel>()!.Segments / 1000;
        });
    }
}
