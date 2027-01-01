namespace FantasyExploration.Engine;

// 生物打誰（照 Qud 的 Brain.FindProspectiveTarget、GoalHandlers.Kill）：找目標、換目標、等候名單。
// 目標記在 Brain.TargetId，看不到也照樣追；死了、不再敵對、到了沒在跑的區，就換等候名單的下一個
public sealed partial class GameState
{
    // 找目標時最遠看幾格（每次在 5～這個數之間隨機，方形範圍）
    internal const int MinSpotRadius = 5, MaxSpotRadius = 15;

    internal static bool HasTarget(Brain brain) => brain.TargetId != 0;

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
    internal GameObject? Find(int id) => id == Brain.PlayerTarget ? PlayerDead ? null : Player
        : World.Zones.Values.Where(IsRunning).Select(z => z.CreatureWithId(id)).FirstOrDefault(o => o != null);

    internal int TargetIdOf(GameObject o) => o == Player ? Brain.PlayerTarget : o.EnsureId();

    // 去打 target。已經在打別人就排進等候名單（Kill.Start）；沒有就從頭開始追，正在等也馬上回神
    internal void WantToKill(GameObject o, GameObject target)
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

    internal static void SetTarget(Brain brain, int id)
    {
        brain.TargetId = id;
        brain.LostCount = brain.ChaseTurns = brain.PathFails = brain.WaitTurns = 0;
    }

    // 放下現在的目標，換等候名單的下一個（Kill.ReleaseTarget）
    internal static void NextTarget(Brain brain) => SetTarget(brain, brain.Dequeue());

    // 完全放棄，連等候名單一起；之後看得到可以重新鎖定
    private static void GiveUp(Brain brain) => brain.ForgetTargets();

    // 敢不敢主動打 o（使用者定；Qud 只看敵不敵對）：看起來「難」以上的不主動惹，記恨的照打；一般村民不惹野獸與獸人。
    // 對別的生物還要比生命：自己這邊剩下的加起來不到對方那邊剩下的就不打。等級一樣的狼跟鹿，狼 8 點、鹿 15 點，單挑只贏一半；
    // 咬一隻，整群鹿會來幫忙（CallForHelp），兩隻狼九成會死
    // 只管主動動手：被打了會還手（Attacked）。同伴照冒險者的
    internal bool Dares(GameObject c, GameObject o) => c.IsCompanion
        || !Shuns(c, o) && (c.GetPart<Brain>()!.OpinionOf(o, TurnNow) < 0
            || Difficulty.Value(c, o) < Difficulty.Hard && (o == Player || o.IsCompanion || PackHitpoints(c) >= HelpedHitpoints(o)));

    // 自己加上 8 格內同一種的同伴（跟成群一樣的距離），一共剩多少生命
    private static int PackHitpoints(GameObject c) => c.Zone!.Creatures
        .Where(o => o == c || o.Blueprint == c.Blueprint && !o.IsDead && SameFaction(o, c) && Steps(c, o) <= FlockSight).Sum(o => o.Stat(Stats.Hitpoints));

    // 被打的加上會來幫忙的（同一派、聽得到求援的距離），一共剩多少生命
    private static int HelpedHitpoints(GameObject o) => o.Zone!.Creatures
        .Where(h => h == o || !h.IsDead && SameFaction(h, o) && Steps(o, h) <= HelpRadius).Sum(h => h.Stat(Stats.Hitpoints));

    // c 是衛兵以外的村裡人（養的牲口也算），o 是村子討厭的那幾派：交給衛兵，自己避開
    internal static bool Shuns(GameObject c, GameObject o) => !c.IsCompanion && !o.IsCompanion && c.Blueprint != WorkHouses.Guard
        && c.GetPart<Brain>() is { } brain && Factions.VillageOf(brain.Faction) != null
        && o.GetPart<Brain>() is { } other && Factions.Get(brain.Faction)!.FeelingTowards(other.Faction) < HostileBelow;

    // 村裡人看得到、15 格以內，要避開的
    private bool ShouldHide(GameObject c)
    {
        var zone = c.Zone!;
        var near = zone.Creatures.Where(o => o != c && o != Player && !o.IsDead && zone.Seen[o.X, o.Y] && Steps(c, o) <= MaxSpotRadius && Shuns(c, o)).ToList();
        if (near.Count == 0) return false;
        var sight = Fov.Compute(zone, c.X, c.Y, MaxSpotRadius * 3 / 2);
        return near.Any(o => sight[o.X, o.Y]);
    }

    // 敵人離冒險者幾格以內要提防（使用者定）：有弓有箭的是射程，其他的是牠找目標最遠看到的距離
    internal static int AlarmRange(GameObject foe) =>
        EnemyMissileWeapon(foe) is { IsBusted: false } bow && EnemyAmmo(foe, bow.GetPart<MissileWeapon>()!) != null ? MissileReach : MaxSpotRadius;

    // 沒有目標時，在隨機 5～15 格的方形範圍內找敵對、敢打、看得到的；只看冒險者探索過的格子。
    // 下雪時只找得到看得清的那幾格（Weather.SnowSight）。冒險者優先，再來是近的；有好幾個時擲 1d10：1 隨機、2 挑排最後的、其餘挑第一個
    internal GameObject? FindTarget(GameObject c)
    {
        var zone = c.Zone!;
        var radius = rng.Next(MinSpotRadius, MaxSpotRadius + 1);
        var near = zone.Creatures.Where(o => o != c && !o.IsDead && zone.Seen[o.X, o.Y] && Steps(c, o) <= radius && AttitudeOf(c, o) == Attitude.Hostile && Dares(c, o)).ToList();
        if (near.Count == 0) return null;
        // 方形範圍的角落離得比 radius 遠
        var sight = Fov.Compute(zone, c.X, c.Y, radius * 3 / 2);
        near.RemoveAll(o => !sight[o.X, o.Y]);
        if (near.Count > 0 && SnowSightFrom(zone, c.X, c.Y) is { } snow)
            near.RemoveAll(o => (o.X - c.X) * (o.X - c.X) + (o.Y - c.Y) * (o.Y - c.Y) > snow * snow);
        return near.Count == 0 ? null : PickTarget(near.OrderBy(o => o == Player ? 0 : 1).ThenBy(o => Steps(c, o)).ToList(), rng);
    }

    public static GameObject PickTarget(IReadOnlyList<GameObject> sorted, Random rng) => sorted.Count == 1 ? sorted[0] : rng.Next(1, 11) switch
    {
        1 => sorted[rng.Next(sorted.Count)],
        2 => sorted[^1],
        _ => sorted[0],
    };

    // 走不到目標時改打誰：擋在往目標那個方向的敵人，沒有就身邊任何一個敵人（Kill.FindTargetOfOpportunity）
    private GameObject? TargetOfOpportunity(GameObject c, GameObject target)
    {
        bool Foe(GameObject? o) => o != null && o != target && AttitudeOf(c, o) == Attitude.Hostile && Dares(c, o);
        if (c.Zone == target.Zone)
        {
            var ahead = c.Zone!.CreatureAt(c.X + Math.Sign(target.X - c.X), c.Y + Math.Sign(target.Y - c.Y));
            if (Foe(ahead)) return ahead;
        }
        return Neighbors(c.X, c.Y).Select(p => c.Zone!.CreatureAt(p.x, p.y)).FirstOrDefault(Foe);
    }
}
