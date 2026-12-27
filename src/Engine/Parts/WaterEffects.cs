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

    // 照腳下的水深換成該有的那一種；生物到了新的一格、放進世界、每回合結束時呼叫。
    // 不會游泳的生物在深水裡另外掛溺水倒數（G13），離開深水就解除、下次重新算
    internal static void Sync(GameObject o)
    {
        if (o.Zone is not { } zone) return;
        var depth = o.Swims || o.Rooted || o.IsDead ? 0 : zone.WaterDepth(o.X, o.Y);
        var (swim, wade) = (depth >= LiquidVolume.SwimmingDepth, depth is >= LiquidVolume.WadingDepth and < LiquidVolume.SwimmingDepth);
        if (!swim && o.GetEffect<SwimmingEffect>() is { } swimming) o.RemoveEffect(swimming);
        if (!wade && o.GetEffect<WadingEffect>() is { } wading) o.RemoveEffect(wading);
        if (swim && !o.HasEffect<SwimmingEffect>()) o.ApplyEffect(new SwimmingEffect());
        if (wade && !o.HasEffect<WadingEffect>()) o.ApplyEffect(new WadingEffect());
        if (swim && !o.Swims && !o.HasEffect<DrowningEffect>()) o.ApplyEffect(new DrowningEffect());
        if ((!swim || o.Swims) && o.GetEffect<DrowningEffect>() is { } drowning) o.RemoveEffect(drowning);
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

// 溺水（G13）：不會游泳的生物在深水裡連續待滿 20 回合就溺死；離開深水就解除、重新計算。
// 開始時（冒險者）說還剩幾回合，剩 3 回合時警告；掉進深水會停下自動走路。
public sealed class DrowningEffect : Effect, IHandle<EndTurnEvent>
{
    public const int Turns = 20, WarnAt = 3;

    public int TurnsLeft { get; set; } = Turns;

    public override string Name => "溺水";
    public override string Details => $"在深水裡待滿 {Turns} 回合會溺死；還剩 {TurnsLeft} 回合。";
    public override EffectKind Kind => EffectKind.Respiratory | EffectKind.Negative;
    public override bool CountsDown => false;

    // 溺死之前來不來得及走這麼多步：游泳慢，一步常常不只一回合
    public bool CanSwim(int steps) => steps * (long)ActionManager.MoveCost(Parent.Stat(Stats.MoveSpeed, 100)) < TurnsLeft * (long)ActionManager.ActionCost;

    public override void OnApply()
    {
        if (!Parent.HasTag("Player")) return;
        Parent.FindGame()?.Log.Add($"水深過頂，還剩 {TurnsLeft} 回合就會溺死。");
        if (Parent.FindGame() is { AutoRunning: true } game) game.InterruptAuto("你掉進深水");
    }

    public bool HandleEvent(EndTurnEvent e)
    {
        var game = Parent.FindGame();
        if (Parent.IsDead || Parent.Swims || Parent.Zone is not { } zone || !zone.IsDeep(Parent.X, Parent.Y)) return true;
        if (--TurnsLeft > 0)
        {
            if (Parent.HasTag("Player") && TurnsLeft == WarnAt) game?.Warn("快要溺水", $"還剩 {TurnsLeft} 回合就會溺死！");
            return true;
        }
        if (Parent.HasTag("Player")) game?.Log.Add("你沉進水裡，溺死了。");
        else if (game != null && game.Zone == zone && game.Visible[Parent.X, Parent.Y]) game.Log.Add($"{Parent.Name}在水裡溺死了。");
        Damage.Deal(Parent, 1_000_000, null, new[] { DamageTags.Unavoidable });
        return true;
    }
}
