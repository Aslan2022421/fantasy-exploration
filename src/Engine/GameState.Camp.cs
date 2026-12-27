namespace FantasyExploration.Engine;

public sealed partial class GameState
{
    // Qud 的 Survival_Camp：身邊的空地，避開水池與敵人，不消耗材料和時間。
    public bool CanCampAt(int x, int y) => Zone.Inside(x, y) && Visible[x, y]
        && Math.Max(Math.Abs(Player.X - x), Math.Abs(Player.Y - y)) == 1
        && Zone.CanEnter(Player, x, y)
        && !Zone.ObjectsAt(x, y).Any(o => o.IsWater || o.GetPart<LiquidVolume>() is { IsPool: true }
            || o.GetPart<Render>() is { RenderLayer: > 0 })
        && !ThreatNear;

    public bool MakeCamp(int x, int y)
    {
        if (!CanCampAt(x, y)) return false;
        Zone.Add(GameObjectFactory.Create("Campfire"), x, y);
        UpdateFov();
        return true;
    }
}
