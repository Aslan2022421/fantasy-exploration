using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W1 派系與好感：好感門檻、聲望五級、各派對各派、每個村子自成一派
public class FactionTests
{
    public FactionTests() => TestData.Load();

    internal static GameState Quiet(int seed = 3)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.Creatures.Where(o => o != g.Player)) g.Zone.Remove(o);
        return g;
    }

    internal static GameObject Put(GameState g, string blueprint, int x, int y)
    {
        var o = GameObjectFactory.Create(blueprint);
        o.GetPart<Inventory>()?.Objects.Clear();
        foreach (var old in g.Zone.ObjectsAt(x, y).Where(t => t.GetPart<Physics>()?.Solid == true).ToList()) g.Zone.Remove(old);
        g.Zone.Add(o, x, y);
        return o;
    }

    [Theory]
    [InlineData(-11, Attitude.Hostile)]
    [InlineData(-10, Attitude.Neutral)]
    [InlineData(49, Attitude.Neutral)]
    [InlineData(50, Attitude.Friendly)]
    public void 好感門檻(int feeling, Attitude attitude) => Assert.Equal(attitude, GameState.AttitudeOf(feeling));

    [Theory]
    [InlineData(-601, -100)]
    [InlineData(-600, -100)]
    [InlineData(-599, -50)]
    [InlineData(-250, -50)]
    [InlineData(-249, 0)]
    [InlineData(0, 0)]
    [InlineData(249, 0)]
    [InlineData(250, 50)]
    [InlineData(599, 50)]
    [InlineData(600, 100)]
    public void 聲望五級換成好感(int reputation, int feeling)
    {
        Assert.Equal(feeling, GameState.FeelingAtReputation(reputation));
        var g = Quiet();
        var goat = Put(g, "Goat", 5, 5);
        g.Reputations["Prey"] = reputation;
        Assert.Equal(feeling, g.FeelingOf(goat, g.Player));
    }

    [Fact]
    public void 現有生物對彼此與對冒險者的好感()
    {
        var g = Quiet();
        GameObject wolf = Put(g, "Wolf", 5, 5), other = Put(g, "Wolf", 6, 5), goblin = Put(g, "Goblin", 7, 5), goat = Put(g, "Goat", 8, 5), villager = Put(g, "Villager", 9, 5);
        villager.GetPart<Brain>()!.Faction = Factions.OfVillage(g.Zone.WX, g.Zone.WY);
        Assert.Equal(-475, g.ReputationWith("Beasts"));
        Assert.Equal(-475, g.ReputationWith("Goblins"));
        Assert.Equal((100, 0, -50, -50, -50), (g.FeelingOf(wolf, other), g.FeelingOf(wolf, goblin), g.FeelingOf(wolf, goat), g.FeelingOf(wolf, villager), g.FeelingOf(wolf, g.Player)));
        Assert.Equal((0, -50, -50, -50), (g.FeelingOf(goblin, wolf), g.FeelingOf(goblin, goat), g.FeelingOf(goblin, villager), g.FeelingOf(goblin, g.Player)));
        Assert.All(new[] { wolf, goblin, villager, g.Player }, o => Assert.Equal(0, g.FeelingOf(goat, o)));
        Assert.Equal(-50, g.FeelingOf(villager, wolf));
        Assert.Equal(-50, g.FeelingOf(villager, Put(g, "Orc", 10, 5)));
        Assert.All(new[] { goblin, goat, g.Player }, o => Assert.Equal(0, g.FeelingOf(villager, o)));
        Assert.Equal(0, g.FeelingOf(wolf, g.Zone.ObjectsAt(5, 5)[0]));
    }

    [Fact]
    public void 溫和的負五十以內當零_好戰的不到五十最多負五十()
    {
        var g = Quiet();
        var o = Put(g, "Goat", 5, 5);
        var brain = o.GetPart<Brain>()!;
        g.Reputations["Prey"] = -300;
        Assert.Equal(-50, g.FeelingOf(o, g.Player));
        brain.Calm = true;
        Assert.Equal(0, g.FeelingOf(o, g.Player));
        g.Reputations["Prey"] = -600;
        Assert.Equal(-100, g.FeelingOf(o, g.Player));
        (brain.Calm, brain.Aggressive) = (false, true);
        g.Reputations["Prey"] = 0;
        Assert.Equal(-50, g.FeelingOf(o, g.Player));
        g.Reputations["Prey"] = 250;
        Assert.Equal(50, g.FeelingOf(o, g.Player));
    }

    [Fact]
    public void 兩個村子各自一派_互不影響()
    {
        var g = new GameState(3);
        var (vx, vy) = g.World.Villages[1];
        var here = g.Zone.Creatures.First(o => o.Blueprint == "Villager");
        var there = g.World.GetZone(vx, vy, Zone.SurfaceZ).Creatures.First(o => o.Blueprint == "Villager");
        var (mine, theirs) = (here.GetPart<Brain>()!.Faction, there.GetPart<Brain>()!.Faction);
        Assert.NotEqual(mine, theirs);
        g.Reputations[mine] = -700;
        Assert.True(g.IsHostile(here));
        Assert.False(g.IsHostile(there));
        Assert.Equal(0, g.ReputationWith(theirs));
        Assert.Equal(g.World.TownName(g.Zone.WX, g.Zone.WY), g.FactionName(mine));
        Assert.Equal(g.World.TownName(vx, vy), g.FactionName(theirs));
        Assert.Equal(g.World.Villages.Count, g.World.Villages.Select(v => g.VillageName(v.x, v.y)).Distinct().Count());
        // 村子裡的家具是那一派的
        Assert.All(g.Zone.AllObjects().Where(o => o.Blueprint == "Bed"), b => Assert.Equal(mine, b.Owner));
    }

    [Fact]
    public void 聚落的名字照那塊地的種族_不重複_後面接種類_同一個種子一樣()
    {
        for (var seed = 1; seed <= 8; seed++)
        {
            var (zm, again) = (new ZoneManager(seed), new ZoneManager(seed));
            var bare = new List<string>();
            foreach (var v in zm.Villages)
            {
                var (name, end) = (zm.TownName(v.x, v.y), zm.SettlementAt(v.x, v.y)!.Suffix);
                Assert.Equal(name, again.TownName(v.x, v.y));
                // 郊外也算那個聚落的
                Assert.Equal(name, zm.TownName(v.x + 1, v.y));
                Assert.EndsWith(end, name);
                bare.Add(name[..^end.Length]);
                var own = Names.Towns(zm.Nations.RaceAt(v.x / ZoneManager.ZonesPerCell, v.y / ZoneManager.ZonesPerCell).Id);
                Assert.True(own.Contains(bare[^1]) || own.All(bare.Contains) && Names.Towns("Human").Contains(bare[^1]), name);
            }
            Assert.Equal(bare.Count, bare.Distinct().Count());
        }
        // 聚落的名字跟人名、國名都不重複
        var towns = Races.All.SelectMany(r => Names.Towns(r.Id)).ToList();
        Assert.Equal(towns.Count, towns.Distinct().Count());
        Assert.Empty(towns.Intersect(Races.All.SelectMany(r => Names.People(r.Id).Concat(Names.Nations(r.Id)))));
    }

    [Fact]
    public void 聲望與恩怨存檔讀檔()
    {
        var g = Quiet();
        var goat = Put(g, "Goat", 5, 5);
        g.Reputations["Prey"] = 123;
        goat.GetPart<Brain>()!.AddOpinion(g.Player, OpinionKind.Attack, 0);
        Assert.Equal(-75, g.FeelingOf(goat, g.Player));
        var back = ConditionTests.Reload(g);
        Assert.Equal(123, back.ReputationWith("Prey"));
        Assert.Equal(-75, back.FeelingOf(back.Zone.Creatures.Single(o => o.Blueprint == "Goat"), back.Player));
    }
}
