using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// G4 鋪蓋：收著不能睡，丟在地上就能睡
public class BedrollTests
{
    public BedrollTests() => TestData.Load();

    private static GameState Field()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 500;
        return g;
    }

    [Fact]
    public void 鋪蓋收著不能睡_丟在地上就能睡()
    {
        var g = Field();
        var bedroll = GameObjectFactory.Create("Bedroll");
        Assert.True(bedroll.HasPart<Bed>());
        Assert.True(bedroll.HasTag("Furniture"));
        Assert.Equal(4.0, bedroll.Weight);
        Assert.Equal(20.0, bedroll.ValueEach);
        g.Bag.Add(bedroll);
        Assert.DoesNotContain(g.ActionsFor(bedroll), a => a.Command == Bed.SleepOn);
        g.Drop(bedroll);
        Assert.DoesNotContain(bedroll, g.Bag.Objects);
        Assert.Same(g.Zone, bedroll.Zone);
        Assert.Equal((g.Player.X, g.Player.Y), (bedroll.X, bedroll.Y));
        Assert.True(bedroll.HasTag("DroppedByPlayer"));
        Assert.Contains(g.ActionsFor(bedroll), a => a.Command == Bed.SleepOn && a.Use);
        Assert.True(g.Sleep(bedroll, 150));
        Assert.Equal("睡覺中：還剩 150 回合", g.AutoProgress);
        g.InterruptAuto("測試");
    }
}
