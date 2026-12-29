using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 在營火、灶台、鍋爐選材料煮（照 Qud 的 Campfire.CookFromIngredients）：選一列就放進去，再選一次拿出來；第一列才真的煮，關掉視窗什麼都不會用掉
internal sealed partial class PlaceMenus
{
    // 照食譜煮（R18）：列出學會的菜；材料不夠的排後面、變暗。還沒學會任何菜時選了就說還不會
    private void ChooseRecipe(GameObject place)
    {
        if (Cooking.Cannot(Game, place) is { } why)
        {
            host.Close();
            Game.Log.Add(why);
            host.Refresh();
            return;
        }
        if (Game.KnownDishes.Count == 0)
        {
            host.Close();
            Game.Log.Add("你還不會煮任何食譜。");
            host.Refresh();
            return;
        }
        var dishes = CookbookRecipes.All.Where(Game.KnowsDish)
            .OrderBy(d => Game.MissingFor(d).Count > 0 ? 1 : 0).ThenBy(d => d.Name, StringComparer.Ordinal).ToList();
        var rows = dishes.Select(d =>
        {
            var why = Game.WhyNotDish(d, place);
            var need = string.Join("　", d.Ingredients.Select(bp => $"{GameObjectFactory.NameOf(bp)} {Cooking.HaveIngredient(Game, bp)}/1"));
            var help = $"{d.Name}\n材料：{d.IngredientText}\n效果：{d.EffectText}，{CookedEffect.Until}。\n{need}"
                + (why.Count > 0 ? $"\n現在做不了：{string.Join("、", why)}。" : "");
            return new ListRow(null, d.Name, need, () => Finish(() => Game.CookFromDish(d, place)), Dim: why.Count > 0) { Help = help };
        }).ToList();
        host.Open(new WindowSpec("照食譜煮", rows) { Text = $"用掉食譜上的材料各一份。{After(place)}" });
    }

    // 煮完會怎樣：營火接著長休，灶台與鍋爐的收進背包
    private string After(GameObject place) =>
        Cooking.RestsAt(place) ? $"吃完睡到 {new Calendar(Game.Now.Ticks + GameState.LongRestTurns).TimeText}。" : "煮好收進背包。";

    private void ChooseIngredients(GameObject place)
    {
        if (Cooking.Cannot(Game, place) is { } why)
        {
            host.Close();
            Game.Log.Add(why);
            host.Refresh();
            return;
        }
        var chosen = new List<GameObject>();
        var row = new ListPlace { Selected = 1 };
        Open("");

        void Open(string notice)
        {
            var full = chosen.Count >= Cooking.MostIngredients;
            var cook = chosen.Count == 0 ? new ListRow(null, "還沒選材料", "", null)
                : new ListRow(null, $"用{string.Join("和", chosen.Select(o => o.BaseName))}煮", "", () => Finish(() => Cooking.Cook(Game, place, chosen)));
            var rows = Cooking.IngredientsOf(Game).Select(o => new ListRow(o.GetPart<Render>(), $"{(chosen.Contains(o) ? "[x]" : "[ ]")} {o.Name}", o.GetPart<Ingredient>()!.Promise,
                () => Toggle(o), Dim: full && !chosen.Contains(o)));
            // 兩種材料給的一樣時先講，免得白白多放一份
            var same = chosen.Select(o => o.GetPart<Ingredient>()!.Kind).Where(k => k != "").GroupBy(k => k).Any(k => k.Count() > 1);
            host.Open(new WindowSpec("選材料煮", rows.Prepend(cook).ToList())
            {
                Text = $"選了 {chosen.Count}／{Cooking.MostIngredients} 種，各用掉一份。{After(place)}{(notice != "" ? notice : same ? "這兩種的效果一樣，只算一次。" : "")}",
                Place = row,
            });
        }

        void Toggle(GameObject o)
        {
            if (chosen.Remove(o)) Open("");
            else if (chosen.Count >= Cooking.MostIngredients) Open("要換的話，先拿掉一種。");
            else
            {
                chosen.Add(o);
                Open("");
            }
        }
    }
}
