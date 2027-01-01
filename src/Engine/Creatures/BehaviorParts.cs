namespace FantasyExploration.Engine;

// 生物的習性：掛了才會這樣做，做法在 GameState

// 自保（照 Qud 的 AISelfPreservation）：生命剩 Threshold % 以下就放下目標，撤退 30～50 回合（GameState.Retreat）。
// RetreatTurns 是還要撤退幾回合，(RetreatX, RetreatY) 是選好的撤退點，-1 是還沒選
public sealed class SelfPreservation : Part
{
    public int Threshold { get; set; } = 35;
    public int RetreatTurns { get; set; }
    public int RetreatX { get; set; } = -1;
    public int RetreatY { get; set; } = -1;
    // 這一次是在避開野獸、獸人（GameState.ShouldHide），不是血少：被打了會停下來還手
    public bool Hiding { get; set; }

    public bool Hurt => Parent.GetStat(Stats.Hitpoints) is { } hp && hp.Penalty * 100 >= hp.BaseValue * (100 - Threshold);
}

// 成群（照 Qud 的 AIFlocks）：沒事的時候往 8 格內看得到的同伴中心靠，離中心超過 MaxDistance 就走過去，
// 有同伴近到 MinDistance 以內就隨便挪一步。FlocksWith 是跟哪一種藍圖，空的是跟自己同一種（GameState.Flock）
public sealed class Flocks : Part
{
    public string FlocksWith { get; set; } = "";
    public int MinDistance { get; set; } = 1;
    public int MaxDistance { get; set; } = 3;
}

// 圍攻（照 Qud 的 Swarmer）：跟別隻會圍攻的一起圍著同一個目標時，近戰命中與穿透提高。
// ExtraBonus 是領頭的：牠也圍著時，別隻再多加這麼多（好幾隻領頭的取最多的，自己的不算）
public sealed class Swarmer : Part
{
    public int ExtraBonus { get; set; }

    // 打 target 時加多少：自己要在牠旁邊；target 那一格與周圍每一格，有別隻會圍攻又對牠敵對的算 1，第二隻起才加
    public int BonusAgainst(GameObject target)
    {
        if (target.Zone is not { } zone || zone != Parent.Zone || zone.World?.Game is not { } game) return 0;
        if (Math.Max(Math.Abs(target.X - Parent.X), Math.Abs(target.Y - Parent.Y)) > 1) return 0;
        var others = zone.Creatures.Where(o => o != Parent && !o.IsDead && o.HasPart<Swarmer>()
                && Math.Max(Math.Abs(target.X - o.X), Math.Abs(target.Y - o.Y)) <= 1 && game.AttitudeOf(o, target) == Attitude.Hostile
                && (o.X, o.Y) != (Parent.X, Parent.Y)).ToList();
        var extra = others.Select(o => o.GetPart<Swarmer>()!.ExtraBonus).DefaultIfEmpty().Max();
        return Math.Max(0, others.Select(o => (o.X, o.Y)).Distinct().Count() - 1) + extra;
    }
}

// 保持距離（照 Qud 的 AITryKeepDistance）：生命過半時，不相鄰就不靠近，反而逃 1～2 回合
public sealed class KeepDistance : Part
{
    public bool Healthy => Parent.GetStat(Stats.Hitpoints) is { } hp && hp.Value * 2 > hp.BaseValue;
}
