using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 村莊的洞口：每座村莊在村外相鄰的一區往下的樓梯；撞到據點、遺跡、別的村莊或走不到邊緣的有幾座
internal static class VillageReport
{
    public static void Print(ZoneManager zm)
    {
        int missing = 0, clash = 0, unreachable = 0;
        foreach (var (vx, vy) in zm.Villages)
        {
            if (zm.VillageCave(vx, vy) is not { } cave) { missing++; continue; }
            if (zm.IsVillage(cave.x, cave.y) || zm.Lairs.At(cave.x, cave.y) != null || zm.Ruins.At(cave.x, cave.y) != null) clash++;
            var zone = zm.GetZone(cave.x, cave.y, Zone.SurfaceZ);
            var stairs = zone.AllObjects().FirstOrDefault(o => o.HasPart<StairsDown>());
            if (stairs == null) { unreachable++; continue; }
            var reach = ZoneBuilder.Reachable(zone, stairs.X, stairs.Y);
            var edge = Enumerable.Range(0, Zone.Width).Any(x => reach[x, 0] || reach[x, Zone.Height - 1])
                || Enumerable.Range(0, Zone.Height).Any(y => reach[0, y] || reach[Zone.Width - 1, y]);
            if (!edge) unreachable++;
        }
        Console.WriteLine($"村莊：{zm.Villages.Count} 座，沒有洞口區 {missing}、洞口區撞到據點或遺跡或別的村莊 {clash}、洞口走不到邊緣 {unreachable}");
    }
}
