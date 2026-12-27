using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W1 派系與好感：好感門檻、聲望五級、各派對各派、每個村子自成一派、舊存檔翻臉的村民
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
        Assert.Equal("開局村", g.FactionName(mine));
        Assert.StartsWith("村莊（開局村往", g.FactionName(theirs));
        Assert.Equal(g.World.Villages.Count, g.World.Villages.Select(v => g.VillageName(v.x, v.y)).Distinct().Count());
        // 村子裡的家具是那一派的
        Assert.All(g.Zone.AllObjects().Where(o => o.Blueprint == "Bed"), b => Assert.Equal(mine, b.Owner));
    }

    [Fact]
    public void 村莊名稱寫跟開局村的相對位置()
    {
        var g = Quiet();
        var (x, y) = g.World.Villages[0];
        Assert.Equal("村莊（開局村往東 3 格）", g.VillageName(x + 9, y));
        Assert.Equal("村莊（開局村往西 1 格、往北 2 格）", g.VillageName(x - 3, y - 6));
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

    // 第 22 版：Brain 存的是 Hostile、Friendly、Group，東西的主人是「村民」
    [Fact]
    [Trait("Speed", "Slow")]
    public void 舊存檔翻臉的村民讀進來仍敵對_其他人照派系()
    {
        var g = new GameState(3);
        var path = Path.Combine(Path.GetTempPath(), $"fe-v22-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 22;
            root.Remove("Reputations");
            var angry = 0;
            foreach (var o in root["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()).Select(o => o!.AsObject()))
            {
                o.Remove("Id");
                foreach (var p in o["Parts"]!.AsArray().Select(p => p!.AsObject()))
                {
                    if (p.ContainsKey("Owner")) p["Owner"] = "村民";
                    if ((string?)p["Type"] != "Brain") continue;
                    foreach (var key in new[] { "Faction", "Opinions", "Calm" }) p.Remove(key);
                    if ((string?)o["Blueprint"] == "Villager" && angry++ == 0) { p["Hostile"] = "True"; p["Friendly"] = "False"; }
                }
            }
            File.WriteAllText(path, root.ToJsonString());
            var back = SaveGame.Load(path)!;
            var home = Factions.OfVillage(back.Zone.WX, back.Zone.WY);
            var villagers = back.Zone.Creatures.Where(o => o.HasPart<Talker>()).ToList();
            Assert.All(villagers, v => Assert.Equal(home, v.GetPart<Brain>()!.Faction));
            Assert.Single(villagers, v => back.IsHostile(v));
            Assert.All(back.Zone.AllObjects().Where(o => o.Blueprint is "Bed" or "Chest"), o => Assert.Equal(home, o.Owner));
        }
        finally { File.Delete(path); }
    }
}
