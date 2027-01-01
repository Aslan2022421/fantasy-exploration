namespace FantasyExploration.Engine;

// 沒有目標時做什麼（照 Qud 的 GoalHandlers.Bored、Wander、WanderRandomly、Wait）：
// 正在閒晃、正要去做閒事就走完；正在等就繼續等；成群的往同伴靠；離開出生點的走回去；有機率去閒晃；
// 農夫與藥師採田（GameState.Farming）；村民找床、椅子（GameState.VillageLife）、有事才出門（GameState.Leisure）；都沒有就等 1～10 回合再想。
// 看到冒險者（TryTrack 在這之前先問過）或被打，等待就中斷
public sealed partial class GameState
{
    // 每次無聊去閒晃的機率（%）；亂走型的走幾步
    private const int WanderPercent = 10, StrollPercent = 20, StrollLength = 5;

    private void Idle(GameObject c, Brain brain)
    {
        if (c.GetPart<Companion>() is { } mate) { Accompany(c, brain, mate); return; }
        if (TryHawker(c)) return;
        if (TryPeck(c)) return;
        if (FollowYoung(c)) return;
        if (FollowLeader(c, brain)) return;
        if (brain.WanderX >= 0) { KeepWandering(c, brain); return; }
        if (brain.StrollSteps > 0) { Stroll(c, brain); return; }
        if (brain.Errand.Length > 0) { KeepErrand(c, brain); return; }
        if (brain.WaitTurns > 0) { brain.WaitTurns--; return; }
        if (StayBusy(c, brain)) return;
        if (KeepHours(c, brain)) return;
        if (Flock(c) || GoHarvest(c, brain) || GoShopping(c, brain)) return;

        var strolls = c.HasTag("Wanderer");
        if (!brain.Wanders && !strolls && brain.HomeX >= 0 && !c.HasEffect<SittingEffect>() && (c.X, c.Y) != (brain.HomeX, brain.HomeY)
            && WalkTo(c, brain.HomeX, brain.HomeY)) return;

        var chance = c.HasTag("Restless") ? 100 : strolls ? StrollPercent : WanderPercent;
        if (strolls && rng.Next(100) < chance)
        {
            brain.StrollSteps = StrollLength;
            Stroll(c, brain);
            return;
        }
        if (!strolls && brain.Wanders && rng.Next(100) < chance && (IsVillager(c) ? SpendTime(c, brain) : StartWandering(c, brain))) return;
        if (FindErrand(c, brain)) return;
        // 等 1～10 回合，這一次也算
        brain.WaitTurns = rng.Next(1, 11) - 1;
    }

    // 幼崽（G15）：沒事時往 12 格內最近的成年同一種走過去，到了就待在旁邊；沒有成年獸就照平常
    private const int YoungSight = 12;

    private bool FollowYoung(GameObject c)
    {
        if (c.GetPart<BeastLife>() is not { Young: true } || c.Zone is not { } zone) return false;
        int Far(GameObject o) => Math.Max(Math.Abs(o.X - c.X), Math.Abs(o.Y - c.Y));
        var adult = zone.Creatures.Where(o => o != c && o.Blueprint == c.Blueprint && !o.IsDead && o.GetPart<BeastLife>() is { Young: false })
            .Where(o => Far(o) <= YoungSight).OrderBy(Far).FirstOrDefault();
        if (adult == null) return false;
        if (Far(adult) <= 1) return true;
        return Pathfinder.To(zone, c, adult.X, adult.Y) is { } step && CreatureStep(c, zone, c.X + step.dx, c.Y + step.dy);
    }

    // 找同伴時看幾格（方形範圍）
    private const int FlockSight = 8;

    // 成群：太近就隨機挪一步，離同伴中心太遠就走過去；剛剛好、附近沒有同伴是 false，做別的事
    private bool Flock(GameObject c)
    {
        if (c.GetPart<Flocks>() is not { } flock) return false;
        var kind = flock.FlocksWith.Length > 0 ? flock.FlocksWith : c.Blueprint;
        int Far(int x, int y) => Math.Max(Math.Abs(x - c.X), Math.Abs(y - c.Y));
        var near = c.Zone!.AllObjects().Where(o => o != c && o.Blueprint == kind && o.IsCreature && !o.IsDead && Far(o.X, o.Y) <= FlockSight).ToList();
        if (near.Count == 0) return false;
        // 方形範圍的角落離得比 8 格遠
        var sight = Fov.Compute(c.Zone!, c.X, c.Y, FlockSight * 3 / 2);
        near.RemoveAll(o => !sight[o.X, o.Y]);
        if (near.Count == 0) return false;
        if (near.Any(o => Far(o.X, o.Y) <= flock.MinDistance))
        {
            var (dx, dy) = Directions[rng.Next(Directions.Length)];
            CreatureStep(c, c.Zone!, c.X + dx, c.Y + dy);
            return true;
        }
        int mx = near.Sum(o => o.X) / near.Count, my = near.Sum(o => o.Y) / near.Count;
        return Far(mx, my) > flock.MaxDistance && Pathfinder.To(c.Zone!, c, mx, my) is { } step
            && CreatureStep(c, c.Zone!, c.X + step.dx, c.Y + step.dy);
    }

    // 往閒晃的目標走一步；走到或走不過去就停
    private void KeepWandering(GameObject c, Brain brain)
    {
        if ((c.X, c.Y) != (brain.WanderX, brain.WanderY)
            && Pathfinder.To(c.Zone!, c, brain.WanderX, brain.WanderY) is { } step
            && CreatureStep(c, c.Zone!, c.X + step.dx, c.Y + step.dy)) return;
        brain.WanderX = brain.WanderY = -1;
    }

    // 挑這一區隨機一個走得到的格子，走出第一步；試了 30 個都走不到就算了。深水、孢子太難走，不挑（Qud 的 Wander 只挑難走程度不到 3 的）
    private bool StartWandering(GameObject c, Brain brain)
    {
        var zone = c.Zone!;
        for (var tries = 0; tries < 30; tries++)
        {
            int x = rng.Next(Zone.Width), y = rng.Next(Zone.Height);
            if (!zone.CanEnter(c, x, y) || zone.NavWeight(c, x, y) >= 3 || Pathfinder.To(zone, c, x, y) is not { } first) continue;
            brain.WanderX = x;
            brain.WanderY = y;
            CreatureStep(c, zone, c.X + first.dx, c.Y + first.dy);
            return true;
        }
        return false;
    }

    // 亂走一步：旁邊走得進去的格子隨機挑，每一格的份量是 10 減難走程度，不到 1 的不走（Qud 的 WanderRandomly）
    internal void Stroll(GameObject c, Brain brain)
    {
        brain.StrollSteps--;
        var open = Neighbors(c.X, c.Y).Where(p => c.Zone!.CanEnter(c, p.x, p.y))
            .SelectMany(p => Enumerable.Repeat(p, Math.Max(0, 10 - c.Zone!.NavWeight(c, p.x, p.y)))).ToList();
        if (open.Count == 0) { brain.StrollSteps = 0; return; }
        var (x, y) = open[rng.Next(open.Count)];
        CreatureStep(c, c.Zone!, x, y);
    }
}
