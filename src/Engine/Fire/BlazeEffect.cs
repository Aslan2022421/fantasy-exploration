namespace FantasyExploration.Engine;

// 熾血藥水（照 Qud 的 Blaze_Tonic）：變快、不怕火，但要一直移動。站著不動體溫會升高，到燃點藥效就結束，
// 體溫留著所以會真的燒起來；藥效中外來的加熱都擋掉。原地攻擊也算沒動
public sealed class BlazeEffect : TonicEffect, IHandle<BeforeApplyDamageEvent>, IHandle<DealingDamageEvent>
{
    private const int StandingHeat = 120, MovingCool = 20, WarmBody = 45;
    public const int OverdoseTemp = 550;

    // 上一次輪到自己時站在哪裡；剛喝下還沒記，喝藥的那一次行動不算站著
    public string LastSpot { get; set; } = "";

    public override string Name => "熾血藥水";
    // 體溫是內部數值，給玩家看的字不寫幾度
    public override string Details => "迅捷 +20、抗熱 +100、抗寒 -50，不受火與熱的傷害，自己造成的火與熱的傷害多四分之一。要一直移動，站著不動會越來越燙，太燙藥效就沒了。";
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
        var temperature = Thermal.Of(Parent);
        if (spot != "" && spot == LastSpot) Thermal.Change(Parent, StandingHeat);
        else if (temperature > WarmBody) Thermal.Change(Parent, -MovingCool);
        LastSpot = spot;
        if (Thermal.Of(Parent) >= Thermal.BurningAt) Parent.RemoveEffect(this);
    }

    // 過量：藥效結束，體溫至少 550，所以會燒起來
    public override void Overdose(Random rng)
    {
        base.Overdose(rng);
        if (Thermal.Of(Parent) < OverdoseTemp) Thermal.Change(Parent, OverdoseTemp - Thermal.Of(Parent));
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

// 著火：體溫 350 以上就會著火（Thermal 掛上、拿掉這個效果），每回合結束受火焰傷害、吃抗熱，護甲擋不了。
// 傷害照體溫超過 350 的量分六段。旁邊的人可以拍火，生物自己也會拍（GameState.Act）
public sealed class BurningEffect : WoundEffect, IHandle<EndTurnEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string BeatFire = "BeatFire";
    public const int BeatAmount = 100;

    // 著火的人淋雨時每回合降溫多少，跟拍火一樣（使用者定）
    public const int RainCool = 100;
    public const double HeatSpread = 0.035;

    public override string Name => "著火";
    public override string Details => "每回合結束受火焰傷害，身體涼下來就熄。";
    public override string StartText => "著火了！";
    public override string EndText => "身上的火熄了。";
    public override EffectKind Kind => EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("^", DfColor.LightRed);
    public override bool CountsDown => false;

    // 又著火不再多掛一個：體溫決定著不著火
    public override bool Merge(GameObject target) => target.GetEffect<BurningEffect>() is null;

    // 體溫超過 350 的量 0～100 是 1，101～300 是 1～2，301～500 是 2～3，501～700 是 3～4，701～900 是 4～5，更高是 5～6
    public static (int Min, int Max) DamageRange(int temperature) => (temperature - Thermal.BurningAt) switch
    {
        <= 100 => (1, 1),
        <= 300 => (1, 2),
        <= 500 => (2, 3),
        <= 700 => (3, 4),
        <= 900 => (4, 5),
        _ => (5, 6),
    };

    public static int RollDamage(int temperature, Random rng)
    {
        var (min, max) = DamageRange(temperature);
        return rng.Next(min, max + 1);
    }

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.IsDead) return true;
        // 這一回合的體溫：Thermal 已經先冷卻完了，用冷卻前的值算，剛好 350 度也會受傷再熄
        var temperature = Parent.GetPart<Thermal>() is { } thermal ? thermal.BeforeCool : Thermal.Of(Parent);
        if (temperature < Thermal.BurningAt)
        {
            Parent.RemoveEffect(this);
            return true;
        }
        Hurt(RollDamage(temperature, e.Rng), "著火", DamageTags.Fire);
        if (Parent.IsDead || Parent.Zone is not { } zone) return true;
        // 每回合加熱周圍 8 格的生物：（自己的體溫 − 5 − 對方的體溫）× 0.035，再乘對方的（100−抗熱）%；
        // 對方已經著火就不會因此降溫
        foreach (var (nx, ny) in GameState.Neighbors(Parent.X, Parent.Y))
            foreach (var c in zone.ObjectsAt(nx, ny).Where(o => o.IsCreature && o != Parent && !o.IsDead && !o.HasEffect<BurningEffect>()).ToList())
            {
                var delta = (int)((temperature - 5 - Thermal.Of(c)) * HeatSpread * Math.Max(0, 100 - c.Stat(Stats.HeatResistance)) / 100.0);
                if (delta != 0) Thermal.Change(c, delta);
            }
        if (Parent.FindGame()?.SkyAt(zone, Parent.X, Parent.Y) == Sky.Rain) Thermal.Cool(Parent, RainCool);
        if (Thermal.Of(Parent) < Thermal.BurningAt) Parent.RemoveEffect(this);
        return true;
    }

    // 幫旁邊著火的人拍火（右鍵選單）：花一個動作，體溫 −100；對方敵對而且能動時，1d20＋敏捷修正小於對方閃避值就拍空
    public bool HandleEvent(GetActionsEvent e)
    {
        if (Parent == e.Game.Player || Parent.IsDead || Parent.Zone != e.Game.Zone) return true;
        if (Math.Max(Math.Abs(Parent.X - e.Game.Player.X), Math.Abs(Parent.Y - e.Game.Player.Y)) > 1) return true;
        e.Add(new ObjectAction(BeatFire, 'B', "拍火") { Default = 10 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != BeatFire) return true;
        if (!Parent.HasEffect<BurningEffect>()) return true;
        var game = e.Game;
        var rng = game.Actions.Rng ?? Random.Shared;
        var missed = game.IsHostile(Parent) && !Parent.CannotAct
            && rng.Next(1, 21) + game.Player.StatMod(Stats.Agility) < Parent.DodgeValue;
        if (missed) Parent.Say($"你想拍熄{Parent.Name}身上的火，{Parent.Name}躲開了！", goodFor: true);
        else
        {
            Parent.Say($"你用手拍打{Parent.Name}身上的火！", goodFor: true);
            Thermal.Cool(Parent, BeatAmount);
        }
        e.Energy = ActionManager.ActionCost;
        return true;
    }
}
