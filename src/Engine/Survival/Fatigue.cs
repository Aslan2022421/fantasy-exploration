namespace FantasyExploration.Engine;

public enum FatigueStage { Fresh, Rested, Slight, Obvious, Severe, Extreme }

// 疲勞（規格見 design/plan/world.md「疲勞與休息」）：只有冒險者有，0～72000，醒著每回合加 20，跟迅捷無關；
// 睡著時停住，在營火旁休息時每回合減 180（1 小時 9000、8 小時 72000）。
// 重的狀態也有前面各階的影響。別枝只問現在哪個狀態、會不會怎樣，或叫它恢復；畫面只寫狀態的名字
public sealed class Fatigue : Part, IHandle<EndTurnEvent>, IHandle<DrankLiquidEvent>
{
    public const int Max = 72000, PerTurn = 20;
    public const int SlightAt = 18000, ObviousAt = 36000, SevereAt = 54000;

    // 吃一份、喝一口恢復多少
    public const int Bite = 1000;

    // 嚴重疲勞：移動速度少幾 %、每次攻擊幾 % 失手；極度疲勞：沒撐過去扣幾點生命
    public const int SlowPercent = 27, FumblePercent = 25, CollapseDamage = 2;

    // 營火旁休息每回合恢復多少；長休之前最多短休幾次
    public const int RestPerTurn = 180, MostShortRests = 2;

    public int Value { get; set; }

    // 上次長休之後短休過幾次
    public int ShortRests { get; set; }

    internal void TookShortRest() => ShortRests++;
    internal void LongRested() => ShortRests = 0;

    public FatigueStage Stage => Value switch
    {
        <= 0 => FatigueStage.Fresh, < SlightAt => FatigueStage.Rested, < ObviousAt => FatigueStage.Slight,
        < SevereAt => FatigueStage.Obvious, < Max => FatigueStage.Severe, _ => FatigueStage.Extreme,
    };

    public string StageName => NameOf(Stage);

    public static string NameOf(FatigueStage s) => s switch
    {
        FatigueStage.Fresh => "精力飽滿", FatigueStage.Rested => "精力充足", FatigueStage.Slight => "略感疲勞",
        FatigueStage.Obvious => "明顯疲勞", FatigueStage.Severe => "嚴重疲勞", _ => "極度疲勞",
    };

    // 明顯疲勞起：不會自然回血、不能走世界地圖
    internal static bool TooTired(GameObject o) => o.GetPart<Fatigue>() is { Stage: >= FatigueStage.Obvious };

    // 嚴重疲勞起：這一次攻擊失手了沒有
    public static bool Fumbles(GameObject o, Random rng) =>
        o.GetPart<Fatigue>() is { Stage: >= FatigueStage.Severe } && rng.Next(100) < FumblePercent;

    // 失手的傷害減半，至少 1 點
    public static int Fumbled(int damage) => Math.Max(1, damage / 2);

    public void Recover(int amount) => Add(-amount);

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.IsDead || Parent.FindGame() is not { } game || game.Player != Parent) return true;
        var spent = Stage == FatigueStage.Extreme;
        if (Parent.GetEffect<AsleepEffect>() is { } sleep)
        {
            if (sleep is { RestTurns: > 0, KeepsFatigue: false }) Recover(RestPerTurn);
        }
        else if (!Parent.HasTag(TestTags.NoFatigue))
        {
            Add(Parent.GetEffect<IngredientMealEffect>() is { LessFatigue: true } ? PerTurn / 2 : PerTurn);
            // 長休睡到一半就醒、還是太累：那一餐的加成沒了
            if (TooTired(Parent)) Parent.RemoveEffects(e => e is CookedEffect);
        }
        // 極度疲勞：上一回合就到頂了、這回合還沒恢復，擲 1d 體質，擲出 1 扣生命（照 Qud 的脫水）
        if (spent && Stage == FatigueStage.Extreme && e.Rng.Next(Math.Max(1, Parent.Stat(Stats.Constitution))) == 0)
            Damage.Deal(Parent, CollapseDamage, null, new[] { DamageTags.Exhaustion, DamageTags.Unavoidable });
        return true;
    }

    // 每種成分各送一次；水、酒、樹液才算，摻了別的照比例
    public bool HandleEvent(DrankLiquidEvent e)
    {
        if (e.Liquid is "Water" or "Wine" or "Cider" or "Beer" or "Sap") Recover(Bite * e.Permille / 1000);
        return true;
    }

    private void Add(int amount)
    {
        var before = Stage;
        Value = Math.Clamp(Value + amount, 0, Max);
        if (Stage == before) return;
        if (Parent.GetEffect<TiredEffect>() is { } old) Parent.RemoveEffect(old);
        // 累到明顯疲勞：餐點的加成沒了
        if (before < FatigueStage.Obvious && Stage >= FatigueStage.Obvious) Parent.RemoveEffects(e => e is CookedEffect);
        if (Stage >= FatigueStage.Obvious) Parent.ApplyEffect(new TiredEffect { Stage = Stage, Duration = Effect.Indefinite });
        if (Stage > before) Tell();
    }

    // 變累的時候說一聲：略感疲勞只寫一句，再上去跳視窗
    private void Tell()
    {
        if (Parent.FindGame() is not { } game) return;
        switch (Stage)
        {
            case FatigueStage.Slight: game.Log.Add("你有點累了。"); break;
            case FatigueStage.Obvious: game.Warn(StageName, "你很累了，傷口不會自己好，也走不了遠路。"); break;
            case FatigueStage.Severe: game.Warn(StageName, "你累得腳步沉重，攻擊時常常失手。"); break;
            case FatigueStage.Extreme: game.Warn(StageName, "你快撐不住了，再不休息會累死！"); break;
        }
    }
}

// 明顯疲勞以上掛在身上的狀態：讓玩家看得到有什麼影響，變慢也在這裡
public sealed class TiredEffect : Effect
{
    public FatigueStage Stage { get; set; } = FatigueStage.Obvious;

    public override string Name => Fatigue.NameOf(Stage);
    public override string Details => "不會自然回血，不能走世界地圖。"
        + (Stage >= FatigueStage.Severe ? $"移動速度 -{Fatigue.SlowPercent}%，攻擊有 {Fatigue.FumblePercent}% 機率失手（傷害減半，沒有附帶效果）。" : "")
        + (Stage >= FatigueStage.Extreme ? "每回合都可能扣生命。" : "");
    public override EffectKind Kind => EffectKind.Metabolic | EffectKind.Negative;
    public override bool CountsDown => false;

    public override void OnApply()
    {
        // 照基本值算：躺著時也可能換狀態，照當時的速度算，站起來就不對了
        if (Stage >= FatigueStage.Severe && Parent.GetStat(Stats.MoveSpeed) is { } speed) Shift(Stats.MoveSpeed, -speed.BaseValue * Fatigue.SlowPercent / 100);
    }
}
