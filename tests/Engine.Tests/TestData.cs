using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 測試用：從專案的 data/blueprints 讀藍圖（往上找到方案檔所在的資料夾）
internal static class TestData
{
    private static readonly Lazy<bool> Loaded = new(() =>
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "FantasyExploration.sln"))) dir = dir.Parent;
        GameObjectFactory.LoadDirectory(Path.Combine(dir!.FullName, "data", "blueprints"));
        Populations.LoadDirectory(Path.Combine(dir!.FullName, "data", "populations"));
        return true;
    });

    public static void Load() => _ = Loaded.Value;

    // 直接到地表的另一區，途中過了 turns 回合（不走世界地圖）
    public static void Travel(GameState g, int wx, int wy, int turns = 100)
    {
        g.GoTo(wx, wy);
        g.Actions.PassAlone(g.Player, turns, ActionManager.SegmentsPerTurn * g.Player.Stat(Stats.Speed, 100));
    }

    // 一疊木箭
    public static GameObject Arrows(int count)
    {
        var o = GameObjectFactory.Create("WoodenArrow");
        o.GetPart<Stacker>()!.Count = count;
        return o;
    }

    // 冒險者四周第一個走得進去的方向
    public static (int dx, int dy) FreeDir(GameState g)
    {
        foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) })
            if (Zone.Inside(g.Player.X + dx, g.Player.Y + dy) && g.Zone.CanEnter(g.Player, g.Player.X + dx, g.Player.Y + dy))
                return (dx, dy);
        throw new InvalidOperationException("冒險者四周都走不過去");
    }
}
