namespace FantasyExploration.Engine;

// 雞吃小甲蟲（G16）：雞沒事時看 8 格內有沒有小甲蟲，有就走過去啄掉；小甲蟲不是生物，不擋路、不會打人、不算敵人
public sealed partial class GameState
{
    private const int PeckSight = 8;

    private bool TryPeck(GameObject c)
    {
        if (c.GetPart<Pecker>() is null || c.Zone is not { } zone) return false;
        int Far(GameObject o) => Math.Max(Math.Abs(o.X - c.X), Math.Abs(o.Y - c.Y));
        var bug = zone.ObjectsAt(c.X, c.Y).FirstOrDefault(o => o.HasTag("Beetle"))
            ?? zone.AllObjects().Where(o => o.HasTag("Beetle") && Far(o) <= PeckSight).OrderBy(Far).FirstOrDefault();
        if (bug == null) return false;
        if (Far(bug) <= 1)
        {
            RemoveOne(bug);
            if (Visible[c.X, c.Y]) Log.Add($"{c.Name}低頭啄掉了小甲蟲。");
            return true;
        }
        return Pathfinder.To(zone, c, bug.X, bug.Y) is { } step && CreatureStep(c, zone, c.X + step.dx, c.Y + step.dy);
    }
}

// 會啄小甲蟲的（雞）
public sealed class Pecker : Part
{
}
