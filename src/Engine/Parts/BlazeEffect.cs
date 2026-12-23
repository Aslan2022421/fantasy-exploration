namespace FantasyExploration.Engine;

// 熾血藥水（照 Qud 的 Blaze_Tonic）：變快、不怕火，但要一直移動。站著不動體熱會升高，到燃點藥效就燒光。
// 遊戲沒有體溫，體熱由這個效果自己記；原地攻擊也算沒動
public sealed class BlazeEffect : TonicEffect, IHandle<BeforeApplyDamageEvent>, IHandle<DealingDamageEvent>
{
    public const int FlamePoint = 350;
    private const int StandingHeat = 120, MovingCool = 20, WarmBody = 45;

    public int Heat { get; set; } = 25;

    // 上一次輪到自己時站在哪裡；剛喝下還沒記，喝藥的那一次行動不算站著
    public string LastSpot { get; set; } = "";

    public override string Name => "熾血藥水";
    public override string Details => $"迅捷 +20、抗熱 +100、抗寒 -50，不受火與熱的傷害，自己造成的火與熱的傷害多四分之一。要一直移動，體熱到 {FlamePoint} 藥效就沒了（現在 {Heat}）。";
    public override string StartText => "渾身發熱。";
    public override EffectMark? Mark => new("!", DfColor.LightRed);

    public override void OnApply()
    {
        Shift(Stats.Speed, 20);
        Shift(Stats.HeatResistance, 100);
        Shift(Stats.ColdResistance, -50);
    }

    protected override void Tick(Random rng)
    {
        // 世界地圖上趕路時，走一格算好幾次行動，都算在移動
        var spot = Parent.Zone is { IsWorldMap: false } zone ? $"{zone.Id} {Parent.X},{Parent.Y}" : "";
        if (spot != "" && spot == LastSpot) Heat += StandingHeat;
        else if (Heat > WarmBody) Heat -= MovingCool;
        LastSpot = spot;
        if (Heat >= FlamePoint) Parent.RemoveEffect(this);
    }

    public override void Overdose(Random rng)
    {
        base.Overdose(rng);
        Parent.ApplyEffect(new BurningEffect { Duration = 5 });
    }

    private static bool IsHot(IReadOnlySet<string> tags) => tags.Contains(DamageTags.Fire) || tags.Contains(DamageTags.Heat);

    public bool HandleEvent(BeforeApplyDamageEvent e)
    {
        if (!IsHot(e.Tags)) return true;
        e.Damage = 0;
        return false;
    }

    public bool HandleEvent(DealingDamageEvent e)
    {
        if (IsHot(e.Tags)) e.Damage = (int)Math.Ceiling(e.Damage * 1.25);
        return true;
    }
}

// 著火：每次輪到自己受 1d6 火焰傷害。又著火取較久的
public sealed class BurningEffect : WoundEffect, IHandle<TurnStartingEvent>
{
    public const string DamageDice = "1d6";

    public override string Name => "著火";
    public override string Details => $"每回合受 {DamageDice} 點火焰傷害。";
    public override string StartText => "著火了！";
    public override string EndText => "身上的火熄了。";
    public override EffectKind Kind => EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("^", DfColor.LightRed);
    public override bool CountsDown => false;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<BurningEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        return false;
    }

    public bool HandleEvent(TurnStartingEvent e)
    {
        Hurt(Dice.Roll(DamageDice, e.Rng), "著火", DamageTags.Fire);
        if (!Parent.IsDead && Duration != Indefinite && --Duration <= 0) Parent.RemoveEffect(this);
        return true;
    }
}
