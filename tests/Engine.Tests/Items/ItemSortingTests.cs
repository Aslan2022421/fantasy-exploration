using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V9 東西的排法：照分類分組、照名稱排，一樣都不漏
public class ItemSortingTests
{
    public ItemSortingTests() => TestData.Load();

    [Fact]
    public void 照分類分組_沒有分類的放其他_照名稱排不分組()
    {
        var items = new[] { "BronzeBattleAxe", "WoodenArrow", "Club", "Corpse", "LeatherCap", "Coin", "CopperDagger" }
            .Select(b => GameObjectFactory.Create(b)).ToList();
        items.Add(new GameObject { Blueprint = "NoSuchThing" });
        var groups = ItemSorting.ByCategory(items);
        Assert.Equal(items.Count, groups.Sum(g => g.Items.Count));
        Assert.Equal(groups.Select(g => g.Category).OrderBy(c => c, StringComparer.Ordinal), groups.Select(g => g.Category));
        Assert.Equal(3, groups.Single(g => g.Category == "近戰武器").Items.Count);
        Assert.Contains(groups.Single(g => g.Category == ItemSorting.NoCategory).Items, o => o.Blueprint == "NoSuchThing");
        Assert.All(groups.SelectMany(g => g.Items.Select(o => (g.Category, o))), p => Assert.Equal(p.Category, p.o.Category.Length > 0 ? p.o.Category : ItemSorting.NoCategory));
        var names = ItemSorting.ByName(items).Select(o => o.BaseName).ToList();
        Assert.Equal(names.OrderBy(n => n, StringComparer.Ordinal), names);
    }
}
