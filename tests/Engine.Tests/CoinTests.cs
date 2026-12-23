using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V1 錢幣：藍圖、生成表、身上有幾枚、撿起與丟下、併疊、存檔讀檔
public class CoinTests
{
    public CoinTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static GameObject Coins(int count)
    {
        var o = GameObjectFactory.Create("Coin");
        o.GetPart<Stacker>()!.Count = count;
        return o;
    }

    [Fact]
    public void 錢幣藍圖照規格()
    {
        var c = GameObjectFactory.Create("Coin");
        var r = c.GetPart<Render>()!;
        Assert.Equal(("錢幣", "$", DfColor.Yellow), (r.DisplayName, r.RenderString, r.Color));
        Assert.Equal((0, 1.0), (c.GetPart<Physics>()!.Weight, c.ValueEach));
        Assert.True(c.GetPart<Physics>()!.Takeable);
        Assert.True(c.HasTag("Currency"));
        Assert.Equal("錢幣", c.Category);
        Assert.Equal("磨得發亮的小銅錢。", c.Description);
        Assert.NotNull(c.GetPart<Stacker>());
    }

    [Fact]
    public void 生成表的Loot1C含錢幣十枚()
    {
        var rng = new Random(1);
        var coins = Enumerable.Range(0, 400).SelectMany(_ => Populations.Roll("Loot 1C", rng)).Where(p => p.Blueprint == "Coin").ToList();
        Assert.NotEmpty(coins);
        Assert.All(coins, p => Assert.Equal(10, p.Count));
    }

    [Fact]
    public void 開局沒有錢幣_撿起與丟下跟著變()
    {
        var g = Quiet(2);
        Assert.Equal(0, g.Coins);
        var coins = Coins(10);
        g.Zone.Add(coins, g.Player.X, g.Player.Y);
        g.PickUp(coins);
        Assert.Equal(10, g.Coins);
        g.Drop(g.Bag.Objects.Single(o => o.HasTag("Currency")));
        Assert.Equal(0, g.Coins);
        Assert.Equal(10, g.Zone.ObjectsAt(g.Player.X, g.Player.Y).Single(o => o.HasTag("Currency")).Count);
    }

    [Fact]
    public void 兩疊錢幣撿起來併成一疊()
    {
        var g = Quiet(3);
        var a = Coins(10);
        g.Zone.Add(a, g.Player.X, g.Player.Y);
        g.PickUp(a);
        var b = Coins(7);
        g.Zone.Add(b, g.Player.X, g.Player.Y);
        g.PickUp(b);
        var pile = Assert.Single(g.Bag.Objects, o => o.HasTag("Currency"));
        Assert.Equal(17, pile.Count);
        Assert.Equal(17, g.Coins);
    }

    [Fact]
    public void 錢幣存檔讀檔原樣回來()
    {
        var g = Quiet(4);
        var coins = Coins(23);
        g.Zone.Add(coins, g.Player.X, g.Player.Y);
        g.PickUp(coins);
        var path = Path.Combine(Path.GetTempPath(), $"fe-coin-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal(23, back.Coins);
            Assert.True(back.Bag.Objects.Single(o => o.HasTag("Currency")).HasTag("Currency"));
        }
        finally { File.Delete(path); }
    }
}
