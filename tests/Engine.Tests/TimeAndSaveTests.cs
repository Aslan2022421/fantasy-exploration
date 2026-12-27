using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class TimeAndSaveTests
{
    public TimeAndSaveTests() => TestData.Load();

    [Fact]
    public void 走一格花_1000除以移動速度_的能量_行走一回合()
    {
        var g = new GameState(5);
        g.Actions.VaryEnergy = false;
        var (dx, dy) = TestData.FreeDir(g);
        g.PlayerStep(dx, dy);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.Equal(1000, ActionManager.MoveCost(100));
        Assert.Equal(714, ActionManager.MoveCost(140));
    }

    [Fact]
    public void 行走速度100_連續移動不加速()
    {
        var g = new GameState(5);
        Assert.Equal(100, g.PlayerMoveSpeed);
        for (var i = 0; i < 30; i++)
        {
            var (dx, dy) = TestData.FreeDir(g);
            g.PlayerStep(dx, dy);
        }
        Assert.Equal(100, g.PlayerMoveSpeed);
        Assert.DoesNotContain(KeyBindings.All, c => c.Id == "Gait");
    }

    [Fact]
    public void 移動速度快的走得比較多()
    {
        var z = new Zone();
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                z.Add(GameObjectFactory.Create("Dirt"), x, y);
        var me = GameObjectFactory.Create("Adventurer");
        z.Add(me, 0, 0);
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetStat(Stats.MoveSpeed)!.BaseValue = 140;
        var goblin = GameObjectFactory.Create("Goblin");
        z.Add(wolf, 10, 10);
        z.Add(goblin, 10, 20);
        int wolfMoves = 0, goblinMoves = 0;
        var am = new ActionManager();
        me.GetStat(Stats.Energy)!.BaseValue = 0;
        for (var turn = 0; turn < 20; turn++)
        {
            me.GetStat(Stats.Energy)!.BaseValue -= 1000;
            am.RunUntilReady(z, me, c =>
            {
                if (c == wolf) wolfMoves++; else goblinMoves++;
                return ActionManager.MoveCost(c.Stat(Stats.MoveSpeed));
            });
        }
        Assert.True(wolfMoves > goblinMoves * 1.3, $"狼 {wolfMoves}、哥布林 {goblinMoves}");
    }

    [Fact]
    public void 等待花一個動作_時間前進一回合()
    {
        var g = new GameState(5);
        g.Actions.VaryEnergy = false;
        var (x, y) = (g.Player.X, g.Player.Y);
        g.Wait();
        Assert.Equal((x, y), (g.Player.X, g.Player.Y));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
    }

    [Fact]
    public void 存檔再讀檔_世界原樣回來()
    {
        var g = new GameState(8);
        var rng = new Random(2);
        for (var i = 0; i < 40 && !g.PlayerDead; i++)
        {
            var (dx, dy) = TestData.FreeDir(g);
            g.PlayerStep(rng.Next(2) == 0 ? dx : -dx, rng.Next(2) == 0 ? dy : -dy);
        }
        var path = Path.Combine(Path.GetTempPath(), $"fe-save-test-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path);
            if (g.PlayerDead) { Assert.Null(back); return; }
            Assert.NotNull(back);
            Assert.Equal(g.Zone.Id, back!.Zone.Id);
            Assert.Equal((g.Player.X, g.Player.Y), (back.Player.X, back.Player.Y));
            Assert.Equal(g.Player.Stat(Stats.Hitpoints), back.Player.Stat(Stats.Hitpoints));
            Assert.Equal(g.Actions.Segments, back.Actions.Segments);
            Assert.Equal(g.PlayerMoveSpeed, back.PlayerMoveSpeed);
            Assert.Equal(g.World.Zones.Count, back.World.Zones.Count);
            Assert.Equal(g.Zone.AllObjects().Count(), back.Zone.AllObjects().Count());
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                {
                    Assert.Equal(g.Zone.TopRender(x, y)!.RenderString, back.Zone.TopRender(x, y)!.RenderString);
                    Assert.Equal(g.Seen[x, y], back.Seen[x, y]);
                }
        }
        finally
        {
            File.Delete(path);
        }
    }
}
