using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T4 屍體機率（D7-13）：狼 100、山羊 10、哥布林 90、村民與村長 90；燒死的不留；沒留屍體身上的東西照掉
public class CorpseTests
{
    public CorpseTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    [Theory]
    [InlineData("Wolf", 100)]
    [InlineData("Goat", 10)]
    [InlineData("Goblin", 90)]
    [InlineData("Villager", 90)]
    [InlineData("VillageElder", 90)]
    public void 屍體機率照Qud的同類(string blueprint, int chance) =>
        Assert.Equal(chance, GameObjectFactory.Create(blueprint).GetPart<Corpse>()!.Chance);

    [Fact]
    public void 機率零不留屍體_身上的東西照掉()
    {
        var g = Quiet(2);
        var goblin = GameObjectFactory.Create("Goblin", new Random(1));
        goblin.GetPart<Corpse>()!.Chance = 0;
        var item = Assert.Single(goblin.GetPart<Inventory>()!.Objects);
        g.Zone.Add(goblin, 5, 5);
        Damage.Deal(goblin, 1000, g.Player);
        Assert.True(goblin.IsDead);
        Assert.DoesNotContain(g.Zone.ObjectsAt(5, 5), o => o.HasTag("Corpse"));
        Assert.Contains(item, g.Zone.ObjectsAt(5, 5));
    }

    [Fact]
    public void 機率一百一定留()
    {
        var g = Quiet(3);
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, 5, 5);
        Damage.Deal(wolf, 1000, g.Player);
        Assert.Contains(g.Zone.ObjectsAt(5, 5), o => o.Name == "狼的屍體");
    }

    [Theory]
    [InlineData(DamageTags.Fire)]
    [InlineData(DamageTags.Heat)]
    public void 燒死的不留屍體(string tag)
    {
        var g = Quiet(4);
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, 5, 5);
        Damage.Deal(wolf, 1000, g.Player, new[] { tag });
        Assert.True(wolf.IsDead);
        Assert.DoesNotContain(g.Zone.ObjectsAt(5, 5), o => o.HasTag("Corpse"));
    }
}
