using FantasyExploration.Engine;

namespace FantasyExploration.Game;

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
