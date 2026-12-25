using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S3 涉水與游泳：變慢、下水前先問、自動走路不下水、敵人追得過來、火把進水會熄
public class SwimmingTests
{
    public SwimmingTests() => TestData.Load();

    // 空地上鋪一塊水：x 42～44 淺水，45～49 深水，50 以右又是陸地；冒險者在 (40, 12)
    private static GameState Shore(int top = 0, int bottom = Zone.Height - 1)
    {
        var g = PotionHelp.Field();
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                var wet = y >= top && y <= bottom;
                g.Zone.Add(GameObjectFactory.Create(wet && x is >= 45 and <= 49 ? "Water" : wet && x is >= 42 and <= 44 ? "ShallowWater" : "Dirt"), x, y);
                g.Zone.Seen[x, y] = true;
            }
        return g;
    }

    [Fact]
    public void 淺水慢二十_深水慢五十_上岸恢復()
    {
        var g = Shore();
        var before = ConditionTests.Numbers(g.Player);
        int Speed() => g.Player.Stat(Stats.MoveSpeed);
        var dry = Speed();
        g.Zone.TryMove(g.Player, 43, 12);
        Assert.Equal(dry - 20, Speed());
        Assert.Equal("涉水", Assert.Single(g.Player.Effects.OfType<WaterEffect>()).Name);
        g.Zone.TryMove(g.Player, 46, 12);
        Assert.Equal(dry - 50, Speed());
        Assert.Equal("游泳", Assert.Single(g.Player.Effects.OfType<WaterEffect>()).Name);
        g.Zone.TryMove(g.Player, 50, 12);
        Assert.Equal(before, ConditionTests.Numbers(g.Player));
        Assert.Empty(g.Player.Effects.OfType<WaterEffect>());
    }

    [Theory]
    [InlineData("Wolf", true)]
    [InlineData("Croc", false)]
    [InlineData("RiverFish", false)]
    public void 會游泳的生物不受影響(string blueprint, bool slowed)
    {
        var g = Shore();
        Assert.Equal(slowed, PotionHelp.Put(g, blueprint, 6, 0).HasEffect<SwimmingEffect>());
        Assert.Equal(slowed, PotionHelp.Put(g, blueprint, 3, 0).HasEffect<WadingEffect>());
    }

    [Fact]
    public void 下水前先問_再走一次才下去_在水裡不問()
    {
        var g = Shore();
        g.Zone.TryMove(g.Player, 44, 12);
        var start = g.TurnsSurvived;
        g.PlayerStep(1, 0);
        Assert.Equal(("東邊是深水。再往東走一次就下水游泳。", 44, start), (g.Log[^1], g.Player.X, g.TurnsSurvived));
        // 換了方向、做了別的事要重新問
        g.PlayerStep(1, 1);
        Assert.Equal(44, g.Player.X);
        g.PlayerStep(1, 0);
        Assert.Equal(44, g.Player.X);
        g.Wait();
        g.PlayerStep(1, 0);
        Assert.Equal(44, g.Player.X);
        g.PlayerStep(1, 0);
        Assert.Equal(45, g.Player.X);
        Assert.Contains("你開始游泳。", g.Log);
        g.PlayerStep(1, 0);
        Assert.Equal(46, g.Player.X);
    }

    [Fact]
    public void 關掉選項就不問()
    {
        var g = Shore();
        g.Options.AskBeforeSwimming = false;
        g.Zone.TryMove(g.Player, 44, 12);
        g.PlayerStep(1, 0);
        Assert.Equal(45, g.Player.X);
    }

    [Fact]
    public void 自動走路不下深水_繞得過去就繞_在水裡可以游上岸()
    {
        var g = Shore();
        Assert.False(g.StartWalkTo(55, 12));
        Assert.Equal("沒有路可以走過去。", g.Log[^1]);

        var gap = Shore(top: 3);
        Assert.True(gap.StartWalkTo(55, 12));
        while (gap.TickAuto()) Assert.False(gap.Player.HasEffect<SwimmingEffect>());
        Assert.Equal((55, 12), (gap.Player.X, gap.Player.Y));

        g.Zone.TryMove(g.Player, 47, 12);
        Assert.True(g.StartWalkTo(55, 12));
        while (g.TickAuto()) { }
        Assert.Equal((55, 12), (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 敵人會游過深水來追_繞路比較近就繞()
    {
        var g = Shore();
        var wolf = PotionHelp.Put(g, "Wolf", 12, 0, hostile: true);
        var swam = false;
        for (var i = 0; i < 60 && Math.Abs(wolf.X - g.Player.X) > 1; i++)
        {
            g.Wait();
            swam |= wolf.HasEffect<SwimmingEffect>();
        }
        Assert.True(swam);
        Assert.True(Math.Abs(wolf.X - g.Player.X) <= 1);
        // 深水一格算 6、淺水算 2：旁邊兩列就是陸地時不下水
        var near = Shore(bottom: 13);
        var other = PotionHelp.Put(near, "Wolf", 12, 0, hostile: true);
        for (var i = 0; i < 60 && Math.Abs(other.X - near.Player.X) > 1; i++)
        {
            near.Wait();
            Assert.False(other.HasEffect<SwimmingEffect>());
        }
    }

    [Fact]
    public void 丟進水裡的火把會熄_丟在岸上的點著()
    {
        foreach (var (x, lit) in new[] { (43, false), (38, true) })
        {
            var g = Shore();
            g.Player.GetStat(Stats.Agility)!.BaseValue = 60;
            var torch = PotionHelp.Give(g, "Torch");
            Assert.True(g.Equip(torch, Body.Slots.Single(s => s.Id == Body.ThrownSlot)));
            g.Throw(x, 12);
            var landed = g.Zone.AllObjects().Single(o => o.HasPart<Torch>());
            Assert.Equal(lit, landed.GetPart<Torch>()!.Lit);
        }
        var wet = Shore();
        var dropped = GameObjectFactory.Create("Torch");
        dropped.GetPart<Torch>()!.Set(true);
        wet.Zone.Add(dropped, 43, 12);
        wet.Wait();
        Assert.False(dropped.GetPart<Torch>()!.Lit);
    }

    [Fact]
    public void 存檔讀檔速度不會扣兩次()
    {
        var g = Shore();
        g.Zone.TryMove(g.Player, 46, 12);
        var back = ConditionTests.Reload(g);
        Assert.Equal(g.Player.Stat(Stats.MoveSpeed), back.Player.Stat(Stats.MoveSpeed));
        Assert.Single(back.Player.Effects.OfType<WaterEffect>());
    }

    [Fact]
    public void 生成時不會游泳的不放在深水裡()
    {
        var world = new ZoneManager(11);
        var zones = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where world.TerrainAt(x, y) is "WorldRiver" or "WorldGreatLake" && !world.IsVillage(x, y) select (x, y)).Take(20).Select(p => world.GetZone(p.x, p.y, Zone.SurfaceZ));
        Assert.All(zones.SelectMany(z => z.Creatures).Where(o => !o.Swims), o => Assert.False(o.Zone!.IsDeep(o.X, o.Y)));
    }
}
