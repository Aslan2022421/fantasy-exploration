namespace FantasyExploration.Engine;

// 椅子（照 Qud 的 Chair）：坐下、站起來各花一個動作（GameState.Sit、StandFromChair）。
// Level 越高坐著回血越快，一般椅子是 0；壞了算 -1（Qud 的 LevelWhenDisabled），已經坐著的不會因此站起來
public sealed class Chair : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string SitOn = "SitOnChair", StandUp = "StandUpFromChair";
    public const int BrokenLevel = -1;

    public int Level { get; set; }

    // 上次是第幾回合有人要來坐；50 回合內不給別人（GameState.VillageLife）
    public int LastIdleUsed { get; set; } = -GameState.IdleReuse;
    internal void IdleUsed(int turn) => LastIdleUsed = turn;

    public int EffectiveLevel => Parent.IsBroken ? BrokenLevel : Level;

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(e.Game.Player.GetEffect<SittingEffect>()?.Seat == Parent
            ? new ObjectAction(StandUp, 'S', "站起來") { Default = 10, Use = true }
            : new ObjectAction(SitOn, 'S', "坐下") { Default = 10, Use = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == SitOn) e.Game.Sit(Parent);
        else if (e.Command == StandUp) e.Game.StandFromChair();
        return true;
    }
}

// 坐著（照 Qud 的 Sitting）：閃避值 -6，每 10 減椅子等級回合多回 1 點生命；要走開先站起來，多花一個動作
public sealed class SittingEffect : Effect, IHandle<EndTurnEvent>
{
    public SittingEffect() => Duration = Indefinite;

    // 椅子在哪一格
    public int ChairX { get; set; }
    public int ChairY { get; set; }
    public int HealTurns { get; set; }

    public override string Name => "坐著";
    public override string Details => "閃避值 -6，生命回復得快一點。走開前要先花一個動作站起來。";
    public override string EndText => "站起來了。";
    public override EffectKind Kind => EffectKind.Removable;
    public override bool CountsDown => false;

    // 坐的那張椅子；人已經不在那一格、椅子不在了是 null
    public GameObject? Seat => (Parent.X, Parent.Y) == (ChairX, ChairY)
        ? Parent.Zone?.ObjectsAt(ChairX, ChairY).FirstOrDefault(o => o.HasPart<Chair>()) : null;

    protected override bool Fits(GameObject target) => !target.HasEffect<SittingEffect>();

    public override void OnApply() => Shift(Stats.DV, -6);

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Seat?.GetPart<Chair>() is not { } chair || ++HealTurns < 10 - chair.EffectiveLevel) return true;
        HealTurns = 0;
        Parent.Heal(1);
        return true;
    }

    // 走開、倒地：站起來多花一個動作（Qud 的 Sitting 聽 LeaveCell 與 BodyPositionChanged）
    internal void StandUp()
    {
        Parent.GetStat(Stats.Energy)!.BaseValue -= ActionManager.ActionCost;
        Parent.RemoveEffect(this);
    }
}
