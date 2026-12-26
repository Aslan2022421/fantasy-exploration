using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// G16 雞與小甲蟲：村莊養雞（屬於村子）；小甲蟲不擋路、不打人、不算敵人；雞走過去啄掉
public class ChickenTests
{
    public ChickenTests() => TestData.Load();

    [Fact]
    public void 雞在村莊裡_屬於村子_字c棕色()
    {
        var g = new GameState(5) { UseLight = false };
        var chicken = GameObjectFactory.Create("Chicken");
        var look = chicken.GetPart<Render>()!;
        Assert.Equal(("雞", "c", DfColor.Brown), (look.DisplayName, look.RenderString, look.Color));
        Assert.True(chicken.GetPart<Brain>()!.Calm);
        Assert.Null(chicken.GetPart<MeleeWeapon>());
        var chickens = g.Zone.Creatures.Where(o => o.Blueprint == "Chicken").ToList();
        Assert.NotEmpty(chickens);
        var faction = g.Zone.Creatures.First(o => o.Blueprint == "Villager").GetPart<Brain>()!.Faction;
        Assert.All(chickens, c =>
        {
            Assert.Equal(faction, c.GetPart<Brain>()!.Faction);
            Assert.Equal(faction, c.Owner);
        });
    }

    [Fact]
    public void 小甲蟲不擋路不打人不算敵人_雞會走過去啄掉()
    {
        var g = new GameState(5) { UseLight = false };
        g.Actions.VaryEnergy = false;
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        foreach (var o in g.Zone.AllObjects().Where(o => o.Blueprint == "GroundBeetle").ToList()) g.Zone.Remove(o);
        TestData.NeverThirsty(g);
        var (dx, dy) = TestData.FreeDir(g);
        int bx = g.Player.X + dx, by = g.Player.Y + dy;
        var bug = GameObjectFactory.Create("GroundBeetle");
        g.Zone.Add(bug, bx, by);
        TestData.Look(g);
        Assert.False(bug.IsCreature);
        Assert.False(g.Zone.ObjectsAt(bx, by).Any(o => o.GetPart<Physics>()?.Solid == true));
        Assert.True(g.Zone.CanEnter(g.Player, bx, by));
        Assert.False(g.IsFoe(bug));
        Assert.DoesNotContain(g.ActionsFor(bug), a => a.Command == Physics.Attack);
        // 雞在離小甲蟲幾格的地方，沒事時會走過來啄掉
        int cdx = dx == 0 ? 1 : -dx, cdy = dy == 0 ? 1 : -dy;
        var chicken = GameObjectFactory.Create("Chicken");
        g.Zone.Add(chicken, g.Player.X + dx + cdx * 3, g.Player.Y + dy + cdy * 3);
        TestData.Look(g);
        for (var i = 0; i < 120 && bug.Zone != null; i++) g.Wait();
        Assert.Null(bug.Zone);
        Assert.Contains(g.Log, l => l.Contains("啄掉了小甲蟲"));
    }
}
