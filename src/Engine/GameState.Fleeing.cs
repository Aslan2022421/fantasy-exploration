namespace FantasyExploration.Engine;

// 身不由己的行動：混亂亂走、逃離一個對象（恐懼與逃跑共用同一種走法，照 Qud 的 GoalHandlers.Flee）
public sealed partial class GameState
{
    // 混亂的生物輪到自己：一半往隨機方向走一步（走不過去就站著），一成打旁邊隨機一樣東西，其餘照常。
    // 回傳這次行動是不是用掉了。冒險者混亂只有數值下降（Qud 的 Confused.FireEvent 跳過玩家）
    private bool Stumble(GameObject c)
    {
        if (!c.HasEffect<ConfusedEffect>()) return false;
        var roll = rng.Next(100);
        if (roll >= 60) return false;
        if (roll < 50)
        {
            var (dx, dy) = Directions[rng.Next(Directions.Length)];
            CreatureStep(c, c.Zone!, c.X + dx, c.Y + dy);
            return true;
        }
        var near = Neighbors(c.X, c.Y).SelectMany(p => c.Zone!.ObjectsAt(p.x, p.y))
            .Where(o => !o.IsDead && !o.TakesNoDamage && o.GetStat(Stats.Hitpoints) != null).ToList();
        if (near.Count > 0 && TryStrike(c)) Attack(c, near[rng.Next(near.Count)]);
        return true;
    }

    internal static readonly (int dx, int dy)[] Directions = { (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1) };

    // 正在逃的生物：逃一步，逃的時候不反擊。對方到別區或不在了，逃跑就停（恐懼會留到時間到，但沒有東西可以逃）
    private bool RunAway(GameObject c)
    {
        if (c.GetPart<FleeEffect>() is not { } flee) return false;
        if (flee.Away(this) is not { } from)
        {
            if (flee is FleeingEffect) c.RemoveEffect(flee);
            return false;
        }
        if (AwayFrom(c, from.x, from.y, flee is TerrifiedEffect) is { } to) CreatureStep(c, c.Zone!, to.x, to.y);
        return true;
    }

    // 旁邊走得進去的格子裡離 (fx, fy) 最遠的；都比現在近就是 null，站在原地。
    // 太難走的（孢子、噴孢菇旁邊）不去：難走程度 10 以上，嚇壞了的 50 以上（Flee 的 Panicked）
    private static (int x, int y)? AwayFrom(GameObject o, int fx, int fy, bool panicked)
    {
        int Steps(int x, int y) => Math.Max(Math.Abs(x - fx), Math.Abs(y - fy));
        int Straight(int x, int y) => (x - fx) * (x - fx) + (y - fy) * (y - fy);
        var best = Neighbors(o.X, o.Y).Where(p => Steps(p.x, p.y) >= Steps(o.X, o.Y) && o.Zone!.CanEnter(o, p.x, p.y) && o.Zone.NavWeight(o, p.x, p.y) < (panicked ? 50 : 10))
            .OrderByDescending(p => Steps(p.x, p.y)).ThenByDescending(p => Straight(p.x, p.y)).Take(1).ToList();
        return best.Count == 0 ? null : best[0];
    }

    // 冒險者被嚇得逃跑：輪到他時自己跑一步，由不得玩家。走不動（太重、躲在東西裡、沒路）就縮在原地，照樣過一個動作
    private int ForcedPlayerTurn()
    {
        if (OnWorldMap || Player.GetEffect<TerrifiedEffect>()?.Away(this) is not { } from) return 0;
        straightSteps = 0;
        if (Player.IsOverburdened || InsideEnclosure != null || AwayFrom(Player, from.x, from.y, panicked: true) is not { } to || !TryLeave(Player))
            return ActionManager.ActionCost;
        var cost = ActionManager.MoveCost(PlayerMoveSpeed);
        var (oldX, oldY) = (Player.X, Player.Y);
        Zone.TryMove(Player, to.x, to.y);
        CarryMount(oldX, oldY);
        UpdateFov();
        return cost;
    }
}
