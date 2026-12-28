namespace FantasyExploration.Engine;

// 生物打誰（照 Qud 的 Brain.FindProspectiveTarget、GoalHandlers.Kill）：找目標、換目標、等候名單。
// 目標記在 Brain.TargetId，看不到也照樣追；死了、不再敵對、到了沒在跑的區，就換等候名單的下一個
public sealed partial class GameState
{
    // 找目標時最遠看幾格（每次在 5～這個數之間隨機，方形範圍）
    private const int MinSpotRadius = 5, MaxSpotRadius = 15;

    private static bool HasTarget(Brain brain) => brain.TargetId != 0;

    // 牠現在的目標還算不算數；不算就換下一個，都沒有是 null（Kill.RequireTarget）
    private GameObject? RequireTarget(GameObject c, Brain brain)
    {
        while (HasTarget(brain))
        {
            if (Find(brain.TargetId) is { } target && (AttitudeOf(c, target) == Attitude.Hostile || WasOrdered(c, brain.TargetId))) return target;
            NextTarget(brain);
        }
        return null;
    }

    // 編號是誰：冒險者，或在跑的區裡活著的生物
    private GameObject? Find(int id) => id == Brain.PlayerTarget ? PlayerDead ? null : Player
        : World.Zones.Values.Where(IsRunning).Select(z => z.CreatureWithId(id)).FirstOrDefault(o => o != null);

    private int TargetIdOf(GameObject o) => o == Player ? Brain.PlayerTarget : o.EnsureId();

    // 去打 target。已經在打別人就排進等候名單（Kill.Start）；沒有就從頭開始追，正在等也馬上回神
    private void WantToKill(GameObject o, GameObject target)
    {
        if (o.GetPart<Brain>() is not { } brain) return;
        var id = TargetIdOf(target);
        if (HasTarget(brain)) brain.Queue(id);
        else SetTarget(brain, id);
    }

    // 換成打 target，原本的排進等候名單（Kill.Retarget）
    private void Retarget(Brain brain, GameObject target)
    {
        var before = brain.TargetId;
        SetTarget(brain, TargetIdOf(target));
        if (before != 0) brain.Queue(before);
    }

    private static void SetTarget(Brain brain, int id)
    {
        brain.TargetId = id;
        brain.LostCount = brain.ChaseTurns = brain.PathFails = brain.WaitTurns = 0;
    }

    // 放下現在的目標，換等候名單的下一個（Kill.ReleaseTarget）
    private static void NextTarget(Brain brain) => SetTarget(brain, brain.Dequeue());

    // 完全放棄，連等候名單一起；之後看得到可以重新鎖定
    private static void GiveUp(Brain brain) => brain.ForgetTargets();

    // 沒有目標時，在隨機 5～15 格的方形範圍內找敵對、看得到的；只看冒險者探索過的格子。
    // 冒險者優先，再來是近的；有好幾個時擲 1d10：1 隨機、2 挑排最後的、其餘挑第一個
    private GameObject? FindTarget(GameObject c)
    {
        var zone = c.Zone!;
        var radius = rng.Next(MinSpotRadius, MaxSpotRadius + 1);
        var near = zone.Creatures.Where(o => o != c && !o.IsDead && zone.Seen[o.X, o.Y] && Steps(c, o) <= radius && AttitudeOf(c, o) == Attitude.Hostile).ToList();
        if (near.Count == 0) return null;
        // 方形範圍的角落離得比 radius 遠
        var sight = Fov.Compute(zone, c.X, c.Y, radius * 3 / 2);
        near.RemoveAll(o => !sight[o.X, o.Y]);
        return near.Count == 0 ? null : PickTarget(near.OrderBy(o => o == Player ? 0 : 1).ThenBy(o => Steps(c, o)).ToList(), rng);
    }

    public static GameObject PickTarget(IReadOnlyList<GameObject> sorted, Random rng) => sorted.Count == 1 ? sorted[0] : rng.Next(1, 11) switch
    {
        1 => sorted[rng.Next(sorted.Count)],
        2 => sorted[^1],
        _ => sorted[0],
    };

    // 同一區的兩樣東西隔幾格
    private static int Steps(GameObject a, GameObject b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    // 走不到目標時改打誰：擋在往目標那個方向的敵人，沒有就身邊任何一個敵人（Kill.FindTargetOfOpportunity）
    private GameObject? TargetOfOpportunity(GameObject c, GameObject target)
    {
        bool Foe(GameObject? o) => o != null && o != target && AttitudeOf(c, o) == Attitude.Hostile;
        if (c.Zone == target.Zone)
        {
            var ahead = c.Zone!.CreatureAt(c.X + Math.Sign(target.X - c.X), c.Y + Math.Sign(target.Y - c.Y));
            if (Foe(ahead)) return ahead;
        }
        return Neighbors(c.X, c.Y).Select(p => c.Zone!.CreatureAt(p.x, p.y)).FirstOrDefault(Foe);
    }

    // 冒險者看得到牠（或就是他自己）：別人之間的打鬥，看得到其中一個才寫訊息
    private bool Witnessed(params GameObject?[] who) => who.Any(o => o == Player || (o != null && o.Zone == Zone && Visible[o.X, o.Y]));
}
