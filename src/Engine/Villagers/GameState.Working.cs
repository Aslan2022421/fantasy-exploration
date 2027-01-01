namespace FantasyExploration.Engine;

// 村民白天去工作（WorkHouses 的房子）：閒下來時去沒有人用的工作的地方，站在旁邊做 3～5 小時，做好的歸自己，可以跟他買。
// 採礦村郊外的去挖礦（GameState.Miners）。
// 要用掉材料的（磨坊、釀酒工坊）在 GameState.Processing
public sealed partial class GameState
{
    private const string ToWork = "Work";

    // 白天閒下來：工作與喝酒先問哪一個各半，都沒得去才是 false
    internal bool GoSomewhere(GameObject c, Brain brain) =>
        rng.Next(2) == 0 ? GoWorking(c, brain) || GoDrinking(c, brain) : GoDrinking(c, brain) || GoWorking(c, brain);

    internal bool GoWorking(GameObject c, Brain brain)
    {
        if (!IsVillager(c) || !Now.IsDay || c.Zone is not { } zone) return false;
        if (GoDeliver(c, brain) || GoMining(c, brain)) return true;
        var now = (int)Actions.Turns;
        var places = zone.AllObjects().Where(o => o.GetPart<Workplace>() is { } w && !o.IsBroken && MayUse(brain, o, w) && now - w.LastIdleUsed >= IdleReuse).ToArray();
        rng.Shuffle(places);
        foreach (var place in places)
        {
            if (!CanWorkAt(c, place.GetPart<Workplace>()!) || WorkHouses.IsIdle(World, place)) continue;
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
    private void WorkBeside(GameObject c, Brain brain)
    {
        var place = Neighbors(c.X, c.Y).SelectMany(p => c.Zone!.ObjectsAt(p.x, p.y)).FirstOrDefault(o => o.HasPart<Workplace>() && !o.IsBroken);
        // 走到時天黑了、材料或空桶讓人先用掉了、熔爐停工了，就不做
        if (!Now.IsDay || place?.GetPart<Workplace>() is not { } work || WorkHouses.IsIdle(World, place) || !Produce(c, work)) return;
        if (c.GetEffect<WorkingEffect>() is { } before) c.RemoveEffect(before);
        c.ApplyEffect(new WorkingEffect { Does = work.Does, AtX = c.X, AtY = c.Y });
        brain.KeepBusy(BusyTill(WorkTurns, WorkSpread));
        // 做完以前不給別人
        work.IdleUsed(brain.BusyUntil);
    }
}
