namespace FantasyExploration.Engine;

// 生物的行為（照 Qud 的 GoalHandlers.Bored、Kill、Step）：
// 沒目標時在隨機 5～15 格的視線範圍內找看得到的冒險者，找到就鎖定；沒找到就閒晃或走回出生的地方。
// 鎖定後看不到也照樣用尋路追，人形或智力 7 以上的會開門，前面被同伴擋住有小機率換位
public sealed partial class GameState
{
    // 找冒險者時最遠看幾格（每次在 5～這個數之間隨機）
    private const int MaxSpotRadius = 15;

    // 這次行動花多少能量：預設一個動作，走了一步就照移動速度（CreatureStep）
    private int actCost;

    // 生物做一個動作，回傳花了多少能量
    private int CreatureAct(GameObject c)
    {
        actCost = ActionManager.ActionCost;
        Act(c);
        return actCost;
    }

    private void Act(GameObject c)
    {
        var brain = c.GetPart<Brain>();
        if (brain == null) return;
        if (Stumble(c) || RunAway(c) || Retreat(c, brain)) return;
        if (!brain.Hostile || !TryTrack(c, brain))
        {
            Idle(c, brain);
            return;
        }
        var dist = DistanceToPlayer(c);
        // 距離超過 80 累計 5 次還是繼續追，再一次就放棄，回到沒有目標的狀態（照 Qud 的 Kill.LastSeen）
        if (dist > 80 && ++brain.LostCount > 5)
        {
            GiveUp(brain);
            Idle(c, brain);
            return;
        }
        // 隔著地圖邊緣相鄰也打得到；射箭只在同一區
        if (dist == 1 && c.Zone!.Z == Zone.Z) 
        {
            if (TryStrike(c)) Attack(c, Player);
            return;
        }
        if (c.Zone == Zone && TryEnemyShot(c)) return;
        if (c.Zone == Zone && c.GetPart<KeepDistance>() is { Healthy: true }) { FleeFrom(c, Player, rng.Next(1, 3)); return; }
        if (brain.WaitTurns > 0) { brain.WaitTurns--; return; }
        // 追了 8 次行動以上都沒打到，每次都有機率放棄（照 Qud 的 Kill.TakeMissileAction）
        if (++brain.ChaseTurns > ChaseBeforeDoubt && rng.Next(100) < GiveUpPercent(c)) { GiveUp(brain); return; }
        if (c.Zone == Zone ? StepTowardPlayer(c) : StepAcrossZones(c)) brain.PathFails = 0;
        // 找不到路：等 1～3 回合再試一次，還是沒路就放棄
        else if (++brain.PathFails > 1) GiveUp(brain);
        else brain.WaitTurns = rng.Next(1, 4);
    }

    // 追多久之後才開始懷疑追不追得到
    public const int ChaseBeforeDoubt = 8;

    // 每次行動放棄的機率（%）：6 − 1.5 × 智力修正，捨去小數，至少 1
    public static int GiveUpPercent(GameObject c) => Math.Max(1, 6 - c.StatMod(Stats.Intelligence) * 3 / 2);

    // 放棄目標；之後看得到冒險者可以重新鎖定
    private static void GiveUp(Brain brain)
    {
        brain.Locked = false;
        brain.LostCount = brain.ChaseTurns = brain.PathFails = brain.WaitTurns = 0;
    }

    // 鎖定冒險者：從頭開始追，正在等也馬上回神
    private static void Lock(Brain brain)
    {
        GiveUp(brain);
        brain.Locked = true;
    }

    // 生物打中冒險者（近戰、射箭、投擲），追了多久歸零
    private void ReachedPlayer(GameObject attacker, GameObject target)
    {
        if (target == Player && attacker.GetPart<Brain>() is { } brain) brain.ChaseTurns = 0;
    }

    // 還沒鎖定時，每次在隨機 5～15 格的範圍內找看得到的冒險者（從牠那一格算視線），找到就鎖定。
    // Brain.SightRadius 不用來決定追不追，只用在自動走路要不要停（FoeInSight）
    private bool TryTrack(GameObject c, Brain brain)
    {
        if (brain.Locked) return true;
        if (c.Zone != Zone) return false;
        var fov = Fov.Compute(Zone, c.X, c.Y, rng.Next(5, MaxSpotRadius + 1));
        if (!fov[Player.X, Player.Y]) return false;
        Lock(brain);
        return true;
    }

    // 冒險者攻擊敵人：牠還沒有目標就立刻鎖定，多遠都一樣（照 Qud 的 Brain.Attacked）
    private static void Alert(GameObject target)
    {
        if (target.GetPart<Brain>() is { Hostile: true, Locked: false } brain) Lock(brain);
    }

    // 沒目標時的動作：正在閒晃就走下去，走到或走不過去就停；會閒晃的有 10% 機率挑這一區一個走得到的格子開始走，
    // 其餘時間原地等；不會閒晃的走回出生的那一格
    private void Idle(GameObject c, Brain brain)
    {
        var zone = c.Zone!;
        if (brain.WanderX >= 0)
        {
            if ((c.X, c.Y) == (brain.WanderX, brain.WanderY)) { brain.WanderX = brain.WanderY = -1; return; }
            if (Pathfinder.To(zone, c, brain.WanderX, brain.WanderY) is { } step && CreatureStep(c, zone, c.X + step.dx, c.Y + step.dy)) return;
            brain.WanderX = brain.WanderY = -1;
            return;
        }
        if (brain.Wanders)
        {
            if (rng.Next(10) != 0) return;
            for (var tries = 0; tries < 30; tries++)
            {
                int x = rng.Next(Zone.Width), y = rng.Next(Zone.Height);
                if (!zone.CanEnter(c, x, y) || Pathfinder.To(zone, c, x, y) is not { } first) continue;
                brain.WanderX = x;
                brain.WanderY = y;
                CreatureStep(c, zone, c.X + first.dx, c.Y + first.dy);
                return;
            }
            return;
        }
        if (brain.HomeX < 0 || (c.X, c.Y) == (brain.HomeX, brain.HomeY)) return;
        if (Pathfinder.To(zone, c, brain.HomeX, brain.HomeY) is { } home) CreatureStep(c, zone, c.X + home.dx, c.Y + home.dy);
    }

    private static bool OpensDoors(GameObject c) => c.HasTag("Humanoid") || c.Stat(Stats.Intelligence) >= 7;

    // 追冒險者：看不到也照樣用尋路追；人形或智力 7 以上的碰到關著的門會打開走過去，鎖著的要有鑰匙才開（T7）；
    // 前面被同伴擋住時試著換位，沒換成就算了，下一輪重新找路。回傳有沒有路（有路但走不進去也算）
    private bool StepTowardPlayer(GameObject c)
    {
        var opensDoors = OpensDoors(c);
        bool HasKey(Door d) => !d.Locked || KeyFor(c, d) != null;
        if (Pathfinder.Chase(Zone, c, Player, opensDoors, HasKey) is { } step)
        {
            int tx = c.X + step.dx, ty = c.Y + step.dy;
            if (opensDoors && Pathfinder.OpenableDoorAt(Zone, tx, ty, HasKey)) OpenDoorAt(Zone, tx, ty, c);
            if (!CreatureStep(c, Zone, tx, ty)) TrySwapWithBlocker(c);
            return true;
        }
        return TrySwapWithBlocker(c);
    }

    // 前面被同伴擋住（照 Qud 的 GoalHandlers.Step）：找往冒險者方向擋路的會動生物換位，
    // 同樣在追冒險者的同伴 2%、其他同伴 5%；換位成功就對調位置
    private bool TrySwapWithBlocker(GameObject c)
    {
        var blockers = Neighbors(c.X, c.Y)
            .Select(p => Zone.CreatureAt(p.x, p.y))
            .Where(o => o != null && o != c && o != Player && o.GetPart<Brain>() != null)
            .Select(o => o!)
            .OrderBy(o => Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y)));
        foreach (var other in blockers)
        {
            if (Math.Max(Math.Abs(other.X - Player.X), Math.Abs(other.Y - Player.Y)) > Math.Max(Math.Abs(c.X - Player.X), Math.Abs(c.Y - Player.Y))) continue;
            var percent = other.GetPart<Brain>() is { Hostile: true, Locked: true } ? 2 : 5;
            if (rng.Next(100) >= percent) continue;
            if (!CanSwap(other)) continue;
            if (!Zone.CanEnter(c, other.X, other.Y, other) || !Zone.CanEnter(other, c.X, c.Y, c)) return false;
            if (!TryLeave(c)) return true;
            actCost = MoveCostOf(c);
            var (ox, oy) = (c.X, c.Y);
            Zone.Remove(c);
            Zone.Remove(other);
            Zone.Add(c, other.X, other.Y);
            Zone.Add(other, ox, oy);
            return true;
        }
        return false;
    }
}
