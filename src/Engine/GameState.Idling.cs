namespace FantasyExploration.Engine;

// 沒有目標時做什麼（照 Qud 的 GoalHandlers.Bored、Wander、WanderRandomly、Wait）：
// 正在閒晃就走完；正在等就繼續等；離開出生點的走回去；有機率去閒晃；都沒有就等 1～10 回合再想。
// 看到冒險者（TryTrack 在這之前先問過）或被打，等待就中斷
public sealed partial class GameState
{
    // 每次無聊去閒晃的機率（%）；亂走型的走幾步
    private const int WanderPercent = 10, StrollPercent = 20, StrollLength = 5;

    private void Idle(GameObject c, Brain brain)
    {
        if (brain.WanderX >= 0) { KeepWandering(c, brain); return; }
        if (brain.StrollSteps > 0) { Stroll(c, brain); return; }
        if (brain.WaitTurns > 0) { brain.WaitTurns--; return; }

        var strolls = c.HasTag("Wanderer");
        if (!brain.Wanders && !strolls && brain.HomeX >= 0 && (c.X, c.Y) != (brain.HomeX, brain.HomeY)
            && Pathfinder.To(c.Zone!, c, brain.HomeX, brain.HomeY) is { } home
            && CreatureStep(c, c.Zone!, c.X + home.dx, c.Y + home.dy)) return;

        var chance = c.HasTag("Restless") ? 100 : strolls ? StrollPercent : WanderPercent;
        if (strolls && rng.Next(100) < chance)
        {
            brain.StrollSteps = StrollLength;
            Stroll(c, brain);
            return;
        }
        if (!strolls && brain.Wanders && rng.Next(100) < chance && StartWandering(c, brain)) return;
        // 等 1～10 回合，這一次也算
        brain.WaitTurns = rng.Next(1, 11) - 1;
    }

    // 往閒晃的目標走一步；走到或走不過去就停
    private void KeepWandering(GameObject c, Brain brain)
    {
        if ((c.X, c.Y) != (brain.WanderX, brain.WanderY)
            && Pathfinder.To(c.Zone!, c, brain.WanderX, brain.WanderY) is { } step
            && CreatureStep(c, c.Zone!, c.X + step.dx, c.Y + step.dy)) return;
        brain.WanderX = brain.WanderY = -1;
    }

    // 挑這一區隨機一個走得到的格子，走出第一步；試了 30 個都走不到就算了
    private bool StartWandering(GameObject c, Brain brain)
    {
        var zone = c.Zone!;
        for (var tries = 0; tries < 30; tries++)
        {
            int x = rng.Next(Zone.Width), y = rng.Next(Zone.Height);
            if (!zone.CanEnter(c, x, y) || Pathfinder.To(zone, c, x, y) is not { } first) continue;
            brain.WanderX = x;
            brain.WanderY = y;
            CreatureStep(c, zone, c.X + first.dx, c.Y + first.dy);
            return true;
        }
        return false;
    }

    // 亂走一步：旁邊走得進去的格子隨機挑
    private void Stroll(GameObject c, Brain brain)
    {
        brain.StrollSteps--;
        var open = Neighbors(c.X, c.Y).Where(p => c.Zone!.CanEnter(c, p.x, p.y)).ToList();
        if (open.Count == 0) { brain.StrollSteps = 0; return; }
        var (x, y) = open[rng.Next(open.Count)];
        CreatureStep(c, c.Zone!, x, y);
    }
}
