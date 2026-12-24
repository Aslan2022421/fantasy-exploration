using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S12 強制攻擊（D6-8）：Ctrl＋方向、Ctrl＋Num −／＋ 樓梯另一頭、Ctrl＋\ 選格、Ctrl＋左鍵（走過去或直接打）
public class ForceAttackTests
{
    public ForceAttackTests() => TestData.Load();

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Seen[x, y] = true;
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static void Teleport(GameState g, Zone zone, int x, int y)
    {
        g.Zone.Remove(g.Player);
        zone.Add(g.Player, x, y);
        typeof(GameState).GetProperty("Zone")!.SetValue(g, zone);
    }

    private static GameObject Put(GameState g, string blueprint, int x, int y)
    {
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, x, y);
        return o;
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(0, -1)]
    [InlineData(1, 1)]
    [InlineData(-1, -1)]
    [InlineData(1, -1)]
    [InlineData(-1, 1)]
    public void 八方強制攻擊_不敵對的生物也打(int dx, int dy)
    {
        var g = Field();
        var goat = Put(g, "Goat", 10 + dx, 12 + dy);
        g.ForceAttack(dx, dy);
        Assert.True(g.IsHostile(goat));
        Assert.Contains("山羊被激怒了。", g.Log);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
    }

    [Fact]
    public void 選一格強制攻擊_旁邊直接打不敵對的東西()
    {
        var g = Field();
        var goat = Put(g, "Goat", 11, 12);
        g.ForceAttackCell(11, 12);
        Assert.True(g.IsHostile(goat));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        // 旁邊的樹（非生物）也能強制打
        var tree = Put(g, "OakTree", 11, 11);
        var before = g.Actions.Segments;
        g.ForceAttackCell(11, 11);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments - before);
        Assert.Contains(g.Log, l => l.Contains(tree.Name));
    }

    [Fact]
    public void 選一格強制攻擊_遠的走過去()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 16, 12);
        wolf.RemovePart(wolf.GetPart<Brain>()!);
        g.ForceAttackCell(16, 12);
        Assert.Equal(AutoKind.Walk, g.AutoKind);
        var steps = 0;
        while (g.TickAuto() && steps++ < 50) { }
        Assert.False(g.AutoRunning);
        Assert.True(Math.Max(Math.Abs(16 - g.Player.X), Math.Abs(12 - g.Player.Y)) <= 1);
        Assert.Equal(0, wolf.GetStat(Stats.Hitpoints)!.Penalty);
    }

    [Fact]
    public void 強制攻擊遠處的敵人_走到牠旁邊為止_不會被牠自己打斷()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 20, 12);
        wolf.GetStat(Stats.Speed)!.BaseValue = 1;
        g.Wait();
        g.ForceAttackCell(20, 12);
        for (var i = 0; i < 50 && g.TickAuto(); i++) { }
        Assert.Equal(1, Math.Max(Math.Abs(wolf.X - g.Player.X), Math.Abs(wolf.Y - g.Player.Y)));
        Assert.DoesNotContain(g.Log, l => l.Contains("你停下"));
    }

    [Fact]
    public void 沒看過的格子不能當對象()
    {
        var g = Field();
        Put(g, "Goat", 11, 12);
        g.Zone.Seen[11, 12] = false;
        g.ForceAttackCell(11, 12);
        Assert.Equal("那裡沒有可以攻擊的對象。", g.Log[^1]);
    }

    [Fact]
    public void 那一格沒有東西可以打_寫原因不花時間()
    {
        var g = Field();
        g.ForceAttackCell(15, 12);
        Assert.Equal("那裡沒有可以攻擊的對象。", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
        g.ForceAttackCell(g.Player.X, g.Player.Y);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 不在樓梯上不能強制攻擊樓梯另一頭()
    {
        var g = Field();
        g.ForceAttackStairs(-1);
        Assert.Equal("你不在樓梯上。", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 站在樓梯上強制攻擊另一頭同格的生物()
    {
        var g = new GameState(4);
        g.Actions.VaryEnergy = false;
        var (cx, cy) = g.World.VillageCave(g.World.Villages[0].x, g.World.Villages[0].y)!.Value;
        var surface = g.World.GetZone(cx, cy, Zone.SurfaceZ);
        var stairs = surface.AllObjects().Single(o => o.HasPart<StairsDown>());
        Teleport(g, surface, stairs.X, stairs.Y);
        Assert.True(g.Climb(down: true));
        Assert.Equal(11, g.Zone.Z);
        var goat = GameObjectFactory.Create("Goat");
        surface.Add(goat, stairs.X, stairs.Y);
        var before = g.Actions.Segments;
        g.ForceAttackStairs(-1);
        Assert.True(g.IsHostile(goat));
        Assert.Contains("山羊被激怒了。", g.Log);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments - before);
        // 往下那一頭沒有樓梯，不給打
        g.ForceAttackStairs(1);
        Assert.Equal("那裡沒有可以攻擊的對象。", g.Log[^1]);
    }

    [Fact]
    public void 樓梯另一頭同格沒有生物_寫沒有對象()
    {
        var g = new GameState(4);
        g.Actions.VaryEnergy = false;
        var (cx, cy) = g.World.VillageCave(g.World.Villages[0].x, g.World.Villages[0].y)!.Value;
        var surface = g.World.GetZone(cx, cy, Zone.SurfaceZ);
        var stairs = surface.AllObjects().Single(o => o.HasPart<StairsDown>());
        foreach (var c in surface.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) surface.Remove(c);
        Teleport(g, surface, stairs.X, stairs.Y);
        Assert.True(g.Climb(down: true));
        var cave = g.Zone;
        foreach (var c in cave.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) cave.Remove(c);
        var before = g.Actions.Segments;
        g.ForceAttackStairs(-1);
        Assert.Equal("那裡沒有可以攻擊的對象。", g.Log[^1]);
        Assert.Equal(before, g.Actions.Segments);
    }
}
