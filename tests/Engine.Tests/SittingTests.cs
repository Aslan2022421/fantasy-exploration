using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S2 椅子：坐下、站起來、走開、回血、椅子沒了、村莊裡放幾張
public class SittingTests
{
    public SittingTests() => TestData.Load();

    private static GameObject PutChair(GameState g, int dx, int dy)
    {
        var chair = GameObjectFactory.Create("Chair");
        g.Zone.Add(chair, g.Player.X + dx, g.Player.Y + dy);
        return chair;
    }

    [Fact]
    public void 坐下站起來各一個動作_旁邊的先走過去_閃避少六()
    {
        var g = PotionHelp.Field();
        var chair = PutChair(g, 1, 0);
        var before = ConditionTests.Numbers(g.Player);
        var dodge = g.Player.DodgeValue;
        var start = g.TurnsSurvived;
        g.Perform(chair, Chair.SitOn);
        Assert.Equal((41, 12), (g.Player.X, g.Player.Y));
        Assert.Same(chair, g.Player.GetEffect<SittingEffect>()!.Seat);
        Assert.Equal(dodge - 6, g.Player.DodgeValue);
        Assert.Equal(2, g.TurnsSurvived - start);
        g.Perform(chair, Chair.StandUp);
        Assert.False(g.Player.HasEffect<SittingEffect>());
        Assert.Equal(before, ConditionTests.Numbers(g.Player));
        Assert.Equal(3, g.TurnsSurvived - start);
    }

    [Fact]
    public void 坐著走開_先站起來_多花一個動作()
    {
        var g = PotionHelp.Field();
        g.Perform(PutChair(g, 0, 0), Chair.SitOn);
        var start = g.TurnsSurvived;
        g.PlayerStep(1, 0);
        Assert.Equal(41, g.Player.X);
        Assert.False(g.Player.HasEffect<SittingEffect>());
        Assert.Equal(2, g.TurnsSurvived - start);
    }

    [Fact]
    public void 不能坐的原因()
    {
        var g = PotionHelp.Field();
        var chair = PutChair(g, 1, 0);
        var villager = PotionHelp.Put(g, "Villager", 1, 0);
        Assert.Equal("椅子上有別人。", g.CannotSit(chair));
        g.Zone.Remove(villager);
        Assert.Null(g.CannotSit(chair));
        g.Sit(chair);
        Assert.Equal("你已經坐著了。", g.CannotSit(PutChair(g, 1, 0)));
        g.StandFromChair();
        chair.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite });
        Assert.Equal("椅子壞了，不能坐。", g.CannotSit(chair));
    }

    [Fact]
    public void 坐十回合多回一點()
    {
        var g = PotionHelp.Field();
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 50;
        g.Sit(PutChair(g, 0, 0));
        var hp = PotionHelp.Hp(g.Player);
        for (var i = 0; i < 30; i++) g.Wait();
        Assert.Equal(hp + 3, PotionHelp.Hp(g.Player));
    }

    [Fact]
    public void 椅子不在了就倒地_倒地就不算坐著()
    {
        var g = PotionHelp.Field();
        var chair = PutChair(g, 0, 0);
        g.Sit(chair);
        g.Zone.Remove(chair);
        Assert.True(g.Player.HasEffect<ProneEffect>());
        Assert.False(g.Player.HasEffect<SittingEffect>());
        g.Wait();
        var other = PutChair(g, 0, 0);
        g.Sit(other);
        Assert.True(g.Player.HasEffect<SittingEffect>());
        g.Player.ApplyEffect(new ProneEffect());
        Assert.False(g.Player.HasEffect<SittingEffect>());
    }

    [Fact]
    public void 存檔讀檔還坐著()
    {
        var g = PotionHelp.Field();
        g.Sit(PutChair(g, 0, 0));
        var back = ConditionTests.Reload(g);
        Assert.NotNull(back.Player.GetEffect<SittingEffect>()!.Seat);
        Assert.Equal(g.Player.DodgeValue, back.Player.DodgeValue);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 村莊每間住家最多一張_不擋路()
    {
        var world = new ZoneManager(7);
        var (houses, chairs) = (0, 0);
        foreach (var v in world.Villages)
        {
            var zone = world.GetZone(v.x, v.y, Zone.SurfaceZ);
            var here = zone.AllObjects().Where(o => o.HasPart<Chair>()).ToList();
            // 有床的是住家；坐人的屋子有好幾張（VillageTradeTests）
            var homes = VillageBuilder.Rooms(zone, elders: true).Where(r => r.Any(p => zone.ObjectsAt(p.x, p.y).Any(o => o.Blueprint == "Bed"))).Select(r => here.Count(o => r.Contains((o.X, o.Y)))).ToList();
            Assert.All(homes, n => Assert.InRange(n, 0, 1));
            Assert.All(here, o => Assert.Contains(zone.ObjectsAt(o.X, o.Y), f => f.Blueprint == "WoodFloor"));
            Assert.All(here, o => Assert.DoesNotContain(zone.ObjectsAt(o.X, o.Y), f => f.GetPart<Physics>()?.Solid == true));
            houses += homes.Count;
            chairs += homes.Sum();
        }
        Assert.InRange(chairs / (double)houses, 0.35, 0.65);
    }
}
