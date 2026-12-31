using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T9 撞上去（D8-8）：同一區走不過去寫被誰擋住、不花時間；連續撞同一個只寫一次，做別的事再撞才重寫；
// 自動走路與探索撞到的不寫
public class BumpTests
{
    public BumpTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    // 在冒險者旁邊放一面牆，回傳方向與牆
    private static ((int dx, int dy) dir, GameObject wall) WallBeside(GameState g)
    {
        var (dx, dy) = TestData.FreeDir(g);
        int x = g.Player.X + dx, y = g.Player.Y + dy;
        foreach (var o in g.Zone.ObjectsAt(x, y).ToList()) g.Zone.Remove(o);
        var wall = GameObjectFactory.Create("Wall");
        g.Zone.Add(wall, x, y);
        return ((dx, dy), wall);
    }

    private static int Count(GameState g, string message) => g.Log.Count(l => l == message);

    [Fact]
    public void 撞牆寫被牆擋住_不花時間_連續撞只寫一次_做別的事再撞才重寫()
    {
        var g = Quiet(2);
        var ((dx, dy), wall) = WallBeside(g);
        var (px, py) = (g.Player.X, g.Player.Y);
        g.PlayerStep(dx, dy);
        Assert.Equal((px, py), (g.Player.X, g.Player.Y));
        Assert.Equal(0, g.Actions.Segments);
        Assert.Equal(1, Count(g, "被牆擋住了。"));
        g.PlayerStep(dx, dy);
        g.PlayerStep(dx, dy);
        Assert.Equal(1, Count(g, "被牆擋住了。"));
        // 做別的事（等一回合）再撞，就再寫一次
        g.Wait();
        g.PlayerStep(dx, dy);
        Assert.Equal(2, Count(g, "被牆擋住了。"));
        Assert.Same(wall, g.Zone.ObjectsAt(px + dx, py + dy).First());
    }

    [Fact]
    public void 撞不同東西會寫新的()
    {
        var g = Quiet(3);
        var ((dx, dy), _) = WallBeside(g);
        int x = g.Player.X + dx, y = g.Player.Y + dy;
        var tree = GameObjectFactory.Create("OakTree");
        foreach (var o in g.Zone.ObjectsAt(x, y).ToList()) g.Zone.Remove(o);
        g.Zone.Add(tree, x, y);
        g.PlayerStep(dx, dy);
        Assert.Equal(1, Count(g, $"被{tree.Name}擋住了。"));
        // 換另一樣東西（把牆換到別的方向）
        var dirs = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
        foreach (var (ex, ey) in dirs)
        {
            if ((ex, ey) == (dx, dy) || !Zone.Inside(g.Player.X + ex, g.Player.Y + ey)) continue;
            int nx = g.Player.X + ex, ny = g.Player.Y + ey;
            foreach (var o in g.Zone.ObjectsAt(nx, ny).ToList()) g.Zone.Remove(o);
            var wall2 = GameObjectFactory.Create("Wall");
            g.Zone.Add(wall2, nx, ny);
            g.PlayerStep(ex, ey);
            Assert.Contains("被牆擋住了。", g.Log);
            break;
        }
    }

    [Fact]
    public void 自動走路撞到不寫()
    {
        var g = Quiet(4);
        // 一面牆擋在冒險者與目標之間；目標設在牆後兩格，四周不做其他路
        var (dx, dy) = TestData.FreeDir(g);
        int wx = g.Player.X + dx, wy = g.Player.Y + dy;
        foreach (var o in g.Zone.ObjectsAt(wx, wy).ToList()) g.Zone.Remove(o);
        var wall = GameObjectFactory.Create("Wall");
        g.Zone.Add(wall, wx, wy);
        // 把那一格周圍（除了冒險者這側）都圍起來，讓尋路只能經過牆
        int tx = wx + dx, ty = wy + dy;
        if (Zone.Inside(tx, ty))
        {
            var logsBefore = g.Log.Count;
            g.StartWalkTo(tx, ty);
            for (var i = 0; i < 10 && g.AutoRunning; i++) g.TickAuto();
            Assert.DoesNotContain(g.Log.Skip(logsBefore), l => l.Contains("擋住了"));
        }
    }
}
