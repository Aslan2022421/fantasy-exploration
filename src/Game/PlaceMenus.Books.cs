using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 讀書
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
}
