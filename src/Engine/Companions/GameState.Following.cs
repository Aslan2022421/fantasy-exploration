namespace FantasyExploration.Engine;

// 同伴自己的行動（照 Qud 的 Brain.GoToPartyLeader、Bored.TakeActionWithPartyLeader）：換區跟過來、奉命走路、打誰、跟在冒險者附近
public sealed partial class GameState
{
    // 奉命走路最多幾步（MoveTo 的 MaxTurns）；走不到時過幾回合再找路、再試附近的格子（NextLeaderPathFind、NextLeaderAltPathFind）
    private const int OrderedSteps = 100, PathAgain = 2, AltPathAgain = 10;

    // 換區時落在冒險者幾步以內（GetPassableConnectedAdjacentCellsFor）
    private const int JoinReach = 3;

    // 想跟過來：沒有留下、不在同一區、冒險者不在世界地圖上
    internal bool WantsToJoin(GameObject o) => !OnWorldMap && o.Zone != Zone && o.GetPart<Companion>() is { Staying: false };

    // 冒險者到了新的一區：同伴全部跟過來，各花一個動作
    internal void BringCompanions()
    {
        if (OnWorldMap || PlayerDead) return;
        foreach (var o in Companions.ToList())
            if (JoinPlayer(o)) o.GetStat(Stats.Energy)!.BaseValue -= ActionManager.ActionCost;
    }

    // 移到冒險者旁邊：3 步以內走得到的空格，離原本那一格加離冒險者最近的；一樣近隨機挑。沒有空格或動不了是 false
    internal bool JoinPlayer(GameObject o)
    {
        if (!WantsToJoin(o) || !o.IsMobile) return false;
        var steps = new Dictionary<(int x, int y), int> { [(Player.X, Player.Y)] = 0 };
        var queue = new Queue<(int x, int y)>(steps.Keys);
        var open = new List<(int x, int y)>();
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            if (steps[at] == JoinReach) continue;
            foreach (var next in Neighbors(at.x, at.y))
            {
                if (steps.ContainsKey(next) || !Zone.CanEnter(o, next.x, next.y) || Zone.PitAt(next.x, next.y) != null) continue;
                steps[next] = steps[at] + 1;
                queue.Enqueue(next);
                if (o.Swims || !Zone.IsDeep(next.x, next.y)) open.Add(next);
            }
        }
        if (open.Count == 0) return false;
        int From((int x, int y) p) => Math.Max(Math.Abs((o.Zone!.WX - Zone.WX) * Zone.Width + o.X - p.x), Math.Abs((o.Zone.WY - Zone.WY) * Zone.Height + o.Y - p.y));
        var best = open.GroupBy(p => From(p) + steps[p]).MinBy(g => g.Key)!.ToList();
        var (x, y) = best[rng.Next(best.Count)];
        var (brain, mate) = (o.GetPart<Brain>()!, o.GetPart<Companion>()!);
        Settle(brain);
        StopMoving(mate);
        (mate.Ordered, mate.NextPath, mate.NextAltPath) = (0, 0, 0);
        o.Zone!.Remove(o);
        ForgetPlaces(o);
        Zone.Add(o, x, y);
        return true;
    }

    // 奉命走到一格：走一步，途中不打；到了、沒路、走滿步數就結束。回傳這次行動是不是用在這裡
    internal bool MoveAsTold(GameObject o, Companion mate)
    {
        if (mate.MoveX < 0) return false;
        if ((o.X, o.Y) == (mate.MoveX, mate.MoveY) || mate.MoveSteps-- <= 0 || !StepTowardCell(o, mate.MoveX, mate.MoveY))
        {
            StopMoving(mate);
            return false;
        }
        return true;
    }

    // 同伴找目標：只防守的不找；先看冒險者的目標（看得到才打，睡著的敵人也打），再自己找
    internal GameObject? FindTargetFor(GameObject c)
    {
        if (c.GetPart<Companion>() is not { } mate) return FindTarget(c);
        if (mate.Defensive) return null;
        if (Target is { IsCreature: true, IsDead: false } t && t.Zone == c.Zone && !SameParty(t, c)
            && (AttitudeOf(c, t) == Attitude.Hostile || t.HasEffect<AsleepEffect>() && IsHostile(t)) && Fov.Compute(c.Zone!, c.X, c.Y, Zone.SightRadius)[t.X, t.Y])
        {
            if (AttitudeOf(c, t) != Attitude.Hostile) mate.Ordered = TargetIdOf(t);
            return t;
        }
        return FindTarget(c);
    }

    // 奉命打的那一個，不敵對也算數
    internal static bool WasOrdered(GameObject c, int target) => target != 0 && c.GetPart<Companion>()?.Ordered == target;

    // 沒事時：留下的待著，其他的跟到冒險者附近
    internal void Accompany(GameObject c, Brain brain, Companion mate)
    {
        if (mate.Staying)
        {
            if (!brain.Wanders && brain.HomeX >= 0 && (c.X, c.Y) != (brain.HomeX, brain.HomeY)) StepTowardCell(c, brain.HomeX, brain.HomeY);
            return;
        }
        if (c.Zone != Zone || TurnNow < mate.NextPath || Steps(c, Player) <= mate.FollowDistance) return;
        if (StepToward(c, Player)) return;
        mate.NextPath = (int)TurnNow + PathAgain;
        if (TurnNow < mate.NextAltPath) return;
        // 冒險者四周 200 格裡，由近而遠第一個進得去的
        foreach (var (x, y) in Around(Player.X, Player.Y).Take(200))
        {
            if (!Zone.CanEnter(c, x, y)) continue;
            if ((x, y) != (c.X, c.Y) && StepTowardCell(c, x, y)) return;
            break;
        }
        mate.NextAltPath = (int)TurnNow + AltPathAgain;
    }

    // 往一格走一步，會開門的照樣開門；回傳有沒有路
    private bool StepTowardCell(GameObject c, int x, int y)
    {
        var zone = c.Zone!;
        var opensDoors = OpensDoors(c);
        bool HasKey(Door d) => !d.Locked || KeyFor(c, d) != null;
        if (Pathfinder.Toward(zone, c, x, y, opensDoors, HasKey) is not { } step) return false;
        int tx = c.X + step.dx, ty = c.Y + step.dy;
        if (opensDoors && Pathfinder.OpenableDoorAt(zone, tx, ty, HasKey)) OpenDoorAt(zone, tx, ty, c);
        CreatureStep(c, zone, tx, ty);
        return true;
    }
}
