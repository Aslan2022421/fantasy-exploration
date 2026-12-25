namespace FantasyExploration.Engine;

// 東西怎麼排（物品欄與交易畫面共用）：照分類分組，或整批照名稱排
public static class ItemSorting
{
    public const string NoCategory = "其他";

    // 分類照名稱排，同一類照物品名稱排；沒有分類的放「其他」
    public static List<(string Category, List<GameObject> Items)> ByCategory(IEnumerable<GameObject> items) => items
        .GroupBy(o => o.Category.Length > 0 ? o.Category : NoCategory).OrderBy(g => g.Key, StringComparer.Ordinal)
        .Select(g => (g.Key, ByName(g))).ToList();

    // 名稱裡有打的那幾個字的，不分大小寫（照 Qud 物品欄的 Strict 搜尋）
    public static bool Matches(string name, string search) => name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase);

    public static List<GameObject> ByName(IEnumerable<GameObject> items) =>
        items.OrderBy(o => o.BaseName, StringComparer.Ordinal).ThenBy(o => o.Blueprint, StringComparer.Ordinal).ToList();
}
