using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T5 家具可以搬（D7-14）：箱子可以撿（重量 30 加內容）、床桌門不行、裡面東西跟著走、背包裡也能開、
// 箱子不能放進自己或裝著它的箱子、負重與存檔算到內容、自動撿略過家具
public class MovableFurnitureTests
{
    public MovableFurnitureTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static GameObject ChestHere(GameState g)
    {
        var chest = GameObjectFactory.Create("Chest");
        chest.GetPart<Inventory>()!.Objects.Clear();
        g.Zone.Add(chest, g.Player.X, g.Player.Y);
        return chest;
    }

    [Fact]
    public void 箱子重量是三十加裡面的東西_撿走內容跟著走_負重算進去()
    {
        var g = Quiet(2);
        var chest = ChestHere(g);
        var sword = GameObjectFactory.Create("BronzeBattleAxe");
        chest.GetPart<Inventory>()!.Add(sword);
        Assert.Equal(30 + 5, chest.Weight);
        var before = g.Player.CarriedWeight;
        g.PickUp(chest);
        Assert.Contains(chest, g.Bag.Objects);
        Assert.Same(sword, Assert.Single(chest.GetPart<Inventory>()!.Objects));
        Assert.Equal(before + 35, g.Player.CarriedWeight);
        Assert.Same(sword, chest.GetPart<Inventory>()!.Objects[0]);
    }

    [Theory]
    [InlineData("Bed")]
    [InlineData("Table")]
    [InlineData("Door")]
    public void 床桌子門不能撿(string blueprint)
    {
        var o = GameObjectFactory.Create(blueprint);
        Assert.NotEqual(true, o.GetPart<Physics>()?.Takeable);
    }

    [Fact]
    public void 放在背包裡的箱子也能打開拿東西()
    {
        var g = Quiet(3);
        var chest = ChestHere(g);
        var sword = GameObjectFactory.Create("BronzeBattleAxe");
        chest.GetPart<Inventory>()!.Add(sword);
        g.PickUp(chest);
        Assert.Null(chest.Zone);
        Assert.True(g.Holds(chest));
        g.TakeFrom(chest, sword);
        Assert.Contains(sword, g.Bag.Objects);
        Assert.Empty(chest.GetPart<Inventory>()!.Objects);
    }

    [Fact]
    public void 箱子不能放進自己_也不能放進裝著它的箱子()
    {
        var g = Quiet(4);
        var outer = GameObjectFactory.Create("Chest");
        var inner = GameObjectFactory.Create("Chest");
        outer.GetPart<Inventory>()!.Objects.Clear();
        inner.GetPart<Inventory>()!.Objects.Clear();
        g.Bag.Add(outer);
        g.Bag.Add(inner);
        g.PutInto(outer, outer);
        Assert.Empty(outer.GetPart<Inventory>()!.Objects);
        g.PutInto(outer, inner);
        Assert.Single(outer.GetPart<Inventory>()!.Objects, inner);
        // inner 已經在 outer 裡；outer 在背包裡，再把 outer 放進 inner 會成環
        g.PutInto(inner, outer);
        Assert.Empty(inner.GetPart<Inventory>()!.Objects);
        Assert.Contains(g.Log, l => l.Contains("不能把") && l.Contains("自己裡面"));
    }

    [Fact]
    public void 箱子在背包裡存檔讀檔_內容與重量一樣()
    {
        var g = Quiet(5);
        var chest = ChestHere(g);
        chest.GetPart<Inventory>()!.Add(GameObjectFactory.Create("BronzeBattleAxe"));
        g.PickUp(chest);
        var weight = g.Player.CarriedWeight;
        var path = Path.Combine(Path.GetTempPath(), $"fe-chest-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var backChest = Assert.Single(back.Bag.Objects, o => o.Blueprint == "Chest");
            Assert.Equal("BronzeBattleAxe", Assert.Single(backChest.GetPart<Inventory>()!.Objects).Blueprint);
            Assert.Equal(weight, back.Player.CarriedWeight);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 自動撿一律略過家具()
    {
        var g = Quiet(6);
        var chest = ChestHere(g);
        g.SetAutoPick(chest, true);
        Assert.False(g.WouldAutoPick(chest));
        var cap = GameObjectFactory.Create("LeatherCap");
        g.Zone.Add(cap, g.Player.X, g.Player.Y);
        g.SetAutoPick(cap, true);
        Assert.True(g.WouldAutoPick(cap));
        Assert.Equal(1, g.AutoPickHere());
        Assert.Contains(cap, g.Bag.Objects);
        Assert.DoesNotContain(chest, g.Bag.Objects);
    }
}
