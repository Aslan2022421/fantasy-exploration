namespace FantasyExploration.Engine;

// 照食譜煮與食譜書（R18）
public sealed partial class GameState
{
    // 學會的菜（Dish.Id），跟著存檔
    public HashSet<string> KnownDishes { get; } = new();

    public bool KnowsDish(Dish d) => KnownDishes.Contains(d.Id);

    // 日誌食譜頁用（R20）：學會的菜，照菜名排
    public List<Dish> KnownDishList() =>
        CookbookRecipes.All.Where(KnowsDish).OrderBy(d => d.Name, StringComparer.Ordinal).ToList();

    // 學會一道菜；本來就會是 false。這次學會時寫一句，學過的不再寫
    public bool LearnDish(Dish d)
    {
        if (!KnownDishes.Add(d.Id)) return false;
        Log.Add($"你學會了做{d.Name}。");
        return true;
    }

    // 這道菜還缺哪些材料（每種各要一份，重要的不算）
    public List<string> MissingFor(Dish d) =>
        d.Ingredients.Where(bp => Cooking.HaveIngredient(this, bp) == 0).Select(GameObjectFactory.NameOf).ToList();

    // 現在不能照這張食譜煮的原因；能煮是空的
    public List<string> WhyNotDish(Dish d)
    {
        var why = new List<string>();
        if (!KnowsDish(d)) why.Add("還沒學會");
        if (MissingFor(d).Count > 0) why.Add("材料不夠");
        if (d.Kinds.Count == 0) why.Add("這道菜沒有效果");
        if (Cooking.Cannot(this) is { } cannot) why.Add(cannot.TrimEnd('。'));
        return why;
    }

    // 照食譜煮：要學會、每種材料各一份、附近沒有敵人；補滿飽食，效果是那些材料的、固定拿最高值，到變餓為止，不花時間。
    // 回傳有沒有煮成
    public bool CookFromDish(Dish d)
    {
        if (PlayerDead) return false;
        if (!KnowsDish(d)) { Log.Add("你還不會煮這道菜。"); return false; }
        if (Cooking.Cannot(this) is { } cannot) { Log.Add(cannot); return false; }
        if (MissingFor(d) is { Count: > 0 } missing) { Log.Add($"材料不夠，還缺{string.Join("、", missing)}。"); return false; }
        if (d.Kinds.Count == 0) { Log.Add("這道菜沒有效果。"); return false; }
        foreach (var bp in d.Ingredients) RemoveOne(Cooking.IngredientsOf(this).First(o => o.Blueprint == bp));
        var stomach = Player.GetPart<Stomach>()!;
        stomach.AddFood(Stomach.Max);
        Player.RemoveEffects(e => e is CookedEffect);
        stomach.CookCount += 1;
        var effect = IngredientMealEffect.From(d.Kinds, Actions.Rng, best: true);
        effect.Duration = Effect.Indefinite;
        Player.ApplyEffect(effect);
        AddLine(LogColor.Mark('G', $"你照食譜煮了{d.Name}，吃飽了。{effect.Details}"));
        return true;
    }

    // 翻食譜書的第 page 頁（從 0 起）：學會那一頁的菜，回傳這一頁的內容；不是食譜書或那一頁沒有菜是 null
    public CookbookPage? ReadCookPage(GameObject o, int page)
    {
        if (o.GetPart<Cookbook>() is not { } book) return null;
        var ids = book.Pages;
        if (ids.Count == 0) return null;
        page = Math.Clamp(page, 0, ids.Count - 1);
        if (CookbookRecipes.Find(ids[page]) is not { } dish) return null;
        var isNew = LearnDish(dish);
        return new CookbookPage(page, ids.Count, dish, isNew);
    }
}

// 食譜書一頁的內容：第幾頁、共幾頁、哪一道菜、這次翻到是不是第一次學會
public sealed record CookbookPage(int Page, int Pages, Dish Dish, bool New);
