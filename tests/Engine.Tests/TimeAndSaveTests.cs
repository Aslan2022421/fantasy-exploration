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
    public void 步態換移動速度_以100為準_衝刺朝同方向會加速()
    {
        var g = new GameState(5);
        Assert.Equal(100, g.PlayerMoveSpeed);
        g.SetGait(Gait.All[5]);
        Assert.Equal(35, g.PlayerMoveSpeed);
        g.SetGait(Gait.All[0]);
        Assert.Equal(140, g.PlayerMoveSpeed);
        for (var i = 0; i < 30; i++)
        {
            var (dx, dy) = TestData.FreeDir(g);
            g.PlayerStep(dx, dy);
        }
        Assert.InRange(g.PlayerMoveSpeed, 140, 281);
    }

    [Fact]
    public void 狼走得比哥布林快()
    {
        var z = new Zone();
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                z.Add(GameObjectFactory.Create("Dirt"), x, y);
        var me = GameObjectFactory.Create("Adventurer");
        z.Add(me, 0, 0);
        var wolf = GameObjectFactory.Create("Wolf");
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
    public void 世界地圖走一區_迅捷100_時間前進100回合()
    {
        var g = new GameState(5);
        Assert.True(g.TravelTo(g.Zone.WX + 1, g.Zone.WY));
        Assert.Equal(1000, g.Actions.Segments);
        Assert.Equal(100, g.Actions.Turns);
        Assert.True(g.TravelTo(g.Zone.WX + 1, g.Zone.WY));
        Assert.Equal(2000, g.Actions.Segments);
        Assert.Equal(200, g.Actions.Turns);

        var quick = new GameState(5);
        quick.Player.GetStat(Stats.Speed)!.BaseValue = 200;
        Assert.True(quick.TravelTo(quick.Zone.WX + 1, quick.Zone.WY));
        Assert.Equal(500, quick.Actions.Segments);
        Assert.Equal(50, quick.Actions.Turns);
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
        g.SetGait(Gait.All[4]);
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
            Assert.Equal("漫步", back.Gait.Name);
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
