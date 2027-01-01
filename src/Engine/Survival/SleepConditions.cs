namespace FantasyExploration.Engine;

// 睡著（出處：本機 Qud 2.0.213 的 Effects.Asleep）：不能行動、不能說話，閃避值 -12，打中牠的穿透 +4。
// 睡著時躺下（ProneEffect），醒來後還躺著，自己睡的走動時才站起；冒險者自己睡的，醒來就站著，被打醒的下一次行動先站起來（使用者定）。受傷就醒，暈眩 3～4 回合；旁邊的人可以叫醒牠，不暈眩。Voluntary 是自願睡的（冒險者睡床）；
// 不是自願的醒來後 3～5 回合不會再睡著
public sealed class AsleepEffect : Effect, IHandle<TookDamageEvent>, IHandle<EndTurnEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Wake = "WakeSleeper";

    public bool Voluntary { get; set; }

    // 睡在床上：床在 (BedX, BedY)，HealTurns 數到 Bed.TurnsPerHeal 就多回 1 點
    public bool OnBed { get; set; }
    public int BedX { get; set; }
    public int BedY { get; set; }
    public int HealTurns { get; set; }

    // 冒險者睡床鋪、在營火旁休息（GameState.CampRest）還剩幾回合，照遊戲時間倒數，跟迅捷無關；
    // 0 是照 Duration 倒數（輪到自己幾次）：村民睡覺、被弄睡著的
    public int RestTurns { get; set; }
    // 睡床鋪：疲勞停住，不恢復
    public bool KeepsFatigue { get; set; }
    public bool LongRest { get; set; }

    // 是被打醒的
    private bool hurt;

    public override string Name => "睡著";
    public override string Details => "不能行動，閃避值 -12，被打中時穿透 +4，箭一定閃不掉。受傷會醒來，還會暈眩一陣子。";
    public override string StartText => "睡著了。";
    public override string EndText => "醒來了。";
    public override EffectKind Kind => Voluntary ? EffectKind.Mental : EffectKind.Mental | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("z", DfColor.LightCyan);
    public override bool BlocksAction => true;
    public override int PenetrationTaken => 4;

    protected override bool Fits(GameObject target) => !target.HasEffect<AsleepEffect>();

    // 先躺下再睡著；睡著就忘了原本在追誰
    public override void OnApply()
    {
        Parent.ApplyEffect(new ProneEffect { Voluntary = Voluntary });
        Shift(Stats.DV, -12);
        if (!Voluntary) Parent.ForfeitTurn();
        if (Parent.GetPart<Brain>() is { } brain) brain.ForgetTargets();
    }

    public override void OnRemove()
    {
        if (!Voluntary) Parent.ApplyEffect(new WakefulEffect { Duration = Rng.Next(3, 6) });
        else if (Parent.HasTag("Player")) GetUp();
        if (Parent.FindGame() is { } game) Parent.GetPart<Brain>()?.StayUp((int)game.Actions.Turns + GameState.AwakeTurns);
    }

    // 當成被打倒在地的，下次輪到自己就自動站起；不是被打醒、身體也動得了的馬上站著
    private void GetUp()
    {
        if (Parent.GetEffect<ProneEffect>() is not { } prone) return;
        prone.StandNextTurn();
        if (!hurt && Parent.IsMobile) Parent.RemoveEffect(prone);
    }

    public bool HandleEvent(TookDamageEvent e)
    {
        hurt = true;
        Parent.RemoveEffect(this);
        Parent.ApplyEffect(new DazedEffect { Duration = Rng.Next(3, 5) });
        return true;
    }

    public bool HandleEvent(EndTurnEvent e)
    {
        // 這一回合稍早已經受傷醒來了
        if (Parent?.GetEffect<AsleepEffect>() != this) return true;
        if (OnBed && ++HealTurns >= Bed.TurnsPerHeal)
        {
            HealTurns = 0;
            Parent.Heal(1);
        }
        if (RestTurns > 0 && --RestTurns == 0)
        {
            if (LongRest) Parent.GetPart<Fatigue>()?.LongRested();
            // 時間到了馬上能動；等下一次輪到自己的話，迅捷低的會晚一兩回合才醒
            if (Parent.GetStat(Stats.Energy) is { } energy) energy.BaseValue = Math.Max(energy.BaseValue, ActionManager.ActionCost);
            Parent.RemoveEffect(this);
        }
        return true;
    }

    public bool HandleEvent(GetActionsEvent e)
    {
        if (Parent != e.Game.Player) e.Add(new ObjectAction(Wake, 'W', "叫醒") { Default = 100 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != Wake) return true;
        e.Game.Log.Add($"你把{Parent.Name}搖醒。");
        Parent.RemoveEffect(this);
        e.Energy = ActionManager.ActionCost;
        return true;
    }

    private Random Rng => Parent.FindGame()?.Actions.Rng ?? Random.Shared;
}

// 剛醒（Wakeful）：不會再被弄睡，自願睡的照樣可以。不顯示；又中一次時間相加
public sealed class WakefulEffect : Effect, IHandle<CanApplyEffectEvent>
{
    public override string Name => "";
    public override EffectKind Kind => EffectKind.Mental;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<WakefulEffect>() is not { } old) return true;
        old.Duration += Duration;
        return false;
    }

    public bool HandleEvent(CanApplyEffectEvent e) => e.Effect is not AsleepEffect { Voluntary: false };
}
