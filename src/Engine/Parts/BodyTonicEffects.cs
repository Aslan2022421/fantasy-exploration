namespace FantasyExploration.Engine;

// 改變身體的藥：蠻力蜜、夜行藥水、韌膠藥水（照 Qud 的 HulkHoney_Tonic、Skulk_Tonic、Rubbergum_Tonic 純種人那一欄）

// 蠻力蜜：力氣變大、生命上限暫時變高、不會害怕，但一直慢慢耗生命。又喝取較久的
public sealed class HulkHoneyEffect : TonicEffect, IHandle<CanApplyEffectEvent>
{
    // 多了幾點生命上限；記著才能照數收回，中途升級也不會算錯
    public int BonusHitpoints { get; set; }

    // 還沒扣到 1 點的零頭
    public double Loss { get; set; }

    public override string Name => "蠻力蜜";
    public override string Details => $"力量 +9、生命上限 +{BonusHitpoints}、移動速度 -25，不會恐懼。每回合耗掉生命上限的 1%，不會因此死掉。";
    public override string StartText => "的肌肉鼓了起來。";
    public override EffectMark? Mark => new("!", DfColor.LightGreen);

    public override bool Merge(GameObject target)
    {
        target.RemoveEffects(e => e is TerrifiedEffect);
        if (target.GetEffect<HulkHoneyEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        return false;
    }

    // 生命上限就是基礎值（畫面、傷勢都看它），所以直接加在基礎值，不用 Shift
    public override void OnApply()
    {
        Shift(Stats.Strength, 9);
        Shift(Stats.MoveSpeed, -25);
        if (Parent.GetStat(Stats.Hitpoints) is not { } hp) return;
        BonusHitpoints = 3 * Parent.Stat(Stats.Level, 1);
        hp.BaseValue += BonusHitpoints;
    }

    // 上限收回時，傷比新的上限還重的留 1 點：生命掉到 0 以下卻沒有經過死亡，會變成死不了也動不了
    public override void OnRemove()
    {
        if (Parent.GetStat(Stats.Hitpoints) is not { } hp) return;
        var dead = Parent.IsDead;
        hp.BaseValue -= BonusHitpoints;
        if (!dead) hp.Penalty = Math.Min(hp.Penalty, Math.Max(0, hp.BaseValue + hp.Bonus - 1));
    }

    public bool HandleEvent(CanApplyEffectEvent e) => e.Effect is not TerrifiedEffect;

    protected override void Tick(Random rng)
    {
        if (Parent.GetStat(Stats.Hitpoints) is not { } hp) return;
        Loss += hp.BaseValue * 0.01;
        var hurt = Math.Min(hp.Value - 1, (int)Loss);
        if (hurt <= 0) return;
        Loss -= hurt;
        Damage.Deal(Parent, hurt, null, new[] { DamageTags.Unavoidable }, null,
            dealt => { if (dealt > 0) Parent.Say($"{Parent.Name}因為{Name}受到 {dealt} 點傷害。", badFor: true); });
    }

    // 過量：藥效還在，剩下的時間都混亂
    public override void Overdose(Random rng) => Parent.ApplyEffect(new ConfusedEffect { Duration = Duration, Level = 1 });
}

// 夜行藥水：夜裡、地下又快又靈活，地表的白天相反；看得到黑暗裡的東西。又喝時間相加
public sealed class SkulkEffect : TonicEffect
{
    public const int DarkSight = 8;

    public override string Name => "夜行藥水";
    public override string Details => $"夜間與地下移動速度 +40%、敏捷 +4；地表的白天移動速度 -20%、敏捷 -3。黑暗中看得到 {DarkSight} 格。";
    public override string StartText => "的瞳孔放大了。";
    public override EffectMark? Mark => new("|", DfColor.DarkGray);

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<SkulkEffect>() is not { } old) return true;
        old.Duration += Duration;
        return false;
    }

    public override void OnApply()
    {
        Adjust();
        if (!Parent.HasPart<LightSource>()) Parent.AddPart(new LightSource { Radius = DarkSight, Darkvision = true });
        Parent.FindGame()?.SightChanged(Parent);
    }

    public override void OnRemove()
    {
        if (Parent.GetPart<LightSource>() is { Darkvision: true } sight) Parent.RemovePart(sight);
        Parent.FindGame()?.SightChanged(Parent);
    }

    // 天亮天黑、上下樓都會變，每次輪到自己重算
    protected override void Tick(Random rng) => Adjust();

    private void Adjust()
    {
        if (Parent.Zone is not { } zone || Parent.FindGame() is not { } game || Parent.GetStat(Stats.MoveSpeed) is not { } speed) return;
        var daylight = zone.Z <= Zone.SurfaceZ && game.Now.IsDay;
        Unshift();
        Shift(Stats.MoveSpeed, speed.BaseValue * (daylight ? -20 : 40) / 100);
        Shift(Stats.Agility, daylight ? -3 : 4);
    }

    public override void Overdose(Random rng)
    {
        base.Overdose(rng);
        Parent.ApplyEffect(new BlindEffect { Duration = rng.Next(21, 31) });
    }
}

// 韌膠藥水：身體變得有彈性，不怕電、耐敲、耐摔、容易掙脫，但護甲值少 1、流血難止住
public sealed class RubbergumEffect : TonicEffect, IHandle<SavingThrowEvent>, IHandle<BeforeApplyDamageEvent>, IHandle<EnteredCellEvent>
{
    public const int SaveBonus = 5, TripPercent = 35;

    // 過量了：走路會跌倒
    public bool Overdosed { get; set; }

    public override string Name => "韌膠藥水";
    public override string Details => "抗電 +100、抗寒 +50、護甲值 -1。掙脫束縛的抵抗 +5，止血的抵抗 -5。鈍擊與墜落只受四分之一的傷害。"
        + (Overdosed ? $"每走一格有 {TripPercent}% 會倒地。" : "");
    public override string StartText => "的皮膚皺縮起來。";
    public override EffectMark? Mark => new("O", DfColor.Red);

    public override void OnApply()
    {
        Shift(Stats.ElectricResistance, 100);
        Shift(Stats.ColdResistance, 50);
        Shift(Stats.AV, -1);
    }

    public bool HandleEvent(SavingThrowEvent e)
    {
        if (e.Defender != Parent) return true;
        if (e.Vs is "Stuck" or "Immobilization") e.Roll += SaveBonus;
        else if (e.Vs == "Bleeding") e.Roll -= SaveBonus;
        return true;
    }

    // 近戰的傷害沒有寫是哪一類，鈍器看武器藍圖的標籤 Blunt
    public bool HandleEvent(BeforeApplyDamageEvent e)
    {
        if (e.Tags.Contains(DamageTags.Blunt) || e.Tags.Contains(DamageTags.Falling) || e.Tags.Contains(DamageTags.Collision)
            || e.Weapon?.BlueprintTag(DamageTags.Blunt) != null) e.Damage /= 4;
        return true;
    }

    public bool HandleEvent(EnteredCellEvent e)
    {
        if (Overdosed && e.Rng is { } rng && rng.Next(100) < TripPercent) Parent.ApplyEffect(new ProneEffect());
        return true;
    }

    public override void Overdose(Random rng)
    {
        if (Overdosed) return;
        Overdosed = true;
        Parent.Say($"{Parent.Name}的皮膚開始扭曲變形。", badFor: true);
    }
}
