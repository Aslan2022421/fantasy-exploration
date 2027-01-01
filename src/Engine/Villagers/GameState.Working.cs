namespace FantasyExploration.Engine;

// 村民白天去工作（WorkHouses 的房子）：閒下來本來要隨便走走的那一次，改去沒有人用的工作的地方，站在旁邊做，做好的歸自己，可以跟他買。
// 要用掉材料的（磨坊、釀酒工坊）在 GameState.Processing。
// 做多久沒有另外訂：跟在酒館坐著一樣，又想走走時才離開
public sealed partial class GameState
{
    private const string ToWork = "Work";

    // 閒下來要走走的那一次：工作與喝酒先問哪一個各半，都沒得去才是 false
    internal bool GoSomewhere(GameObject c, Brain brain) =>
        rng.Next(2) == 0 ? GoWorking(c, brain) || GoDrinking(c, brain) : GoDrinking(c, brain) || GoWorking(c, brain);

    internal bool GoWorking(GameObject c, Brain brain)
    {
        if (c.BlueprintTag("Shopper") == null || c.IsTrader || c.HasTag("Notable") || !Now.IsDay || c.HasEffect<SittingEffect>() || c.Zone is not { } zone) return false;
        if (GoDeliver(c, brain)) return true;
        var now = (int)Actions.Turns;
        var places = zone.AllObjects().Where(o => o.GetPart<Workplace>() is { } w && !o.IsBroken && o.Owner == brain.Faction && now - w.LastIdleUsed >= IdleReuse && CanWorkAt(c, w)).ToArray();
        rng.Shuffle(places);
        foreach (var place in places)
        {
            if (GoFetch(c, brain, place.GetPart<Workplace>()!)) return true;
            var spots = Neighbors(place.X, place.Y).Where(p => zone.CanEnter(c, p.x, p.y) && !zone.ObjectsAt(p.x, p.y).Any(o => o.HasPart<Door>())).ToList();
            if (spots.Count == 0) continue;
            place.GetPart<Workplace>()!.IdleUsed(now);
            var (x, y) = spots[rng.Next(spots.Count)];
            Begin(c, brain, ToWork, x, y);
            return true;
        }
        return false;
    }

    // 到了：開始做，做出一份帶在身上，最多留幾份跟採田的農夫一樣
    private void WorkBeside(GameObject c)
    {
        var place = Neighbors(c.X, c.Y).SelectMany(p => c.Zone!.ObjectsAt(p.x, p.y)).FirstOrDefault(o => o.HasPart<Workplace>() && !o.IsBroken);
        if (place?.GetPart<Workplace>() is not { } work) return;
        if (c.GetEffect<WorkingEffect>() is { } before) c.RemoveEffect(before);
        c.ApplyEffect(new WorkingEffect { Does = work.Does, AtX = c.X, AtY = c.Y });
        Produce(c, work);
    }
}
