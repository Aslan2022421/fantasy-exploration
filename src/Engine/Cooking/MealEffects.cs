namespace FantasyExploration.Engine;

// 吃了煮的東西得到的效果：到明顯疲勞為止（Fatigue 拿掉），吃了下一餐有新的效果就換掉（Cooking）
public abstract class CookedEffect : Effect
{
    // 加成到什麼時候，寫在效果後面
    public const string Until = "到明顯疲勞為止";

    public override bool CountsDown => false;

    // 每次累積的自然回血變多少
    public virtual int Healed(int gain) => gain;

    // 各處拿 BaseValue 當生命上限，所以直接改它，拿掉時退回
    protected void RaiseHitpoints(int amount) => Parent.GetStat(Stats.Hitpoints)!.BaseValue += amount;

    protected void LowerHitpoints(int amount)
    {
        if (amount == 0 || Parent.GetStat(Stats.Hitpoints) is not { } hp) return;
        // 多出來的生命先扣掉，活著的不會因此死掉；死活要在改上限之前看
        var alive = !Parent.IsDead;
        hp.BaseValue -= amount;
        if (alive) hp.Penalty = Math.Clamp(hp.Penalty - amount, 0, Math.Max(0, hp.BaseValue - 1));
    }
}

public enum MealBonus { Hitpoints, Perception, MoveSpeed, Speed, Attribute, Healing, ToHit }

// 特別好吃的一餐（照 Qud 的 BasicCookingEffect_*）；心靈護甲那一種我們沒有，換成感知（自訂）
public sealed class MealEffect : CookedEffect
{
    public MealBonus Which { get; set; }

    // 隨機一項屬性時是哪一項；生命那種記著加了多少
    public int Roll { get; set; }

    public override string Name => "好吃的一餐";
    public override int ToHit => Which == MealBonus.ToHit ? 1 : 0;
    public override int Healed(int gain) => Which == MealBonus.Healing ? (int)Math.Round(gain * 1.1, MidpointRounding.AwayFromZero) : gain;

    public override string Details => Which switch
    {
        MealBonus.Hitpoints => $"生命上限 +{Roll}。",
        MealBonus.Perception => "感知 +1。",
        MealBonus.MoveSpeed => "移動速度 +6%。",
        MealBonus.Speed => "迅捷 +3%。",
        MealBonus.Attribute => $"{GameState.Attributes[Roll].Name} +1。",
        MealBonus.Healing => "自然回血快 10%。",
        _ => "命中 +1。",
    };

    private int Percent(string stat, double percent) => Math.Max(1, (int)Math.Round(Parent.Stat(stat) * percent / 100));

    public override void OnApply()
    {
        switch (Which)
        {
            case MealBonus.Hitpoints:
                Roll = Math.Max(1, (int)Math.Round(Parent.GetStat(Stats.Hitpoints)!.BaseValue * 0.1));
                RaiseHitpoints(Roll);
                break;
            case MealBonus.Perception: Shift(Stats.Perception, 1); break;
            case MealBonus.MoveSpeed: Shift(Stats.MoveSpeed, Percent(Stats.MoveSpeed, 6)); break;
            case MealBonus.Speed: Shift(Stats.Speed, Percent(Stats.Speed, 3)); break;
            case MealBonus.Attribute: Shift(GameState.Attributes[Roll].Stat, 1); break;
        }
    }

    public override void OnRemove()
    {
        if (Which == MealBonus.Hitpoints) LowerHitpoints(Roll);
    }
}

// 用材料煮的一餐：每種材料的效果合在一起（照 Qud 的 ProceduralCookingEffect.CreateJustUnits）。沒有的那幾項是 0
public sealed class IngredientMealEffect : CookedEffect, IHandle<SavingThrowEvent>
{
    // 生命上限多幾 %（CookingDomainHP_UnitHP，10～15），以及實際加了幾點
    public int HitpointsPercent { get; set; }
    public int Hitpoints { get; set; }

    // 自然回血快幾 %（CookingDomainRegenLowtier_RegenerationUnit，10～15）
    public int Healing { get; set; }

    // 抵抗流血加多少（CookingDomainRegenLowtier_BleedResistUnit，8～12）
    public int BleedingSave { get; set; }

    // 疲勞增加慢一半（Fatigue）
    public bool LessFatigue { get; set; }

    public override string Name => "用材料煮的一餐";
    public override int Healed(int gain) => (gain * (100 + Healing) + 99) / 100;

    public override string Details => string.Join("、", new[]
    {
        HitpointsPercent > 0 ? $"生命上限 +{HitpointsPercent}%（{Hitpoints} 點）" : "",
        Healing > 0 ? $"自然回血 +{Healing}%" : "",
        BleedingSave > 0 ? $"抵抗流血 +{BleedingSave}" : "",
        LessFatigue ? "疲勞增加慢一半" : "",
    }.Where(s => s != "")) + $"，{Until}。";

    // 加成幾 %、抵抗流血加多少，都是從最少到最多抽
    public const int LeastPercent = 10, MostPercent = 15, LeastBleedingSave = 8, MostBleedingSave = 12;

    public static int RollPercent(Random rng) => rng.Next(LeastPercent, MostPercent + 1);

    // best 是照食譜煮的：每一項固定拿最高值；寒地漿果照舊兩種給一種（R35）
    public static IngredientMealEffect From(IEnumerable<string> kinds, Random rng, bool best = false)
    {
        int Percent() => best ? MostPercent : RollPercent(rng);
        var meal = new IngredientMealEffect();
        foreach (var kind in kinds)
            switch (kind)
            {
                case Ingredient.HP: meal.HitpointsPercent = Percent(); break;
                // 兩種給一種
                case Ingredient.Regen when rng.Next(2) == 0: meal.BleedingSave = best ? MostBleedingSave : rng.Next(LeastBleedingSave, MostBleedingSave + 1); break;
                case Ingredient.Regen: meal.Healing = Percent(); break;
                case Ingredient.LessFatigue: meal.LessFatigue = true; break;
            }
        return meal;
    }

    public override void OnApply()
    {
        Hitpoints = (HitpointsPercent * Parent.GetStat(Stats.Hitpoints)!.BaseValue + 99) / 100;
        RaiseHitpoints(Hitpoints);
    }

    public override void OnRemove() => LowerHitpoints(Hitpoints);

    public bool HandleEvent(SavingThrowEvent e)
    {
        if (e.Defender == Parent && e.Vs == "Bleeding") e.Roll += BleedingSave;
        return true;
    }
}
