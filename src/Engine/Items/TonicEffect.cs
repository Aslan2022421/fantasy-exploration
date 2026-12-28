namespace FantasyExploration.Engine;

// 藥效（照 Qud 的 ITonicEffect）：同時有兩種以上會過量（GameState.Potions.cs）。同一種可以有好幾份，各自倒數；要合併的自己寫 Merge。
// 自己倒數：輪到牠時先做事再少 1 回合，剩 5 回合的就剛好做 5 次。交給共用的倒數會先扣再做，少做一次
public abstract class TonicEffect : Effect, IHandle<TurnStartingEvent>
{
    public override EffectKind Kind => EffectKind.Metabolic;
    public override bool CountsDown => false;
    public override string EndText => $"身上的{Name}藥效退了。";

    // 一種藥的效果與持續幾回合；古神漿是喝下就給，沒有效果（null）
    public static TonicEffect? Of(TonicKind kind, Random rng) => kind switch
    {
        TonicKind.Salve => new SalveEffect { Duration = 5 },
        TonicKind.Ubernostrum => new UbernostrumEffect { Duration = 10 },
        TonicKind.Blaze => new BlazeEffect { Duration = rng.Next(41, 51) },
        TonicKind.HulkHoney => new HulkHoneyEffect { Duration = rng.Next(41, 51) },
        TonicKind.Skulk => new SkulkEffect { Duration = rng.Next(1001, 1201) },
        TonicKind.Rubbergum => new RubbergumEffect { Duration = rng.Next(41, 51) },
        _ => null,
    };

    // 每次輪到自己
    protected virtual void Tick(Random rng) { }

    // 過量時怎麼樣；預設是藥效馬上結束
    public virtual void Overdose(Random rng) => Parent.RemoveEffect(this);

    public bool HandleEvent(TurnStartingEvent e)
    {
        Tick(e.Rng);
        // Tick 裡藥效可能已經自己結束
        if (Parent.IsDead || !Parent.Parts.Contains(this)) return true;
        if (Duration != Indefinite && --Duration <= 0) Parent.RemoveEffect(this);
        return true;
    }
}

// 每回合回血：等級 × 0.9 進位，至少 5；中毒、生病時減半（GameObject.Heal）
public abstract class HealingTonicEffect : TonicEffect
{
    public static int AmountFor(int level) => Math.Max(5, (int)Math.Ceiling(0.9 * level));

    public override string Details => $"每回合回復 {AmountFor(Parent.Stat(Stats.Level, 1))} 點生命。";

    protected override void Tick(Random rng) => Parent.Heal(AmountFor(Parent.Stat(Stats.Level, 1)));
}

public sealed class SalveEffect : HealingTonicEffect
{
    public override string Name => "癒傷藥水";
    public override string StartText => "的傷口開始癒合。";
    public override EffectMark? Mark => new("+", DfColor.White);
}

// 結束時（過量提早結束也一樣）連流血、中毒、生病一起清掉
public sealed class UbernostrumEffect : HealingTonicEffect
{
    public override string Name => "回春靈藥";
    public override string Details => base.Details + "藥效結束時止住流血、解毒、治好病。";
    public override string StartText => "全身充滿生命力。";
    public override EffectMark? Mark => new("+", DfColor.LightGreen);

    public override void OnRemove() => Parent.RemoveEffects(e => e is BleedingEffect or PoisonedEffect or IllEffect);
}
