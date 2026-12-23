using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V11 小地圖一格是什麼：看得到的敵人與生物才算，記得的地方只算地形與東西，沒看過的不洩漏
public class MiniMapTests
{
    public MiniMapTests() => TestData.Load();

    private static GameState Quiet()
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        return g;
    }

    private static (int x, int y) Spot(GameState g, bool visible, bool seen) =>
        (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height)
            where g.Visible[x, y] == visible && g.Seen[x, y] == seen && (x, y) != (g.Player.X, g.Player.Y)
                && g.Zone.ObjectsAt(x, y).All(o => o.HasTag("Floor"))
            select (x, y)).First();

    [Fact]
    public void 自己_敵人_生物_樓梯_箱子_門_牆_地面()
    {
        var g = Quiet();
        Assert.Equal(MiniMapKind.Self, MiniMapCell.Of(g, g.Player.X, g.Player.Y));
        var (x, y) = Spot(g, true, true);
        Assert.Equal(MiniMapKind.Ground, MiniMapCell.Of(g, x, y));
        // 同一格疊上去，後面的蓋過前面的
        foreach (var (blueprint, kind) in new[] { ("Pool", MiniMapKind.Liquid), ("HouseWall", MiniMapKind.Wall), ("Door", MiniMapKind.Door),
            ("Chest", MiniMapKind.Chest), ("Goat", MiniMapKind.Creature), ("StairsDown", MiniMapKind.Stairs), ("Wolf", MiniMapKind.Foe) })
        {
            g.Zone.Add(GameObjectFactory.Create(blueprint), x, y);
            Assert.Equal(kind, MiniMapCell.Of(g, x, y));
        }
    }

    [Fact]
    public void 桌子不算箱子()
    {
        var g = Quiet();
        var (x, y) = Spot(g, true, true);
        g.Zone.Add(GameObjectFactory.Create("Table"), x, y);
        Assert.Equal(MiniMapKind.Ground, MiniMapCell.Of(g, x, y));
    }

    [Fact]
    public void 看不到的生物不畫_沒看過的格子什麼都不說()
    {
        var g = Quiet();
        var (x, y) = Spot(g, false, false);
        g.Zone.Add(GameObjectFactory.Create("Wolf"), x, y);
        g.Zone.Add(GameObjectFactory.Create("Chest"), x, y);
        Assert.Equal(MiniMapKind.Unseen, MiniMapCell.Of(g, x, y));
        g.Seen[x, y] = true;
        Assert.Equal(MiniMapKind.Chest, MiniMapCell.Of(g, x, y));
        // 失明時連旁邊的敵人也不畫
        var (vx, vy) = Spot(g, true, true);
        g.Zone.Add(GameObjectFactory.Create("Wolf"), vx, vy);
        Assert.Equal(MiniMapKind.Foe, MiniMapCell.Of(g, vx, vy));
        g.Player.ApplyEffect(new BlindEffect { Duration = 5 });
        Assert.Equal(MiniMapKind.Ground, MiniMapCell.Of(g, vx, vy));
    }
}
