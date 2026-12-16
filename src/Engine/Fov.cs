namespace FantasyExploration.Engine;

// 視野：從中心往半徑內每個邊緣格拉直線，碰到擋視線的格子就停（那一格本身看得到）
public static class Fov
{
    public static bool[,] Compute(Zone zone, int cx, int cy, int radius)
    {
        var visible = new bool[Zone.Width, Zone.Height];
        visible[cx, cy] = true;
        for (var i = -radius; i <= radius; i++)
        {
            Cast(zone, visible, cx, cy, cx + i, cy - radius, radius);
            Cast(zone, visible, cx, cy, cx + i, cy + radius, radius);
            Cast(zone, visible, cx, cy, cx - radius, cy + i, radius);
            Cast(zone, visible, cx, cy, cx + radius, cy + i, radius);
        }
        return visible;
    }

    private static void Cast(Zone zone, bool[,] visible, int x0, int y0, int x1, int y1, int radius)
    {
        int dx = Math.Abs(x1 - x0), dy = Math.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
        int err = dx - dy, x = x0, y = y0;
        while (x != x1 || y != y1)
        {
            var e2 = 2 * err;
            if (e2 > -dy) { err -= dy; x += sx; }
            if (e2 < dx) { err += dx; y += sy; }
            if (!Zone.Inside(x, y)) return;
            if ((x - x0) * (x - x0) + (y - y0) * (y - y0) > radius * radius) return;
            visible[x, y] = true;
            if (zone.BlocksSight(x, y)) return;
        }
    }
}
