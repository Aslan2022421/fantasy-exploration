using FantasyExploration.Engine;
using SadConsole.Input;

namespace FantasyExploration.Game;

// 讀書與翻食譜書
internal sealed partial class PlaceMenus
{
    // 書名當標題，內容一行一列，太長可以捲動
    private void ReadBook(GameObject o)
    {
        host.Close();
        if (Game.PlayerDead) return;
        var text = Game.ReadBook(o);
        host.Refresh();
        if (text == null) return;
        var rows = new List<ListRow>();
        foreach (var paragraph in text.Paragraphs)
        {
            if (rows.Count > 0) rows.Add(new ListRow(null, "", "", null));
            rows.AddRange(UiText.Wrap(paragraph, ListWindow.Cols - 6).Select(l => new ListRow(null, l, "", null)));
        }
        host.Open(new WindowSpec($"《{text.Title}》", rows));
    }

    // 食譜書（R18）：一頁一道菜，寫菜名、材料、效果；翻到哪一頁就學會那一頁的菜，書留著。左右鍵換頁
    private void ReadCookbook(GameObject o)
    {
        host.Close();
        host.Refresh();
        if (Game.PlayerDead) return;
        OpenCookPage(o, 0);

        void OpenCookPage(GameObject book, int page)
        {
            if (Game.ReadCookPage(book, page) is not { } p) return;
            var rows = new List<ListRow> { new(null, p.Dish.Name, "", null) };
            rows.AddRange(UiText.Wrap($"材料：{p.Dish.IngredientText}", ListWindow.Cols - 6).Select(l => new ListRow(null, l, "", null)));
            rows.AddRange(UiText.Wrap($"效果：{p.Dish.EffectText}，{CookedEffect.Until}。", ListWindow.Cols - 6).Select(l => new ListRow(null, l, "", null)));
            var keys = new List<(Keys Key, Action Do)>();
            if (p.Page > 0) keys.Add((Keys.Left, () => OpenCookPage(book, p.Page - 1)));
            if (p.Page < p.Pages - 1) keys.Add((Keys.Right, () => OpenCookPage(book, p.Page + 1)));
            host.Refresh();
            host.Open(new WindowSpec("《食譜書》", rows)
            {
                Text = $"第 {p.Page + 1}／{p.Pages} 頁{(p.Pages > 1 ? "　[←→]換頁" : "")}{(p.New ? "　學會了這道菜。" : "　已經會了。")}",
                Keys = keys,
            });
        }
    }
}
