namespace FantasyExploration.Engine;

// 生物的行為（照 Qud 的 GoalHandlers.Bored、Kill、Step）：
// 沒目標時先找目標（GameState.Targets.cs），沒找到的在 GameState.Idling.cs。
// 有目標後看不到也照樣用尋路追，人形或智力 7 以上的會開門，前面被同伴擋住有小機率換位
public sealed partial class GameState
{
    // 這次行動花多少能量：預設一個動作，走了一步就照移動速度（CreatureStep）
    private int actCost;
    internal void ActTakes(int cost) => actCost = cost;

    // 生物做一個動作，回傳花了多少能量
    internal int CreatureAct(GameObject c)
    {
        actCost = ActionManager.ActionCost;
        Act(c);
        SettleFalls();
        return actCost;
    }

    private void Act(GameObject c)
    {
        var brain = c.GetPart<Brain>();
        if (brain == null) return;
        // 被騎著的馬由冒險者帶著走，不自己行動（G14）
        if (c.GetPart<Steed>() is { Mounted: true }) return;
        // 噴孢菇只會噴，做法在 SporePuffer；這次行動照樣用掉
        if (c.HasPart<SporePuffer>()) return;
        var mate = c.GetPart<Companion>();
        if (mate != null && JoinPlayer(c)) return;
        if (TryBeatFire(c) || Stumble(c) || SwimAshore(c) || RunAway(c) || Retreat(c, brain)) return;
        if (mate != null && MoveAsTold(c, mate)) return;
        if (RequireTarget(c, brain) == null && FindTargetFor(c) is { } found) SetTarget(brain, TargetIdOf(found));
        if (RequireTarget(c, brain) is not { } target)
        {
            Idle(c, brain);
            return;
        }
        var dist = DistanceBetween(c, target);
        // 距離超過 80 累計 5 次還是繼續追，再一次就換下一個（照 Qud 的 Kill.LastSeen）
        if (dist > 80 && ++brain.LostCount > 5)
        {
            NextTarget(brain);
            if (!HasTarget(brain)) Idle(c, brain);
            return;
        }
        // 隔著地圖邊緣相鄰也打得到；射箭只在同一區
        if (dist == 1 && c.Zone!.Z == target.Zone!.Z)
        {
            if (TryStrike(c)) Attack(c, target);
            return;
        }
        // 長在地上的不追人：身邊有別的敵人就打，沒有就放下目標
        if (c.Rooted)
        {
            if (TargetOfOpportunity(c, target) is not { } beside) { NextTarget(brain); return; }
            Retarget(brain, beside);
            if (TryStrike(c)) Attack(c, beside);
            return;
        }
        // 射箭、投擲的先後隨機（Qud 每次打散順序）
        if (c.Zone == target.Zone && (rng.Next(2) == 0 ? TryEnemyShot(c, target) || TryEnemyThrow(c, target) : TryEnemyThrow(c, target) || TryEnemyShot(c, target))) return;
        if (c.Zone == target.Zone && c.GetPart<KeepDistance>() is { Healthy: true }) { FleeFrom(c, target, rng.Next(1, 3)); return; }
        if (brain.WaitTurns > 0) { brain.WaitTurns--; return; }
        // 追了 8 次行動以上都沒打到，每次都有機率放棄（照 Qud 的 Kill.TakeMissileAction）
        if (++brain.ChaseTurns > ChaseBeforeDoubt && rng.Next(100) < GiveUpPercent(c)) { GiveUp(brain); return; }
        // 只有追冒險者才會跨區
        if (c.Zone == target.Zone ? StepToward(c, target) : target == Player && StepAcrossZones(c)) brain.PathFails = 0;
        // 找不到路：先看有沒有擋在路上、身邊的敵人可以打
        else if (TargetOfOpportunity(c, target) is { } other)
        {
            Retarget(brain, other);
            if (TryStrike(c)) Attack(c, other);
        }
        // 都沒有就等 1～3 回合再試一次，還是沒路就放下這一個
        else if (++brain.PathFails > 1) NextTarget(brain);
        else brain.WaitTurns = rng.Next(1, 4);
    }

    // 不會游泳的掉進深水：先往最近的岸游，上了岸才做別的事（G13）
    private bool SwimAshore(GameObject c) => c.HasEffect<DrowningEffect>() && Pathfinder.Ashore(c.Zone!, c) is { } step
        && CreatureStep(c, c.Zone!, c.X + step.dx, c.Y + step.dy);

    // 生物自己拍火：著火、生命剩一半以下、智力 7 以上、感知 7 以上；花掉這次行動，體溫 −100
    private static bool TryBeatFire(GameObject c)
    {
        if (!c.HasEffect<BurningEffect>()) return false;
        if (c.GetStat(Stats.Hitpoints) is not { } hp || hp.Value * 2 > hp.BaseValue + hp.Bonus) return false;
        if (c.Stat(Stats.Intelligence) < 7 || c.Stat(Stats.Perception) < 7) return false;
        c.Say($"{c.Name}用手拍打身上的火！", goodFor: true);
        Thermal.Cool(c, BurningEffect.BeatAmount);
        return true;
    }

    // 追多久之後才開始懷疑追不追得到
    public const int ChaseBeforeDoubt = 8;

    // 每次行動放棄的機率（%）：6 − 1.5 × 智力修正，捨去小數，至少 1
    public static int GiveUpPercent(GameObject c) => Math.Max(1, 6 - c.StatMod(Stats.Intelligence) * 3 / 2);

    // 打中目標（近戰、射箭、投擲），追了多久歸零
    internal void ReachedTarget(GameObject attacker, GameObject target)
    {
        if (attacker.GetPart<Brain>() is { } brain && brain.TargetId == (target == Player ? Brain.PlayerTarget : target.Id)) brain.ChaseTurns = 0;
    }

    // 冒險者射、丟敵人沒傷到牠：牠還沒有目標就立刻鎖定，多遠都一樣
    internal void Alert(GameObject target)
    {
        if (target.GetPart<Brain>() is { } brain && !HasTarget(brain) && IsHostile(target)) WantToKill(target, Player);
    }

    internal static bool OpensDoors(GameObject c) => c.HasTag("Humanoid") || c.Stat(Stats.Intelligence) >= 7;

    // 追目標：看不到也照樣用尋路追；人形或智力 7 以上的碰到關著的門會打開走過去，鎖著的要有鑰匙才開（T7）；
    // 前面被同伴擋住時試著換位，沒換成就算了，下一輪重新找路。回傳有沒有路（有路但走不進去也算）
    internal bool StepToward(GameObject c, GameObject target)
    {
        var zone = c.Zone!;
        var opensDoors = OpensDoors(c);
        bool HasKey(Door d) => !d.Locked || KeyFor(c, d) != null;
        if (Pathfinder.Chase(zone, c, target, opensDoors, HasKey) is { } step)
        {
            int tx = c.X + step.dx, ty = c.Y + step.dy;
            if (opensDoors && Pathfinder.OpenableDoorAt(zone, tx, ty, HasKey)) OpenDoorAt(zone, tx, ty, c);
            if (!CreatureStep(c, zone, tx, ty)) TrySwapWithBlocker(c, target);
            return true;
        }
        return TrySwapWithBlocker(c, target);
    }

    // 前面被同伴擋住（照 Qud 的 GoalHandlers.Step）：找往目標方向擋路、不敵對的會動生物換位，
    // 在追同一個目標的 2%、其他的 5%；換位成功就對調位置
    private bool TrySwapWithBlocker(GameObject c, GameObject target)
    {
        var zone = c.Zone!;
        var blockers = Neighbors(c.X, c.Y)
            .Select(p => zone.CreatureAt(p.x, p.y))
            .Where(o => o != null && o != c && o != Player && o != target && o.GetPart<Brain>() != null && AttitudeOf(c, o) != Attitude.Hostile)
            .Select(o => o!)
            .OrderBy(o => Steps(o, target));
        foreach (var other in blockers)
        {
            if (Steps(other, target) > Steps(c, target)) continue;
            var percent = other.GetPart<Brain>()!.TargetId == c.GetPart<Brain>()!.TargetId ? 2 : 5;
            if (rng.Next(100) >= percent) continue;
            if (!CanSwap(other)) continue;
            if (!zone.CanEnter(c, other.X, other.Y, other) || !zone.CanEnter(other, c.X, c.Y, c)) return false;
            if (!TryLeave(c)) return true;
            actCost = MoveCostOf(c);
            var (ox, oy) = (c.X, c.Y);
            zone.Remove(c);
            zone.Remove(other);
            zone.Add(c, other.X, other.Y);
            zone.Add(other, ox, oy);
            return true;
        }
        return false;
    }
}
