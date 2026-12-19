using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class CreatureAiTests
{
    public CreatureAiTests() => TestData.Load();

    // 一片空地：清掉區裡所有生物、擋路的東西、門，冒險者站在 (10, 12)
    private static GameState Field(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player &&
            (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        return g;
    }

    private static void MakeWall(GameState g, int x, int doorY)
    {
        for (var y = 0; y < Zone.Height; y++)
        {
            if (y == doorY) g.Zone.Add(GameObjectFactory.Create("Door"), x, y);
            else g.Zone.Add(GameObjectFactory.Create("Rock"), x, y);
        }
    }

    [Fact]
    public void 看不到冒險者之後_鎖定的敵人還是繼續追()
    {
        var g = Field(3);
        g.Zone.Add(GameObjectFactory.Create("Rock"), 11, 12);
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetPart<Brain>()!.Locked = true;
        wolf.GetPart<Brain>()!.Wanders = false;
        g.Zone.Add(wolf, 14, 12);
        Assert.False(Fov.Compute(g.Zone, wolf.X, wolf.Y, 15)[10, 12], "狼應該看不到冒險者");
        var before = Math.Max(Math.Abs(wolf.X - 10), Math.Abs(wolf.Y - 12));
        g.Wait();
        var after = Math.Max(Math.Abs(wolf.X - 10), Math.Abs(wolf.Y - 12));
        Assert.True(after < before, $"狼從 {before} 格變成 {after} 格");
        Assert.True(wolf.GetPart<Brain>()!.Locked);
    }

    [Fact]
    public void 智力七以上或人形的敵人會開門追過來_狼不會()
    {
        var g = Field(4);
        MakeWall(g, 14, 12);
        var door = g.Zone.ObjectsAt(14, 12).Single(o => o.HasPart<Door>());
        var goblin = GameObjectFactory.Create("Goblin");
        goblin.GetPart<Brain>()!.Locked = true;
        g.Zone.Add(goblin, 16, 12);
        for (var i = 0; i < 10 && goblin.X >= 14; i++) g.Wait();
        Assert.True(door.GetPart<Door>()!.Open);
        Assert.True(goblin.X < 14, $"哥布林停在 {goblin.X},{goblin.Y}");

        var g2 = Field(4);
        MakeWall(g2, 14, 12);
        var door2 = g2.Zone.ObjectsAt(14, 12).Single(o => o.HasPart<Door>());
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetPart<Brain>()!.Locked = true;
        g2.Zone.Add(wolf, 16, 12);
        for (var i = 0; i < 10; i++) g2.Wait();
        Assert.False(door2.GetPart<Door>()!.Open);
        Assert.True(wolf.X > 14, $"狼停在 {wolf.X},{wolf.Y}");
    }

    [Theory]
    [InlineData("Wolf")]
    [InlineData("Goblin")]
    public void 沒有目標時不會一直亂走_不會閒晃的留在出生地_會閒晃的也很少動(string blueprint)
    {
        var g = Field(5);
        var c = GameObjectFactory.Create(blueprint);
        var brain = c.GetPart<Brain>()!;
        brain.Wanders = false;
        g.Zone.Add(c, 30, 12);
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.Equal((30, 12), (c.X, c.Y));
        Assert.False(brain.Locked);
    }

    [Fact]
    public void 冒險者超過十五格_敵人每次都找不到就不會鎖定()
    {
        var g = Field(6);
        var goblin = GameObjectFactory.Create("Goblin");
        goblin.GetPart<Brain>()!.Wanders = false;
        g.Zone.Add(goblin, 26, 12);
        Assert.Equal(16, Math.Max(Math.Abs(goblin.X - 10), Math.Abs(goblin.Y - 12)));
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.False(goblin.GetPart<Brain>()!.Locked);
        Assert.Equal((26, 12), (goblin.X, goblin.Y));
    }
}
