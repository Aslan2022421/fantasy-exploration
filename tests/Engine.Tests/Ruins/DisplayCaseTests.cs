using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 展示櫃（G10）：遺跡裡少見，裡面擺一件武器，查看看得到，打開能拿走
public class DisplayCaseTests
{
    public DisplayCaseTests() => TestData.Load();

    [Fact]
    [Trait("Speed", "Slow")]
    public void 遺跡地下有展示櫃_少見_裡面只有一件武器()
    {
        var zm = new ZoneManager(1);
        var levels = 0;
        var cases = 0;
        foreach (var ruin in zm.Ruins.All)
        {
            for (var z = Zone.SurfaceZ + 1; z <= ruin.Bottom; z++)
            {
                var zone = zm.GetZone(ruin.WX, ruin.WY, z);
                levels++;
                foreach (var o in zone.AllObjects().Where(o => o.Blueprint == "DisplayCase"))
                {
                    cases++;
                    Assert.True(o.HasPart<Container>());
                    var items = o.GetPart<Inventory>()!.Objects;
                    Assert.Single(items);
                    Assert.True(items[0].HasPart<MeleeWeapon>());
                    Assert.True(items[0].GetPart<Physics>()!.Takeable);
                    Assert.Equal("展示櫃", o.PlainName);
                }
            }
        }
        Assert.True(levels > 20);
        Assert.InRange(cases, 1, levels / 2);
    }

    [Fact]
    public void 查看寫得出裡面的武器_拿走後就沒有了()
    {
        var g = new GameState(3, openField: true) { UseLight = false };
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList()) g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        var display = GameObjectFactory.Create("DisplayCase");
        var sword = GameObjectFactory.Create("CopperLongSword");
        display.GetPart<Inventory>()!.Add(sword);
        g.Zone.Add(display, 11, 12);
        Assert.Contains(sword.Name, g.ShownContents(display));
        Assert.Contains(display, g.UsableNearby);
        Assert.Equal(Container.OpenIt, g.UseOf(display)!.Command);
        g.TakeFrom(display, sword);
        Assert.Empty(display.GetPart<Inventory>()!.Objects);
        Assert.Equal("", g.ShownContents(display));
        Assert.Contains(sword, g.Bag.Objects);
    }
}
