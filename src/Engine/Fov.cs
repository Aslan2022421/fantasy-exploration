using GoRogue.FOV;
using SadRogue.Primitives;
using SadRogue.Primitives.GridViews;

namespace FantasyExploration.Engine;

// 視野：用 GoRogue 的遞迴陰影投射。範圍是圓的；擋視線的那一格本身看得到
public static class Fov
{
    public static bool[,] Compute(Zone zone, int cx, int cy, int radius)
    {
        var clear = new LambdaGridView<bool>(Zone.Width, Zone.Height, p => !zone.BlocksSight(p.X, p.Y));
        var fov = new RecursiveShadowcastingBooleanBasedFOV(clear);
        fov.Calculate(cx, cy, radius, Distance.Euclidean);
        var visible = new bool[Zone.Width, Zone.Height];
        foreach (var p in fov.CurrentFOV) visible[p.X, p.Y] = true;
        return visible;
    }
}
