using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T10 空白鍵（D8-10）：樓梯可以用空白鍵上下（站在上面時），UsableNearby 只列現在位置做得到的（InReach）
public class SpaceUseTests
{
    public SpaceUseTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    [Fact]
    public void 站在樓梯上空白鍵可以下樓_旁邊的樓梯不算()
    {
        var g = Quiet(4);
        var (cx, cy) = g.World.VillageCave(g.World.Villages[0].x, g.World.Villages[0].y)!.Value;
        g.GoTo(cx, cy);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        var stairs = g.Zone.AllObjects().Single(o => o.HasPart<StairsDown>());
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, stairs.X, stairs.Y);
        Assert.Contains(stairs, g.UsableNearby);
        Assert.Equal("下樓", g.UseOf(stairs)!.Text);
        g.Perform(stairs, "Descend");
        Assert.Equal(11, g.Zone.Z);
    }

    [Fact]
    public void 樓梯在旁邊不能空白鍵用()
    {
        var g = Quiet(5);
        var (dx, dy) = TestData.FreeDir(g);
        int x = g.Player.X + dx, y = g.Player.Y + dy;
        foreach (var o in g.Zone.ObjectsAt(x, y).ToList()) g.Zone.Remove(o);
        var stairs = GameObjectFactory.Create("StairsDown");
        g.Zone.Add(stairs, x, y);
        Assert.DoesNotContain(stairs, g.UsableNearby);
        Assert.Equal("下樓", g.UseOf(stairs)!.Text);
        // 走上去以後就能用
        g.PlayerStep(dx, dy);
        Assert.Equal((x, y), (g.Player.X, g.Player.Y));
        Assert.Contains(stairs, g.UsableNearby);
    }
}
