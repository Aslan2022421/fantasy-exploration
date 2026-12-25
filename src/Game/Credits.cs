using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 製作名單：給玩家看的 assets/credits.txt。「# 」開頭是標題（黃字），「左｜右」分兩欄，其他照寫、太長就折行。
// 每樣素材放哪、改了什麼、還沒核對什麼在 CREDITS.md，那份是給開發看的，不放進畫面
internal static class Credits
{
    public static List<ListRow> Rows(string path)
    {
        var rows = new List<ListRow>();
        foreach (var line in File.ReadLines(path))
            if (line.StartsWith("# ")) rows.Add(new ListRow(null, line[2..], "", null, Tint: Palette.Of(DfColor.Yellow)));
            else if (line.Split('｜') is [var left, var right]) rows.Add(new ListRow(null, left, right, null));
            else rows.AddRange(UiText.Wrap(line, ListWindow.Cols - 4, 0).Select(l => new ListRow(null, l, "", null)));
        return rows;
    }
}

// 一局的結算（照 Qud 的 XRLCore.ConstructScore）：年表，接著最後的訊息
internal static class Summaries
{
    public static List<ListRow> Rows(List<string> chronicle, List<string> messages) =>
        Chronicle(chronicle).Append(Title("最後的訊息（新的在上）")).Concat(Enumerable.Reverse(messages).SelectMany(Lines)).ToList();

    public static IEnumerable<ListRow> Chronicle(List<string> chronicle) => chronicle.Count == 0 ? [] :
        chronicle.SelectMany(Lines).Prepend(Title("年表")).Append(new ListRow(null, "", "", null));

    private static ListRow Title(string text) => new(null, text, "", null, Tint: Palette.Of(DfColor.Yellow));

    private static IEnumerable<ListRow> Lines(string text) => UiText.Wrap(":: " + text, ListWindow.Cols - 4, 3).Select(l => new ListRow(null, l, "", null));
}
