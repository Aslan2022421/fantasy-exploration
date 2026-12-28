namespace FantasyExploration.Engine;

public enum FoodStage { Famished, Hungry, Sated }
public enum WaterStage { Dehydrated, Parched, Thirsty, Quenched, Tumescent }

// 飽食與水分（照 Qud 的 Nutrition、Hydration）：只有冒險者有。都是 0～50000，每回合扣 20×迅捷÷100。
// 飽食在世界地圖上不扣，但走過就算趕了路，下來時最多剩 25000；水分照扣。
// CookCount 是上次變餓之後煮過幾次，DryWarned 是這次脫水警告過了沒有
public sealed class Stomach : Part, IHandle<EndTurnEvent>, IHandle<DrankLiquidEvent>
{
    public const int Max = 50000, HungryAt = 25000, Sip = 10000, SnackFood = 200;

    public int Food { get; set; } = Max;
    public int Water { get; set; } = Max;
    public int CookCount { get; set; }
    public bool Travelled { get; set; }

    // 煮過一次；特別好吃的重新算起
    internal void Cooked(bool startOver = false) => CookCount = startOver ? 0 : CookCount + 1;

    // 在世界地圖上走了一格
    internal void Travel() => Travelled = true;
    public bool DryWarned { get; set; }

    public FoodStage FoodStage => Food <= 0 ? FoodStage.Famished : Food <= HungryAt ? FoodStage.Hungry : FoodStage.Sated;

    public WaterStage WaterStage => Water switch
    {
        <= 0 => WaterStage.Dehydrated, <= 10000 => WaterStage.Parched, <= 20000 => WaterStage.Thirsty,
        <= 30000 => WaterStage.Quenched, _ => WaterStage.Tumescent,
    };

    public static string NameOf(FoodStage s) => s switch { FoodStage.Famished => "極餓", FoodStage.Hungry => "餓", _ => "飽足" };
    public static string NameOf(WaterStage s) => s switch
    {
        WaterStage.Dehydrated => "脫水", WaterStage.Parched => "很渴", WaterStage.Thirsty => "渴", WaterStage.Quenched => "已解渴", _ => "水分過量",
    };

    public bool Dehydrated => WaterStage == WaterStage.Dehydrated;

    // 再喝一口會喝過頭
    public bool NearlyFull => Water + Sip > Max;

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.IsDead || Parent.FindGame() is not { } game || game.Player != Parent) return true;
        // 吸血鬼不會餓也不會渴（G12）
        if (Parent.HasEffect<VampireEffect>()) return true;
        var decay = 20 * Parent.Stat(Stats.Speed, 100) / 100;
        if (!game.OnWorldMap) AddFood(-decay);
        var wasDry = Dehydrated;
        // 口渴減半的無條件進位，至少 1（LessThirst）
        AddWater(-(Parent.GetEffect<IngredientMealEffect>() is { LessThirst: true } ? Math.Max(1, (decay + 1) / 2) : decay));
        AutoDrink(game);
        // 脫水：上一回合就乾了、這回合還沒喝到，擲 1d 體質，擲出 1 扣 2 點生命
        if (wasDry && Dehydrated && e.Rng.Next(Math.Max(1, Parent.Stat(Stats.Constitution))) == 0)
            Damage.Deal(Parent, 2, null, new[] { DamageTags.Thirst, DamageTags.Unavoidable });
        return true;
    }

    // 每種成分各送一次；水、葡萄酒、蘋果酒解渴（G3），摻了別的照比例
    public bool HandleEvent(DrankLiquidEvent e)
    {
        if (e.Liquid is not ("Water" or "Wine" or "Cider")) return true;
        if (Water + Sip * e.Permille / 1000 > Max) Parent.FindGame()?.Log.Add("你喝太多，吐了出來！");
        AddWater(Sip * e.Permille / 1000);
        return true;
    }

    public void AddFood(int amount)
    {
        var before = FoodStage;
        Food = Math.Clamp(Food + amount, 0, Max);
        if (FoodStage == before) return;
        if (FoodStage < FoodStage.Sated)
        {
            // 變餓：餐點的加成沒了，又可以好好煮一餐
            CookCount = 0;
            Parent.RemoveEffects(e => e is CookedEffect);
        }
        if (FoodStage == FoodStage.Famished)
        {
            Parent.ApplyEffect(new FamishedEffect { Duration = Effect.Indefinite });
            Parent.FindGame()?.Warn("極餓", "你餓壞了！動作變慢，也走不了遠路。");
        }
        else if (Parent.GetEffect<FamishedEffect>() is { } famished) Parent.RemoveEffect(famished);
    }

    public void AddWater(int amount)
    {
        Water = Math.Clamp(Water + amount, 0, Max);
        if (!Dehydrated) DryWarned &= WaterStage < WaterStage.Parched;
        else if (!DryWarned)
        {
            DryWarned = true;
            Parent.FindGame()?.Warn("脫水", "你快渴死了！");
        }
    }

    // 從世界地圖下來：趕過路就沒那麼飽了
    public void EndTravel()
    {
        if (!Travelled) return;
        Travelled = false;
        if (Food > HungryAt) AddFood(HungryAt - Food);
    }

    // 低於門檻就從身上的容器喝一口，先喝剩最少的；只喝純水，不花時間（照 Qud 的 Hydration.Hydrate）
    private void AutoDrink(GameState game)
    {
        if (!game.Options.AutoDrink || Water > game.Options.AutoDrinkLevel || Parent.CannotAct) return;
        var skin = game.Bag.Objects.Concat(game.Body.Equipped.Values).Select(o => o.GetPart<LiquidVolume>())
            .Where(v => v is { Sealed: false } && v.IsPure("Water")).MinBy(v => v!.Volume);
        if (skin == null) return;
        skin.Use(1);
        game.Log.Add($"你喝了一口{skin.Parent.GetPart<Render>()?.DisplayName}裡的水。");
        AddWater(Sip);
    }
}

// 極餓（照 Qud 的 Famished）：迅捷 −10，吃了東西就好
public sealed class FamishedEffect : Effect
{
    public override string Name => "極餓";
    public override string Details => "迅捷 -10，不能去世界地圖。吃點東西就好。";
    public override EffectKind Kind => EffectKind.Metabolic | EffectKind.Negative;
    public override bool CountsDown => false;
    public override void OnApply() => Shift(Stats.Speed, -10);
}
