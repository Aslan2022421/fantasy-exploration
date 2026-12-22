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

    public bool Hurt => Parent.GetStat(Stats.Hitpoints) is { } hp && hp.Penalty * 100 >= hp.BaseValue * (100 - Threshold);
}

// 保持距離（照 Qud 的 AITryKeepDistance）：生命過半時，不相鄰就不靠近，反而逃 1～2 回合
public sealed class KeepDistance : Part
{
    public bool Healthy => Parent.GetStat(Stats.Hitpoints) is { } hp && hp.Value * 2 > hp.BaseValue;
}
