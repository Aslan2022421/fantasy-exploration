using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 把 CREDITS.md 變成清單的列：標題黃字，去掉 Markdown 的記號；檔案放哪、還沒核對什麼是給開發看的，不列
internal static class Credits
{
    private static readonly string[] Skipped = { "- 檔案：", "- 核對：" };

    public static List<ListRow> Rows(string path)
    {
        var rows = new List<ListRow>();
        foreach (var line in File.ReadLines(path).SkipWhile(l => !l.StartsWith("## ")))
        {
            if (Skipped.Any(line.StartsWith)) continue;
            var text = line.Replace("`", "").Replace("<", "").Replace(">", "");
            if (text.StartsWith("## ")) rows.Add(new ListRow(null, text[3..], "", null, Tint: Palette.Of(DfColor.Yellow)));
            else rows.AddRange(UiText.Wrap(text, ListWindow.Cols - 4, text.StartsWith("- ") ? 2 : 0).Select(l => new ListRow(null, l, "", null)));
        }
        return rows;
    }
}

// 一局的結算：最後的訊息
internal static class Summaries
{
    public static List<ListRow> Rows(SaveInfo d)
    {
        var rows = new List<ListRow> { new(null, "最後的訊息（新的在上）", "", null, Tint: Palette.Of(DfColor.Yellow)) };
        rows.AddRange(Enumerable.Reverse(d.Messages).SelectMany(m => UiText.Wrap(":: " + m, ListWindow.Cols - 4, 3)).Select(l => new ListRow(null, l, "", null)));
        return rows;
    }
}
