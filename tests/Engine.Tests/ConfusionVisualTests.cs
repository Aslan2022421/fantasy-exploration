using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// R11 混亂的畫面：名字變亂字、解開就恢復；亂畫的格子同一區另一格、每次一樣
public class ConfusionVisualTests
{
    public ConfusionVisualTests() => TestData.Load();

    [Fact]
    public void 混亂時名字變亂字_解開就恢復()
    {
        var g = new GameState(5) { UseLight = false };
        const string real = "銅長劍";
        Assert.False(g.Confused);
        Assert.Equal(real, g.ShownName(real));
        Assert.True(g.Player.ApplyEffect(new ConfusedEffect { Duration = 3 }));
        Assert.True(g.Confused);
        var odd = g.ShownName(real);
        Assert.NotEqual(real, odd);
        Assert.Equal(real.Length, odd.Length);
        Assert.Equal(odd, g.ShownName(real));
        g.Player.RemoveEffect(g.Player.GetEffect<ConfusedEffect>()!);
        Assert.False(g.Confused);
        Assert.Equal(real, g.ShownName(real));
    }

    [Fact]
    public void 物品的畫面名字混亂時也變_真正的名字不變()
    {
        var g = new GameState(5) { UseLight = false };
        var sword = GameObjectFactory.Create("CopperLongSword");
        Assert.Equal(g.DisplayName(sword), g.ShownName(sword));
        Assert.True(g.Player.ApplyEffect(new ConfusedEffect { Duration = 3 }));
        Assert.NotEqual(g.DisplayName(sword), g.ShownName(sword));
        Assert.Equal("銅長劍", sword.Name);
    }

    [Fact]
    public void 亂畫的格子是同一區另一格_每次一樣()
    {
        var zone = new Zone { WX = 4, WY = 7 };
        var seen = new HashSet<(int x, int y)>();
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                var a = zone.ScrambledCell(x, y);
                Assert.True(Zone.Inside(a.x, a.y));
                Assert.NotEqual((x, y), a);
                Assert.Equal(a, zone.ScrambledCell(x, y));
                seen.Add(a);
            }
        Assert.True(seen.Count > Zone.Width, "應該打散到很多不同的格子");
    }
}
