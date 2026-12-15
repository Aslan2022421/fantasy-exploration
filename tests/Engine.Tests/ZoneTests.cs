using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class ZoneTests
{
    [Fact]
    public void 一區是_80x25_邊界是牆()
    {
        var z = new Zone(1);
        Assert.Equal('#', z.GroundAt(0, 0));
        Assert.Equal('#', z.GroundAt(Zone.Width - 1, Zone.Height - 1));
        Assert.False(z.Passable(0, 5));
    }

    [Fact]
    public void 走一格_撞牆不動()
    {
        var z = new Zone(1);
        var (x, y) = (z.PlayerX, z.PlayerY);
        Assert.True(z.Move(1, 0));
        Assert.Equal(x + 1, z.PlayerX);
        for (var i = 0; i < Zone.Width; i++) z.Move(1, 0);
        Assert.Equal(Zone.Width - 2, z.PlayerX);
        Assert.Equal(y, z.PlayerY);
    }

    [Fact]
    public void 同一個種子生出同樣的地面()
    {
        var a = new Zone(7);
        var b = new Zone(7);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                Assert.Equal(a.GroundAt(x, y), b.GroundAt(x, y));
    }
}
