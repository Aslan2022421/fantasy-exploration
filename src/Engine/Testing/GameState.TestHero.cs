namespace FantasyExploration.Engine;

// 能掛在冒險者身上的一種狀態；Timed 是要問幾回合的
public sealed record TestCondition(string Name, string Help, bool Timed, Func<GameState, int, Effect?> Make);

// 測試模式的「冒險者」：補滿、等級、屬性、食譜、掛上狀態
public sealed partial class GameState
{
    // 生命補滿，疲勞、不好的狀態都消除，體溫回到平常
    public void TestHeal()
    {
        if (PlayerDead) return;
        Player.GetPart<Fatigue>()?.Recover(Fatigue.Max);
        Thermal.Change(Player, Thermal.Normal - Thermal.Of(Player));
        Player.RemoveEffects(e => e.Kind.HasFlag(EffectKind.Negative));
        Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        CheckLowHpWarning();
        UpdateFov();
        Log.Add("測試：生命補滿，狀態都消除了。");
    }

    // 升 count 級：給剛好夠的經驗，得到的東西跟平常升級一樣
    public void TestLevelUp(int count)
    {
        if (!PlayerDead) AwardXp(XpForLevel(Level + count) - Xp);
    }

    public void TestAddXp(int amount)
    {
        if (!PlayerDead) AwardXp(amount);
    }

    public void TestAddPoints(int count) => Player.GetStat(Stats.AP)!.BaseValue += count;

    // 直接改成那個數字；生命上限跟著體質變
    public void TestSetAttribute(string stat, int value) => Player.ChangeBase(stat, value - Player.GetStat(stat)!.BaseValue);

    // 製造的配方與煮食的食譜全部學會
    public void TestLearnAll()
    {
        foreach (var r in Recipes.All) Learn(r);
        foreach (var d in CookbookRecipes.All) LearnDish(d);
        Log.Add("測試：配方與食譜全部學會了。");
    }

    // ---- 狀態 ----

    private static TestCondition Of(bool timed, Func<GameState, int, Effect> make, Effect sample) => new(sample.Name, sample.Details, timed, make);

    // 難度、傷害用各狀態自己的預設值；中毒照巨蜘蛛的（PoisonOnHit 3d3、等級 15）
    public static readonly IReadOnlyList<TestCondition> TestConditions = new[]
    {
        Of(true, (_, n) => new StunEffect { Duration = n }, new StunEffect()),
        Of(true, (_, n) => new ParalyzedEffect { Duration = n }, new ParalyzedEffect()),
        Of(true, (_, n) => new ExhaustedEffect { Duration = n }, new ExhaustedEffect()),
        Of(true, (_, n) => new DazedEffect { Duration = n }, new DazedEffect()),
        Of(false, (_, _) => new ProneEffect(), new ProneEffect()),
        Of(true, (_, n) => new StuckEffect { Duration = n }, new StuckEffect()),
        Of(false, (_, _) => new ImmobilizedEffect { Duration = Effect.Indefinite }, new ImmobilizedEffect()),
        Of(true, (_, n) => new ConfusedEffect { Duration = n }, new ConfusedEffect()),
        Of(true, (_, n) => new ShakenEffect { Duration = n }, new ShakenEffect()),
        Of(true, (_, n) => new ShamedEffect { Duration = n }, new ShamedEffect()),
        Of(true, (_, n) => new HobbledEffect { Duration = n }, new HobbledEffect()),
        Of(true, (_, n) => new BlindEffect { Duration = n }, new BlindEffect()),
        Of(true, (_, n) => new ShatterArmorEffect { Duration = n }, new ShatterArmorEffect()),
        Of(true, (g, n) => new TerrifiedEffect { Duration = n, AtX = g.Player.X, AtY = g.Player.Y }, new TerrifiedEffect()),
        Of(false, (_, _) => new BleedingEffect { Duration = Effect.Indefinite }, new BleedingEffect()),
        Of(true, (_, n) => new PoisonedEffect { Duration = n, DamageDice = "3d3", Level = 15 }, new PoisonedEffect { DamageDice = "3d3" }),
        Of(true, (_, n) => new IllEffect { Duration = n }, new IllEffect()),
        // 著火由體溫決定，加熱到燒得起來就會自己掛上
        new(new BurningEffect().Name, new BurningEffect().Details, false, (g, _) =>
        {
            Thermal.Change(g.Player, Thermal.BurningAt + 100 - Thermal.Of(g.Player));
            return null;
        }),
    };

    // 掛上去；不能行動的，時間照樣跑到能動為止
    public void TestAfflict(TestCondition condition, int turns)
    {
        if (PlayerDead) return;
        if (condition.Make(this, turns) is { } effect && !Player.ApplyEffect(effect)) Log.Add($"測試：{condition.Name}沒有作用。");
        if (Player.CannotAct) Spend(ActionManager.ActionCost);
    }
}
