namespace FantasyExploration.Engine;

// 護衛與隊員沒事的時候跟著隊長（Follower）
public sealed partial class GameState
{
    // 跟著隊長就回傳 true：夠近就待著，太遠走一步過去；走不過去等 50～100 回合再試（Qud 的 NextLeaderPathFind）
    private bool FollowLeader(GameObject c, Brain brain)
    {
        if (c.GetPart<Follower>()?.Leader is not { } leader) return false;
        if (brain.WaitTurns > 0) { brain.WaitTurns--; return true; }
        if (Steps(c, leader) <= Follower.Distance) return true;
        if (Pathfinder.To(c.Zone!, c, leader.X, leader.Y) is not { } step) brain.WaitTurns = rng.Next(50, 101);
        else CreatureStep(c, c.Zone!, c.X + step.dx, c.Y + step.dy);
        return true;
    }
}
