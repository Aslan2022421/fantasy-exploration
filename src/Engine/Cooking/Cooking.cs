namespace FantasyExploration.Engine;

// 煮東西的材料（照 Qud 的 PreparedCookingIngredient 與 Data.xml 的 ProceduralCookingIngredient_*）。Kind 決定煮了給什麼：
// HP、Regen、LessFatigue；空的是沒有效果
public sealed class Ingredient : Part
{
    public const string HP = "HP", Regen = "Regen", LessFatigue = "LessFatigue";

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
            LessFatigue => "疲勞增加慢一半",
            _ => "沒有效果",
        };
    }
}

// 煮東西：不用技能、不花時間。在營火煮好就當場吃，接著長休；在灶台與鍋爐煮好放進背包，之後再吃（CookedMeal）
public static class Cooking
{
    // 一餐最多放幾種材料
    public const int MostIngredients = 2;

    public const int TastyPercent = 10;

    // 在這裡煮完要接著長休
    public static bool RestsAt(GameObject place) => place.HasPart<Campfire>();

    // 不能在這裡煮的原因；可以煮是 null
    public static string? Cannot(GameState game, GameObject place) =>
        !game.Player.HasPart<Fatigue>() ? "你不用吃東西。"
        : game.ThreatNear ? "附近有敵人，不能煮東西。"
        : RestsAt(place) ? game.CannotCampRest(longRest: true) : null;

    // 照食譜煮：畫面會先開視窗選食譜（GameState.CookFromDish），沒有選就做的只說不會
    public static void TryCookRecipe(GameState game, GameObject place)
    {
        if (game.PlayerDead) return;
        game.Log.Add(Cannot(game, place) ?? "你還不會煮任何食譜。");
    }

    // 灶台與鍋爐的固定菜色（R19，Qud 的 AppleMatz）：不用材料、直接吃，跟吃別的東西一樣恢復疲勞、花一個動作；
    // 自然回血 +10～15%、疲勞增加慢一半。名字在資料檔（CookbookRecipes.PresetName）。回傳有沒有吃到
    public static bool EatPreset(GameState game, GameObject place)
    {
        if (game.PlayerDead) return false;
        if (Cannot(game, place) is { } why) { game.Log.Add(why); return false; }
        game.Player.GetPart<Fatigue>()!.Recover(Fatigue.Bite);
        if (Fatigue.TooTired(game.Player))
        {
            game.Log.Add($"你吃了{CookbookRecipes.PresetName}。");
            TooTiredToGain(game);
            return true;
        }
        game.Player.RemoveEffects(e => e is CookedEffect);
        var effect = new IngredientMealEffect { Healing = IngredientMealEffect.RollPercent(game.Actions.Rng!), LessFatigue = true, Duration = Effect.Indefinite };
        game.Player.ApplyEffect(effect);
        game.AddLine(LogColor.Mark('G', $"你吃了{CookbookRecipes.PresetName}。{effect.Details}"));
        return true;
    }

    // 吃完還是明顯疲勞以上：這一餐沒有加成，寫一句
    internal static bool TooTiredToGain(GameState game)
    {
        if (!Fatigue.TooTired(game.Player)) return false;
        game.Log.Add("你太累了，這一餐沒有加成。");
        return true;
    }

    // 背包裡的材料，照名字排；重要的不拿來煮
    public static List<GameObject> IngredientsOf(GameState game) =>
        game.Bag.Objects.Where(o => o.HasPart<Ingredient>() && !o.IsImportant).OrderBy(o => o.BaseName, StringComparer.Ordinal).ToList();

    // 背包裡這種材料有幾份（照 IngredientsOf 的取法；食譜書的菜用）
    public static int HaveIngredient(GameState game, string blueprint) =>
        IngredientsOf(game).Where(o => o.Blueprint == blueprint).Sum(o => o.Count);

    // 隨便煮一餐（只有灶台與鍋爐；營火的是短休）：不用材料，沒有加成
    public static void CookPlain(GameState game, GameObject place)
    {
        if (game.PlayerDead) return;
        if (Cannot(game, place) is { } why) { game.Log.Add(why); return; }
        Serve(game, place, CookedMeal.Create("隨便煮的一餐", []));
    }

    // 選材料煮：材料各用掉一份，沒有材料不煮。兩種材料給的效果一樣時只算一次（Campfire 的 pooledRack），一成特別好吃，多一種加成
    public static bool Cook(GameState game, GameObject place, IReadOnlyCollection<GameObject> ingredients)
    {
        if (game.PlayerDead) return false;
        if (Cannot(game, place) is { } why) { game.Log.Add(why); return false; }
        var used = ingredients.Where(o => IngredientsOf(game).Contains(o)).DistinctBy(o => o.Blueprint).Take(MostIngredients).ToList();
        if (used.Count == 0) { game.Log.Add("你沒有放材料。"); return false; }
        var name = $"{string.Join("和", used.Select(o => o.BaseName))}煮的一餐";
        var kinds = used.Select(o => o.GetPart<Ingredient>()!.Kind).Where(k => k != "").Distinct().ToList();
        foreach (var o in used) GameState.RemoveOne(o);
        Serve(game, place, CookedMeal.Create(name, kinds, tasty: game.Actions.Rng!.Next(100) < TastyPercent));
        return true;
    }

    // 煮好了：營火旁當場吃掉、睡下去；灶台與鍋爐的收進背包
    internal static void Serve(GameState game, GameObject place, GameObject meal)
    {
        if (!RestsAt(place))
        {
            game.Log.Add($"你煮好了{meal.BaseName}，收進背包。");
            game.Stow(meal);
            return;
        }
        game.Log.Add($"你煮好{meal.BaseName}吃了，準備睡一覺。");
        meal.GetPart<CookedMeal>()!.Eaten(game, resting: true);
        game.CampRest(longRest: true);
    }
}
