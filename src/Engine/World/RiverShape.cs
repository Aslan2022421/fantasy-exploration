namespace FantasyExploration.Engine;

// 河流的一區：河照世界地圖上的方向流過去，中間深、兩邊淺；隔壁也是水的那一邊，河口在邊界上同一個位置，走過去接得起來
public static class RiverShape
{
    // 半寬（直的算一格，橫的算兩格）：多寬有水、多寬是深水。自訂
    private const double Width = 4.2, DeepWidth = 2.2;

    public static void Carve(ZoneManager zm, int wx, int wy, string?[,] solid, bool[,] wet, Random rng)
    {
        var center = (x: rng.Next(28, 52), y: rng.Next(9, 16));
        // 河口的位置由兩區之間的邊界決定，兩邊算出來一樣
        int MouthX(int y) => new Random(zm.ZoneSeed(wx, y, Zone.SurfaceZ, 11)).Next(20, 60);
        int MouthY(int x) => new Random(zm.ZoneSeed(x, wy, Zone.SurfaceZ, 12)).Next(7, 18);
        var mouths = new List<(int x, int y)>();
        if (Flows(zm, wx, wy, -1, 0)) mouths.Add((0, MouthY(wx)));
        if (Flows(zm, wx, wy, 1, 0)) mouths.Add((Zone.Width - 1, MouthY(wx + 1)));
        if (Flows(zm, wx, wy, 0, -1)) mouths.Add((MouthX(wy), 0));
        if (Flows(zm, wx, wy, 0, 1)) mouths.Add((MouthX(wy + 1), Zone.Height - 1));
        var noise = new Noise(rng.Next());
        foreach (var (mx, my) in mouths)
            for (var step = 0; step <= 80; step++)
            {
                // 兩頭固定，中間左右擺
                var t = step / 80.0;
                var sway = Math.Sin(Math.PI * t) * noise.At(t * 2, mx + my * 0.1);
                Stamp(center.x + (mx - center.x) * t + sway * 8, center.y + (my - center.y) * t + sway * 4, solid, wet);
            }
    }

    private static void Stamp(double cx, double cy, string?[,] solid, bool[,] wet)
    {
        for (var x = (int)(cx - 2 * Width); x <= cx + 2 * Width; x++)
            for (var y = (int)(cy - Width); y <= cy + Width; y++)
            {
                if (!Zone.Inside(x, y)) continue;
                double dx = (x - cx) / 2, dy = y - cy, d = Math.Sqrt(dx * dx + dy * dy);
                if (d <= Width) wet[x, y] = true;
                if (d <= DeepWidth && SurfaceShapes.IsInner(x, y)) solid[x, y] = SurfaceShapes.Deep;
            }
    }

    // 河有沒有從 (wx, wy) 那一區往 (dx, dy) 流：隔壁也是水，而且這一格地形的河就是那個方向（世界地圖上那兩邊有水）
    internal static bool Flows(ZoneManager zm, int wx, int wy, int dx, int dy)
    {
        const int size = ZoneManager.ZonesPerCell;
        bool Wet(int cx, int cy) => Zone.Inside(cx, cy)
            && zm.TerrainAt(cx * size, cy * size) is TerrainFeatures.River or TerrainFeatures.Lake or TerrainFeatures.Reef;
        int cx = wx / size, cy = wy / size;
        // 世界的盡頭：另一邊有水就流出去
        if (!ZoneManager.Exists(wx + dx, wy + dy, Zone.SurfaceZ)) return Wet(cx - dx, cy - dy);
        int nx = (wx + dx) / size, ny = (wy + dy) / size;
        return (nx, ny) != (cx, cy) ? Wet(nx, ny) : Wet(cx + dx, cy + dy) || Wet(cx - dx, cy - dy);
    }
}
