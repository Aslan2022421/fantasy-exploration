using GoRogue.FOV;
using SadRogue.Primitives;
using SadRogue.Primitives.GridViews;

namespace FantasyExploration.Engine;

// 視野：用 GoRogue 的遞迴陰影投射。範圍是圓的；擋視線的那一格本身看得到。
// 同一格、同一個範圍，在那一區擋視線的東西沒變之前結果都一樣，記在 Zone.Sights，每回合、每隻生物都要問，不重算
public static class Fov
{
    public static bool[,] Compute(Zone zone, int cx, int cy, int radius)
    {
        if (zone.Sights.TryGetValue((cx, cy, radius), out var known)) return (bool[,])known.Clone();
        var clear = new LambdaGridView<bool>(Zone.Width, Zone.Height, p => !zone.BlocksSight(p.X, p.Y));
        var fov = new RecursiveShadowcastingBooleanBasedFOV(clear);
        fov.Calculate(cx, cy, radius, Distance.Euclidean);
        var visible = new bool[Zone.Width, Zone.Height];
        foreach (var p in fov.CurrentFOV) visible[p.X, p.Y] = true;
        if (zone.Sights.Count >= 512) zone.Sights.Clear();
        zone.Sights[(cx, cy, radius)] = visible;
        return (bool[,])visible.Clone();
    }
}
