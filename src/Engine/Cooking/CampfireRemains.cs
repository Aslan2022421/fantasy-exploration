namespace FantasyExploration.Engine;

// 熄掉的營火（照 Qud 的 CampfireRemains）：可以再點，不花時間；雨雪停之前點不著
public sealed class CampfireRemains : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Relight = "LightCampfire";

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(Relight, 'I', "點著") { Use = true, Default = 10 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != Relight || Parent.Zone is not { } zone) return true;
        if (e.Game.TooWetForFire(zone, Parent.X, Parent.Y)) return true;
        var (x, y) = (Parent.X, Parent.Y);
        zone.Remove(Parent);
        zone.Add(GameObjectFactory.Create("Campfire"), x, y);
        e.Game.UpdateFov();
        e.Game.Log.Add("你點燃了營火。");
        return true;
    }
}
