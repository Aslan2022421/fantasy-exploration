namespace FantasyExploration.Engine;

// 煮好的一份料理：灶台與鍋爐煮的放進背包，右鍵選「吃」（Food）；營火煮的當場吃掉，接著長休。
// 加成吃的時候才抽，到明顯疲勞為止
public sealed class CookedMeal : Part
{
    public const string Blueprint = "CookedMeal";

    // 有哪幾種加成（Ingredient 的種類，逗號隔開）；空的是隨便煮的，沒有加成
    public string Kinds { get; set; } = "";

    // 照食譜煮的：加成固定拿最高值
    public bool Best { get; set; }

    // 特別好吃：多一種加成
    public bool Tasty { get; set; }

    public static GameObject Create(string name, IEnumerable<string> kinds, bool best = false, bool tasty = false)
    {
        var o = GameObjectFactory.Create(Blueprint);
        o.GetPart<Render>()!.DisplayName = name;
        var meal = o.GetPart<CookedMeal>()!;
        (meal.Kinds, meal.Best, meal.Tasty) = (string.Join(',', kinds), best, tasty);
        return o;
    }

    // 吃下去：得到加成，寫一句。這一餐沒有加成時，上一餐的留著。明顯疲勞以上吃了沒有加成；
    // resting 是吃完接著長休，加成先給，睡醒還是太累才拿掉（Fatigue）
    internal void Eaten(GameState game, bool resting = false)
    {
        if (Kinds == "" && !Tasty) return;
        if (!resting && Cooking.TooTiredToGain(game)) return;
        var (me, rng) = (game.Player, game.Actions.Rng!);
        var gained = new List<CookedEffect>();
        if (Tasty) gained.Add(new MealEffect { Which = (MealBonus)rng.Next(Enum.GetValues<MealBonus>().Length), Roll = rng.Next(GameState.Attributes.Length) });
        if (Kinds != "") gained.Add(IngredientMealEffect.From(Kinds.Split(','), rng, Best));
        me.RemoveEffects(e => e is CookedEffect);
        foreach (var e in gained)
        {
            e.Duration = Effect.Indefinite;
            me.ApplyEffect(e);
        }
        game.AddLine(LogColor.Mark('G', (Tasty ? "特別好吃！" : "") + string.Concat(gained.Select(e => e.Details))));
    }
}
