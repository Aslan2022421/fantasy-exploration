using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S4 自動探索：先拿會自動撿的東西、再開箱子、再走去沒看過的地方；沒有就說沒有；每秒最多幾格
public class AutoExploreTests
{
    public AutoExploreTests() => TestData.Load();

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        // 清完以後整區都看得到（不會只剩一開始被牆擋住的沒看過格子）
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Seen[x, y] = true;
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static int Run(GameState g, int steps = 500)
    {
        var n = 0;
        while (g.TickAuto() && n++ < steps) { }
        return n;
    }

    [Fact]
    public void 先走去拿看得到會自動撿的東西_沒有就說沒有()
    {
        var g = Field();
        var item = GameObjectFactory.Create("QuestItem");
        g.Zone.Add(item, 14, 12);
        Assert.True(g.StartExplore());
        Assert.Contains("探索中", g.AutoProgress);
        Run(g);
        Assert.Contains(item, g.Bag.Objects);
        Assert.False(g.AutoRunning);
        Assert.Equal("這裡沒有可以探索的地方了。", g.Log[^1]);
    }

    [Fact]
    public void 開沒主人沒開過的箱子_會自動撿的拿走_其他留下()
    {
        var g = Field();
        var chest = GameObjectFactory.Create("Chest");
        chest.GetPart<Inventory>()!.Objects.Clear();
        var quest = GameObjectFactory.Create("QuestItem");
        var club = GameObjectFactory.Create("Club");
        chest.GetPart<Inventory>()!.Objects.Add(quest);
        chest.GetPart<Inventory>()!.Objects.Add(club);
        g.Zone.Add(chest, 12, 12);
        // 箱子旁邊站著就算到，打開並拿走任務物品，俱樂部預設不自動撿
        Assert.True(g.StartExplore());
        Run(g);
        Assert.True(chest.HasTag("Opened"));
        Assert.Contains(quest, g.Bag.Objects);
        Assert.Contains(club, chest.GetPart<Inventory>()!.Objects);
        Assert.Equal("這裡沒有可以探索的地方了。", g.Log[^1]);
    }

    [Fact]
    public void 有主人的箱子不開()
    {
        var g = Field();
        var chest = GameObjectFactory.Create("Chest");
        chest.GetPart<Physics>()!.Owner = "Village:1.1";
        g.Zone.Add(chest, 12, 12);
        Assert.True(g.StartExplore());
        Assert.False(g.TickAuto());
        Assert.False(chest.HasTag("Opened"));
        Assert.Equal("這裡沒有可以探索的地方了。", g.Log[^1]);
    }

    [Fact]
    public void 開過的箱子不再開()
    {
        var g = Field();
        var chest = GameObjectFactory.Create("Chest");
        g.Zone.Add(chest, 12, 12);
        chest.Tags["Opened"] = "1";
        Assert.True(g.StartExplore());
        Assert.False(g.TickAuto());
        Assert.Equal("這裡沒有可以探索的地方了。", g.Log[^1]);
    }

    [Fact]
    public void 沒有東西也沒有沒看過的格子_寫沒有可以探索的地方()
    {
        var g = Field();
        Assert.True(g.StartExplore());
        Assert.False(g.TickAuto());
        Assert.False(g.AutoRunning);
        Assert.Equal(0, g.Actions.Segments);
        Assert.Equal("這裡沒有可以探索的地方了。", g.Log[^1]);
    }

    [Fact]
    public void 走去沒看過的地方_看到更多格子()
    {
        var g = Field();
        g.Zone.SightRadius = 2;
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Seen[x, y] = false;
        g.Zone.Seen[g.Player.X, g.Player.Y] = true;
        var seen = 1;
        Assert.True(g.StartExplore());
        for (var i = 0; i < 20 && g.TickAuto(); i++) { }
        Assert.True(g.AutoRunning);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                if (g.Zone.Seen[x, y]) seen++;
        Assert.True(seen > 1);
    }

    [Fact]
    public void 自動探索每秒最多幾格照選項()
    {
        var g = Field();
        g.StartExplore();
        Assert.Equal(50, g.AutoStepMs);
        g.Options.AutoexploreRatePerSecond = 10;
        Assert.Equal(100, g.AutoStepMs);
        g.Options.AutoexploreRatePerSecond = 0;
        Assert.Equal(0, g.AutoStepMs);
    }
}
