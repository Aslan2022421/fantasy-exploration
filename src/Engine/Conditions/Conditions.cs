namespace FantasyExploration.Engine;

// 不能行動與站不穩的狀態（U1，出處：本機 Qud 2.0.213 的 XRL.World.Effects 同名類別）。
// 地圖記號的字與顏色照各類別的 Render

// 昏迷（Stun）：掛上時丟掉這一次行動；每次輪到自己先擲體質，過了立刻醒而且這次能動，沒過就跳過、剩餘少 1。
// 又中一次：時間相加、難度取高
public sealed class StunEffect : Effect, IHandle<TurnStartingEvent>
{
    public int SaveTarget { get; set; } = 15;

    public override string Name => "昏迷";
    public override string Details => "不能行動，閃避值當 0。每次輪到自己都有機會醒來。";
    public override string StartText => "昏迷了！";
    public override string EndText => "清醒過來了。";
    public override EffectKind Kind => EffectKind.Mental | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("!", DfColor.LightCyan);
    public override bool CountsDown => false;
    public override bool BlocksAction => true;
    public override bool ZeroesDodge => true;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<StunEffect>() is not { } old) return true;
        old.Duration += Duration;
        old.SaveTarget = Math.Max(old.SaveTarget, SaveTarget);
        return false;
    }

    public override void OnApply() => Parent.ForfeitTurn();

    public bool HandleEvent(TurnStartingEvent e)
    {
        if (SavingThrow.Make(Parent, Stats.Constitution, SaveTarget, e.Rng, vs: "Stun")) Parent.RemoveEffect(this);
        else if (Duration != Indefinite) Duration--;
        return true;
    }
}

// 麻痺（Paralyzed）：沒有豁免，等時間到；又中取較久的
public sealed class ParalyzedEffect : Effect
{
    public override string Name => "麻痺";
    public override string Details => "不能行動，閃避值當 0。";
    public override string StartText => "麻痺了！";
    public override string EndText => "又能動了。";
    public override EffectKind Kind => EffectKind.Movement | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("X", DfColor.LightCyan);
    public override bool BlocksAction => true;
    public override bool ZeroesDodge => true;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<ParalyzedEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        return false;
    }
}

// 力竭（Exhausted）：不能行動，閃避值不變；剩幾回合就跳過幾次。Qud 可以同時掛好幾個、各自倒數，等於取較久的
public sealed class ExhaustedEffect : Effect, IHandle<TurnStartingEvent>
{
    public override string Name => "力竭";
    public override string Details => "累得不能行動。";
    public override string StartText => "力竭了！";
    public override string EndText => "喘過氣來了。";
    public override EffectKind Kind => EffectKind.Mental | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("_", DfColor.LightCyan);
    public override bool CountsDown => false;
    public override bool BlocksAction => true;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<ExhaustedEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        return false;
    }

    public bool HandleEvent(TurnStartingEvent e)
    {
        if (Duration != Indefinite) Duration--;
        return true;
    }
}

// 暈眩（Dazed）：昏迷中不倒數；已經暈眩又中，改成昏迷 1 回合（難度 30），暈眩時間不變
public sealed class DazedEffect : Effect
{
    // 冒險者已經昏迷時不再延長（Qud 的 DontStunIfPlayer）
    public bool DontStunIfPlayer { get; set; }

    public override string Name => "暈眩";
    public override string Details => "敏捷 -4、智力 -4、移動速度 -10。再暈眩一次會昏迷。";
    public override string StartText => "暈眩了！";
    public override string EndText => "不再暈眩了。";
    public override EffectKind Kind => EffectKind.Mental | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("?", DfColor.Cyan);
    public override bool CountsDown => !Parent.HasEffect<StunEffect>();

    public override bool Merge(GameObject target)
    {
        if (!target.HasEffect<DazedEffect>()) return true;
        if (!DontStunIfPlayer || !target.HasTag("Player") || !target.HasEffect<StunEffect>()) target.ApplyEffect(new StunEffect { Duration = 1, SaveTarget = 30 });
        return false;
    }

    public override void OnApply()
    {
        Shift(Stats.Agility, -4);
        Shift(Stats.Intelligence, -4);
        Shift(Stats.MoveSpeed, -10);
    }
}

// 倒地（Prone）：不是自願的，下次輪到自己而且能動就自動站起，用掉那一次行動；攢好的能量不變（Qud 的 ForfeitTurn EnergyNeutral）。
// 自願躺下的（睡覺）走動時才站起，多花一個動作；冒險者睡醒另外處理（AsleepEffect.GetUp）。已經倒地、有 NoProne 標籤（沒有腳、扎根）的不會倒
public sealed class ProneEffect : Effect, IHandle<BeginTakeActionEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string StandUp = "BeStoodUp";

    // 站起來才結束，不倒數
    public ProneEffect() => Duration = Indefinite;

    public bool Voluntary { get; set; }

    public override string Name => Voluntary ? "躺著" : "倒地";
    public override string Details => "敏捷 -6、閃避值 -5、移動速度 -80。站起來要花一個動作。";
    public override string StartText => Voluntary ? "躺下了。" : "倒地了！";
    public override string EndText => "站起來了。";
    public override EffectKind Kind => Voluntary ? EffectKind.Movement : EffectKind.Movement | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("_", Voluntary ? DfColor.Cyan : DfColor.LightRed);
    public override bool CountsDown => false;

    protected override bool Fits(GameObject target) => !target.HasTag("NoProne") && !target.HasEffect<ProneEffect>();

    public override void OnApply()
    {
        // 倒地就不算坐著
        Parent.GetEffect<SittingEffect>()?.StandUp();
        Shift(Stats.Agility, -6);
        Shift(Stats.DV, -5);
        Shift(Stats.MoveSpeed, -80);
        Parent.FindGame()?.FellInLiquid(Parent);
    }

    // 站得起來：能行動，而且沒有走不開
    public bool HandleEvent(BeginTakeActionEvent e)
    {
        if (e.DryRun || Voluntary || !Parent.IsMobile) return true;
        Parent.RemoveEffect(this);
        return false;
    }

    // 倒著又自己站不起來的，旁邊的人可以把牠扶起來（字母、預設值照 Qud 的 BeStoodUp）
    public bool HandleEvent(GetActionsEvent e)
    {
        if (Parent != e.Game.Player && Parent.HasEffect<ImmobilizedEffect>()) e.Add(new ObjectAction(StandUp, 'S', "扶起") { Default = 100 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != StandUp) return true;
        e.Game.Log.Add($"你把{Parent.Name}扶起來。");
        Parent.RemoveEffect(this);
        e.Energy = ActionManager.ActionCost;
        return true;
    }

    // 躺著要走開：先站起來，多花一個動作（GameState.TryLeave 確定走得開之後才呼叫）
    internal void StandUpToWalk()
    {
        Parent.GetStat(Stats.Energy)!.BaseValue -= ActionManager.ActionCost;
        Parent.RemoveEffect(this);
    }

    // 不再是自願躺著：下次輪到自己就自動站起來
    internal void StandNextTurn() => Voluntary = false;

    // 站起來了，壓著他的東西也跟著鬆開（Qud 的 Immobilized.LinkedToProne）
    public override void OnRemove() => Parent.RemoveEffects(e => e is ImmobilizedEffect { LinkedToProne: true });
}
