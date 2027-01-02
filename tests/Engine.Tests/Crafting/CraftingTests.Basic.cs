using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class BasicRecipeTests
{
    public BasicRecipeTests() => TestData.Load();
    private static Recipe R(string id) => Recipes.Find(id)!;
    private static int Have(GameState g, string id) => MaterialTests.Have(g, id);
    private static GameObject Give(GameState g, string id) => g.Bag.Add(GameObjectFactory.Create(id));
    private static GameState Empty()
    {
        var g = ConditionTests.Field();
        g.Bag.Objects.Clear();
        return g;
    }

    [Fact]
    public void 舊木杖配方與圖紙轉為棍棒()
    {
        var g = Empty();
        g.KnownRecipes.Add("Staff");
        Give(g, "Schematic").GetPart<Schematic>()!.Recipe = "Staff";
        var back = ConditionTests.Reload(ConditionTests.Reload(g));
        Assert.Equal("Club", Assert.Single(back.KnownRecipes));
        Assert.Equal("Club", back.Bag.Objects.Single(o => o.HasPart<Schematic>()).GetPart<Schematic>()!.Recipe);
    }

    [Fact]
    public void 舊存檔的木材與獸皮照樣做得出東西()
    {
        var g = Empty();
        g.KnownRecipes.Add("Club");
        foreach (var id in new[] { "OakWood", "PineWood", "WolfPelt" }) Give(g, id);
        var back = ConditionTests.Reload(g);
        Assert.Equal((2, 1), (Have(back, "Wood"), Have(back, "Pelt")));
        Assert.Contains(back.Bag.Objects, o => o.BaseName == "獸皮");
        Assert.True(back.Craft(R("Club")));
        Assert.True(back.Craft(R("CuredLeather")));
        Assert.Equal((0, 0, 1, 1), (Have(back, "Wood"), Have(back, "Pelt"), Have(back, "Club"), Have(back, "CuredLeather")));
    }

    [Fact]
    public void 學會的配方與圖紙存得起來()
    {
        var g = Empty();
        g.Learn(R("Bandage"));
        g.Learn(R("SteelIngot"));
        var paper = Give(g, "Schematic");
        var back = ConditionTests.Reload(g);
        Assert.Equal(new[] { "Bandage", "SteelIngot" }, back.KnownRecipes.Order());
        var same = back.Bag.Objects.Single(o => o.Blueprint == "Schematic");
        Assert.Equal((paper.Name, paper.Value, paper.GetPart<Schematic>()!.Recipe), (same.Name, same.Value, same.GetPart<Schematic>()!.Recipe));
    }

    [Fact]
    public void 折枝只一次_存檔後仍然折過()
    {
        var g = ConditionTests.Field();
        g.Body.Equipped.Clear();
        var tree = ConditionTests.Put(g, "OakTree", 1, 0);
        Assert.Equal(Choppable.Snap, g.UseOf(tree)!.Command);
        long turn = g.TurnsSurvived;
        g.Perform(tree, Choppable.Snap);
        g.Perform(tree, Choppable.Snap);
        Assert.Equal(1, Have(g, "Branch"));
        Assert.Equal(turn + 1, g.TurnsSurvived);
        var back = ConditionTests.Reload(g);
        Assert.Null(back.UseOf(back.Zone.ObjectsAt(41, 12).Single(o => o.Blueprint == "OakTree")));
    }

    [Fact]
    public void 起始配方不用圖紙_箭不能拆()
    {
        var g = Empty();
        Assert.True(g.Knows(R("Cloth")));
        Assert.True(g.Knows(R("LeatherArmor")));
        Assert.False(g.Knows(R("SteelArrow")));
        Give(g, "Wood");
        Assert.True(g.Craft(R("WoodenArrow")));
        Assert.Equal(25, Have(g, "WoodenArrow"));
        foreach (var id in new[] { "WoodenArrow", "BronzeArrow", "IronArrow", "SteelArrow" })
            Assert.Null(Recipes.ToTakeApart(GameObjectFactory.Create(id)));
    }
}
