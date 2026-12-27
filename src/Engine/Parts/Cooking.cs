namespace FantasyExploration.Engine;

// 煮東西的材料（照 Qud 的 PreparedCookingIngredient 與 Data.xml 的 ProceduralCookingIngredient_*）。Kind 決定煮了給什麼：
// HP、Regen、Thirst；空的是沒有效果
public sealed class Ingredient : Part
{
    public const string HP = "HP", Regen = "Regen", Thirst = "Thirst";

    public string Kind { get; set; } = "";

    // 選材料時寫的字；數字煮的時候才抽
    public string Promise => PromiseOf(Kind);

    // best 是照食譜煮的：固定拿最高值
    public static string PromiseOf(string kind, bool best = false)
    {
        string Range(int least, int most) => best ? $"{most}" : $"{least}～{most}";
        var percent = Range(IngredientMealEffect.LeastPercent, IngredientMealEffect.MostPercent);
        return kind switch
        {
            HP => $"生命上限 +{percent}%",
            Regen => $"自然回血 +{percent}%，或抵抗流血 +{Range(IngredientMealEffect.LeastBleedingSave, IngredientMealEffect.MostBleedingSave)}",
            Thirst => "口渴速度減半",
            _ => "沒有效果",
        };
    }
}

// 煮一餐（照 Qud 的 Campfire.CookFromIngredients）：不用技能、不花時間，補滿飽食；一成特別好吃，多一種加成
public static class Cooking
{
    // 一餐最多放幾種材料
    public const int MostIngredients = 2;

    public const int MealsWhileSated = 3, TastyPercent = 10;

    // 不能煮的原因；可以煮是 null
    public static string? Cannot(GameState game) =>
        game.Player.GetPart<Stomach>() is not { } stomach ? "你不用吃東西。"
        : game.ThreatNear ? "附近有敵人，不能煮東西。"
        : stomach.FoodStage == FoodStage.Sated && stomach.CookCount >= MealsWhileSated ? "你不餓，只是烤火休息。" : null;

    // 照食譜煮：畫面會先開視窗選食譜（GameState.CookFromDish），沒有選就做的只說不會
    public static void TryCookRecipe(GameState game)
    {
        if (game.PlayerDead) return;
        if (Cannot(game) is { } why) { game.Log.Add(why); return; }
        game.Log.Add("你還不會煮任何食譜。");
    }

    // 灶台與鍋爐的固定菜色（R19，Qud 的 AppleMatz）：不用材料、直接吃，補滿飽食；自然回血 +10～15%、口渴速度減半，到變餓為止。
    // 名字在資料檔（CookbookRecipes.PresetName）。回傳有沒有吃到
    public static bool EatPreset(GameState game)
    {
        if (game.PlayerDead) return false;
        if (Cannot(game) is { } why) { game.Log.Add(why); return false; }
        var stomach = game.Player.GetPart<Stomach>()!;
        stomach.AddFood(Stomach.Max);
        game.Player.RemoveEffects(e => e is CookedEffect);
        stomach.CookCount += 1;
        var effect = new IngredientMealEffect { Healing = IngredientMealEffect.RollPercent(game.Actions.Rng), LessThirst = true, Duration = Effect.Indefinite };
        game.Player.ApplyEffect(effect);
        game.AddLine(LogColor.Mark('G', $"你吃了{CookbookRecipes.PresetName}，吃飽了。{effect.Details}"));
        return true;
    }

    // 背包裡的材料，照名字排；重要的不拿來煮
    public static List<GameObject> IngredientsOf(GameState game) =>
        game.Bag.Objects.Where(o => o.HasPart<Ingredient>() && !o.IsImportant).OrderBy(o => o.BaseName, StringComparer.Ordinal).ToList();

    // 背包裡這種材料有幾份（照 IngredientsOf 的取法；食譜書的菜用）
    public static int HaveIngredient(GameState game, string blueprint) =>
        IngredientsOf(game).Where(o => o.Blueprint == blueprint).Sum(o => o.Count);

    // 材料各用掉一份；不放材料就是隨便煮一餐
    public static void Cook(GameState game, IReadOnlyCollection<GameObject> ingredients)
    {
        if (game.PlayerDead) return;
        if (Cannot(game) is { } why) { game.Log.Add(why); return; }
        var used = ingredients.Where(o => IngredientsOf(game).Contains(o)).DistinctBy(o => o.Blueprint).Take(MostIngredients).ToList();
        var (stomach, rng) = (game.Player.GetPart<Stomach>()!, game.Actions.Rng);
        var names = string.Join("和", used.Select(o => o.BaseName));
        // 同一種效果的兩份材料只算一次（Campfire 的 pooledRack）
        var kinds = used.Select(o => o.GetPart<Ingredient>()!.Kind).Where(k => k != "").Distinct().ToList();
        foreach (var o in used) GameState.RemoveOne(o);
        stomach.AddFood(Stomach.Max);
        // 上一餐的效果：這一餐有新的才換掉
        var tasty = rng.Next(100) < TastyPercent;
        if (tasty || kinds.Count > 0) game.Player.RemoveEffects(e => e is CookedEffect);
        stomach.CookCount = tasty && kinds.Count == 0 ? 0 : stomach.CookCount + 1;
        var gained = new List<string>();
        void Gain(CookedEffect e)
        {
            e.Duration = Effect.Indefinite;
            game.Player.ApplyEffect(e);
            gained.Add(e.Details);
        }
        if (tasty) Gain(new MealEffect { Which = (MealBonus)rng.Next(Enum.GetValues<MealBonus>().Length), Roll = rng.Next(GameState.Attributes.Length) });
        if (kinds.Count > 0) Gain(IngredientMealEffect.From(kinds, rng));
        var meal = names == "" ? "你煮了一餐" : $"你用{names}煮了一餐";
        if (gained.Count == 0) game.Log.Add($"{meal}，吃飽了。");
        else game.AddLine(LogColor.Mark('G', $"{meal}，{(tasty ? "特別好吃！" : "吃飽了。")}{string.Concat(gained)}"));
    }
}
