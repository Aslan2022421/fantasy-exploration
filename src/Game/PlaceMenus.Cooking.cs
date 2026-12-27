using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 在營火選材料煮（照 Qud 的 Campfire.CookFromIngredients）：選一列就放進去，再選一次拿出來；第一列才真的煮，關掉視窗什麼都不會用掉
internal sealed partial class PlaceMenus
{
    private void ChooseIngredients()
    {
        if (Cooking.Cannot(Game) is { } why)
        {
            host.Close();
            Game.Log.Add(why);
            host.Refresh();
            return;
        }
        var chosen = new List<GameObject>();
        var place = new ListPlace { Selected = 1 };
        Open("");

        void Open(string notice)
        {
            var full = chosen.Count >= Cooking.MostIngredients;
            var cook = new ListRow(null, chosen.Count == 0 ? "不放材料，隨便煮一餐" : $"用{string.Join("和", chosen.Select(o => o.BaseName))}煮", "",
                () => Finish(() => Cooking.Cook(Game, chosen)));
            var rows = Cooking.IngredientsOf(Game).Select(o => new ListRow(o.GetPart<Render>(), $"{(chosen.Contains(o) ? "[x]" : "[ ]")} {o.Name}", o.GetPart<Ingredient>()!.Promise,
                () => Toggle(o), Dim: full && !chosen.Contains(o)));
            // 兩種材料給的一樣時先講，免得白白多放一份
            var same = chosen.Select(o => o.GetPart<Ingredient>()!.Kind).Where(k => k != "").GroupBy(k => k).Any(k => k.Count() > 1);
            host.Open(new WindowSpec("選材料煮", rows.Prepend(cook).ToList())
            {
                Text = $"選了 {chosen.Count}／{Cooking.MostIngredients} 種，各用掉一份。{(notice != "" ? notice : same ? "這兩種的效果一樣，只算一次。" : "")}",
                Place = place,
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
