namespace FantasyExploration.Engine;

// 低血量撤退（照 Qud 的 GoalHandlers.Retreat）與保持距離；一般村民避開野獸、獸人也是這樣躲（使用者定）
public sealed partial class GameState
{
    // 選撤退點時最多走幾步
    private const int RetreatReach = 30;

    // 有 SelfPreservation 的生物，和野獸（有公母的，BeastLife；門檻是 Qud 的預設 35%）：生命太低就開始撤退。撤退中不打人：走到撤退點就休息，敵人靠近再換地方。
    // 時間到還是太低就再撤退一次。回傳這次行動是不是用在撤退
    private bool Retreat(GameObject c, Brain brain)
    {
        var self = c.GetPart<SelfPreservation>();
        // 用到才加上去，以前的存檔裡的野獸也會跑
        if (self == null && c.HasPart<BeastLife>() && !c.Rooted) self = c.AddPart(new SelfPreservation());
        if (self == null) return false;
        if (self.RetreatTurns <= 0)
        {
            self.Hiding = !self.Hurt && !HasTarget(brain) && ShouldHide(c);
            if (!self.Hurt && !self.Hiding) return false;
            self.RetreatTurns = rng.Next(30, 51);
            self.RetreatX = -1;
            brain.ForgetTargets();
            brain.WanderX = brain.WanderY = -1;
        }
        else if (self.Hiding && HasTarget(brain))
        {
            self.RetreatTurns = 0;
            return false;
        }
        self.RetreatTurns--;
        if ((c.X, c.Y) == (self.RetreatX, self.RetreatY))
        {
            // 沒事就休息，一成機率換個地方
            if (!FoeNear(c) && rng.Next(10) != 0) return true;
            self.RetreatX = -1;
        }
        if (self.RetreatX < 0)
        {
            if (RetreatPoint(c) is not { } point) { FleeInstead(c); return true; }
            (self.RetreatX, self.RetreatY) = point;
        }
        if (Pathfinder.To(c.Zone!, c, self.RetreatX, self.RetreatY) is { } step && CreatureStep(c, c.Zone!, c.X + step.dx, c.Y + step.dy)) return true;
        self.RetreatX = -1;
        FleeInstead(c);
        return true;
    }

    // 沒有撤退點或走不過去：看得到敵人就先逃 2 回合，不然原地等
    private void FleeInstead(GameObject c)
    {
        if (SeenFoe(c) is { } foe) FleeFrom(c, foe, 2);
    }

    // 從現在起逃 turns 次行動，這一次就開始
    private void FleeFrom(GameObject c, GameObject from, int turns)
    {
        c.ApplyEffect(new FleeingEffect { Duration = turns - 1, Source = from });
        RunAway(c);
    }

    // 走得到、看得到、沒有別的東西站著的格子裡，離看得到的敵人最遠的；一樣遠就隨機挑
    private (int x, int y)? RetreatPoint(GameObject c)
    {
        var zone = c.Zone!;
        var sight = Fov.Compute(zone, c.X, c.Y, RetreatReach);
        var foe = SeenFoe(c);
        var steps = new Dictionary<(int x, int y), int> { [(c.X, c.Y)] = 0 };
        var queue = new Queue<(int x, int y)>(steps.Keys);
        var best = new List<(int x, int y)>();
        var farthest = -1;
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            if (steps[at] == RetreatReach) continue;
            foreach (var next in Neighbors(at.x, at.y))
            {
                if (steps.ContainsKey(next) || !zone.CanEnter(c, next.x, next.y)) continue;
                steps[next] = steps[at] + 1;
                queue.Enqueue(next);
                if (!sight[next.x, next.y]) continue;
                var far = foe != null ? Math.Max(Math.Abs(next.x - foe.X), Math.Abs(next.y - foe.Y)) : 0;
                if (far > farthest) best.Clear();
                if (far < farthest) continue;
                farthest = far;
                best.Add(next);
            }
        }
        return best.Count == 0 ? null : best[rng.Next(best.Count)];
    }

    // 牠看得到的敵人裡最近的
    private GameObject? SeenFoe(GameObject c)
    {
        var foes = c.Zone!.Creatures.Where(o => o != c && !o.IsDead && AttitudeOf(c, o) == Attitude.Hostile).ToList();
        if (foes.Count == 0) return null;
        var sight = Fov.Compute(c.Zone!, c.X, c.Y, RetreatReach);
        return foes.Where(o => sight[o.X, o.Y]).MinBy(o => Steps(c, o));
    }

    // 敵人走 7 步以內碰得到牠（跟冒險者看附近有沒有敵人同一種算法）
    private bool FoeNear(GameObject c) => ReachableWithin(c.Zone!, c.X, c.Y, ThreatSteps, o => o != c && AttitudeOf(c, o) == Attitude.Hostile);
}
