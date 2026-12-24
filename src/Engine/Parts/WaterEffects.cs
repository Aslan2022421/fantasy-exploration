namespace FantasyExploration.Engine;

// 涉水與游泳（照 Qud 的 Wading、Swimming）：站在淺水裡移動速度 -20，深水 -50；離開水就沒了。
// WaterOnly、Swims 的生物不受影響。不算負面效果，自動走路不會因此停下
public abstract class WaterEffect : Effect, IHandle<EndTurnEvent>
{
    protected WaterEffect() => Duration = Indefinite;

    protected abstract int Slow { get; }
    public override string Details => $"移動速度 -{Slow}。";
    public override bool CountsDown => false;
    public override void OnApply() => Shift(Stats.MoveSpeed, -Slow);

    // 腳下的水可能乾了、變深了
    public bool HandleEvent(EndTurnEvent e)
    {
        Sync(Parent);
        return true;
    }

    // 照腳下的水深換成該有的那一種；生物到了新的一格、放進世界、每回合結束時呼叫
    internal static void Sync(GameObject o)
    {
        if (o.Zone is not { } zone) return;
        var depth = o.Swims || o.Rooted || o.IsDead ? 0 : zone.WaterDepth(o.X, o.Y);
        var (swim, wade) = (depth >= LiquidVolume.SwimmingDepth, depth is >= LiquidVolume.WadingDepth and < LiquidVolume.SwimmingDepth);
        if (!swim && o.GetEffect<SwimmingEffect>() is { } swimming) o.RemoveEffect(swimming);
        if (!wade && o.GetEffect<WadingEffect>() is { } wading) o.RemoveEffect(wading);
        if (swim && !o.HasEffect<SwimmingEffect>()) o.ApplyEffect(new SwimmingEffect());
        if (wade && !o.HasEffect<WadingEffect>()) o.ApplyEffect(new WadingEffect());
    }
}

// 開始時的一句只寫冒險者的（Qud 也只寫玩家）
public sealed class WadingEffect : WaterEffect
{
    protected override int Slow => 20;
    public override string Name => "涉水";
    public override string StartText => Parent.HasTag("Player") ? "涉水前進。" : "";
    public override EffectMark? Mark => new("α", DfColor.Blue);
}

public sealed class SwimmingEffect : WaterEffect
{
    protected override int Slow => 50;
    public override string Name => "游泳";
    public override string StartText => Parent.HasTag("Player") ? "開始游泳。" : "";
    public override EffectMark? Mark => new("α", DfColor.LightBlue);
}
