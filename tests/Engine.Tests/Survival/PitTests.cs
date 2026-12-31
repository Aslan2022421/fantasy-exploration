using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W9 坑洞：掉幾層、受傷範圍、生物與東西也會掉、走進去前先問、自動走路與探索會避開
public class PitTests
{
    public PitTests()
    {
        TestData.Load();
        GameObjectFactory.LoadXml("""
            <objects><object Name="TestPit" Inherits="Object">
              <part Name="Render" DisplayName="坑洞" RenderString="O" RenderLayer="1" /><part Name="Pit" />
            </object></objects>
            """);
    }

    private static GameState Field(int hp = 100_000)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = hp;
        return g;
    }

    private static GameObject Dig(Zone zone, int x, int y, int levels = 1)
    {
        var pit = GameObjectFactory.Create("TestPit");
        pit.GetPart<Pit>()!.Levels = levels;
        zone.Add(pit, x, y);
        return pit;
    }

    [Fact]
    public void 掉一層不受傷_落在同一格附近()
    {
        var g = Field();
        Dig(g.Zone, 41, 12);
        g.PlayerStep(1, 0);
        Assert.Null(g.AskJump);
        Assert.Equal(Zone.SurfaceZ + 1, g.Zone.Z);
        Assert.True(Math.Max(Math.Abs(g.Player.X - 41), Math.Abs(g.Player.Y - 12)) <= 2);
        Assert.Contains("你掉進很深的坑裡！", g.Log);
        Assert.DoesNotContain(g.Log, l => l.Contains("往下掉"));
        Assert.DoesNotContain("摔", g.DeathCause);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void 掉好幾層先問_受傷照層數(int levels)
    {
        var g = Field();
        Dig(g.Zone, 41, 12, levels);
        var seg = g.Actions.Segments;
        g.PlayerStep(1, 0);
        Assert.Equal((1, 0), g.AskJump);
        Assert.Equal((40, 12, seg), (g.Player.X, g.Player.Y, g.Actions.Segments));
        g.AnswerJump(false);
        Assert.Null(g.AskJump);
        Assert.Equal(40, g.Player.X);
        g.PlayerStep(1, 0);
        g.AnswerJump(true);
        Assert.Equal(Zone.SurfaceZ + levels, g.Zone.Z);
        Assert.InRange(g.Player.GetStat(Stats.Hitpoints)!.Penalty, levels + 100 + 25 * levels - 5, 20 * levels + 100 + 25 * levels + 60);
        Assert.Contains("你一直往下掉！", g.Log);
    }

    [Fact]
    public void 傷害範圍()
    {
        var rng = new Random(1);
        Assert.Equal(0, GameState.FallDamage(1, rng));
        foreach (var n in new[] { 2, 3 })
        {
            var rolls = Enumerable.Range(0, 20_000).Select(_ => GameState.FallDamage(n, rng)).ToList();
            Assert.Equal((n + 100 + 25 * n, 20 * n + 100 + 25 * n), (rolls.Min(), rolls.Max()));
        }
    }

    [Fact]
    public void 摔死的死因()
    {
        var g = Field(hp: 10);
        Dig(g.Zone, 41, 12, 2);
        g.PlayerStep(1, 0);
        g.AnswerJump(true);
        Assert.True(g.PlayerDead);
        Assert.Equal("摔死", g.DeathCause);
    }

    [Fact]
    public void 落點又是坑洞就接著掉()
    {
        var g = Field();
        Dig(g.Zone, 41, 12);
        Dig(g.World.GetZone(g.Zone.WX, g.Zone.WY, Zone.SurfaceZ + 1), 41, 12);
        Assert.Equal(2, g.FallFrom(g.Zone, 41, 12)!.Value.Levels);
        g.PlayerStep(1, 0);
        Assert.NotNull(g.AskJump);
    }

    [Fact]
    public void 生物和東西也會掉()
    {
        var g = Field();
        Dig(g.Zone, 45, 12);
        var below = g.World.GetZone(g.Zone.WX, g.Zone.WY, Zone.SurfaceZ + 1);
        var club = g.Bag.Add(GameObjectFactory.Create("Club"));
        g.Zone.Drop(GameObjectFactory.Create("BronzeBattleAxe"), 45, 12);
        var goat = ConditionTests.Put(g, "Goat", 5, 0, hostile: false);
        g.Wait();
        Assert.Same(below, goat.Zone);
        Assert.Contains(below.AllObjects(), o => o.Blueprint == "BronzeBattleAxe" && Math.Abs(o.X - 45) <= 2 && Math.Abs(o.Y - 12) <= 2);
        Assert.Contains("山羊掉進坑洞。", g.Log);
        Assert.Contains(club, g.Bag.Objects);
        Assert.NotNull(g.Zone.PitAt(45, 12));
    }

    [Fact]
    public void 自動走路與探索不會掉下去_生物也繞開()
    {
        var g = Field();
        // 中間一整排坑洞，只留一個缺口
        for (var y = 0; y < Zone.Height; y++) if (y != 3) Dig(g.Zone, 50, y);
        Assert.True(g.StartWalkTo(60, 12));
        while (g.TickAuto()) { }
        Assert.Equal((60, 12, Zone.SurfaceZ), (g.Player.X, g.Player.Y, g.Zone.Z));
        Array.Clear(g.Zone.Seen);
        g.UseLight = false;
        g.Zone.SightRadius = 3;
        g.Wait();
        Assert.True(g.StartExplore());
        for (var i = 0; i < 3000 && g.TickAuto(); i++) { }
        Assert.Equal(Zone.SurfaceZ, g.Zone.Z);
        var wolf = ConditionTests.Put(g, "Wolf", g.Player.X > 50 ? 40 - g.Player.X : 60 - g.Player.X, 0);
        wolf.GetPart<Brain>()!.Locked = true;
        for (var i = 0; i < 25; i++) g.Wait();
        Assert.Same(g.Zone, wolf.Zone);
    }

    [Fact]
    public void 坑洞只有遺跡用的那一種() =>
        Assert.Equal(new[] { RuinFurnisher.Pit }, GameObjectFactory.Names.Where(n => n != "TestPit" && GameObjectFactory.Create(n).HasPart<Pit>()));
}
