namespace FantasyExploration.Engine;

// 蛛網（G6）：生物走進有網的格子就黏住 12 回合、掙脫難度 15；蜘蛛（標籤 WebWalker）不會黏住
public sealed partial class GameState
{
    internal void SteppedOnWeb(GameObject o)
    {
        if (o.IsDead || o.Zone is not { IsWorldMap: false } zone || o.HasTag("WebWalker")) return;
        if (zone.ObjectsAt(o.X, o.Y).FirstOrDefault(x => x.HasPart<Web>()) is not { } web) return;
        o.ApplyEffect(new StuckEffect { Duration = Web.StuckTurns, SaveTarget = Web.SaveTarget, HeldBy = web.EnsureId() });
    }
}
