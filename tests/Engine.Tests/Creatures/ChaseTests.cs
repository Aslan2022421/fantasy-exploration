using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// U7 追殺：追不到就放棄、找不到路等一下再放棄
public class ChaseTests
{
    public ChaseTests() => TestData.Load();

    // 冒險者四周用岩石圍起來，敵人在外面
    private static (GameState g, GameObject foe, Brain brain) Walled(string blueprint)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) g.Zone.Add(GameObjectFactory.Create("Rock"), g.Player.X + dx, g.Player.Y + dy);
        var foe = ConditionTests.Put(g, blueprint, 12, 0);
        var brain = foe.GetPart<Brain>()!;
        brain.Locked = true;
        return (g, foe, brain);
    }

    [Theory]
    [InlineData("Goblin", 6)]
    [InlineData("Wolf", 13)]
    public void 放棄的機率照智力(string blueprint, int percent) =>
        Assert.Equal(percent, GameState.GiveUpPercent(GameObjectFactory.Create(blueprint)));

    [Fact]
    public void 放棄機率至少百分之一()
    {
        var o = GameObjectFactory.Create("Goblin");
        o.GetStat(Stats.Intelligence)!.BaseValue = 40;
        Assert.Equal(1, GameState.GiveUpPercent(o));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 追八次以內不放棄_之後每次放棄的比例跟公式一致()
    {
        var g = ConditionTests.Field();
        var wolf = ConditionTests.Put(g, "Wolf", 30, 0);
        // 每次都放回 30 格外：一直追不到，而且超過 15 格看不到，不會重新鎖定
        wolf.GetStat(Stats.MoveSpeed)!.BaseValue = 100;
        var brain = wolf.GetPart<Brain>()!;
        int gaveUp = 0, tries = 0;
        for (var round = 0; round < 600; round++)
        {
            (brain.Locked, brain.ChaseTurns, brain.WaitTurns) = (true, 0, 0);
            for (var i = 0; i < 8; i++)
            {
                g.Zone.TryMove(wolf, g.Player.X + 30, 12);
                g.Wait();
                Assert.True(brain.Locked);
            }
            for (var i = 0; i < 6 && brain.Locked; i++)
            {
                g.Zone.TryMove(wolf, g.Player.X + 30, 12);
                g.Wait();
                tries++;
                if (!brain.Locked) gaveUp++;
            }
        }
        Assert.InRange(gaveUp * 100.0 / tries, 11, 15);
    }

    [Fact]
    public void 打中冒險者就重新算()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var wolf = ConditionTests.Put(g, "Wolf", 1, 0);
        var brain = wolf.GetPart<Brain>()!;
        (brain.Locked, brain.ChaseTurns) = (true, 50);
        for (var i = 0; i < 30 && brain.ChaseTurns > 0; i++) g.Wait();
        Assert.Equal((0, true), (brain.ChaseTurns, brain.Locked));
    }

    [Fact]
    public void 找不到路先等一到三回合_還是沒路就放棄()
    {
        var (g, _, brain) = Walled("Goblin");
        // 岩石擋住視線，放棄之後看不到冒險者，不會再鎖定
        g.Wait();
        Assert.InRange(brain.WaitTurns, 1, 3);
        Assert.True(brain.Locked);
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.False(brain.Locked);
    }

    [Fact]
    public void 關在屋裡打不開門的狼會放棄_會開門的不會()
    {
        foreach (var (blueprint, givesUp) in new[] { ("Wolf", true), ("Goblin", false) })
        {
            var g = ConditionTests.Field();
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Add(GameObjectFactory.Create(y == 12 ? "Door" : "Rock"), g.Player.X + 4, y);
            var foe = ConditionTests.Put(g, blueprint, 8, 0);
            foe.GetPart<Brain>()!.Locked = true;
            for (var i = 0; i < 6; i++) g.Wait();
            Assert.Equal(!givesUp, foe.GetPart<Brain>()!.Locked);
        }
    }

    [Fact]
    public void 放棄之後看得到冒險者會重新鎖定()
    {
        var (g, goblin, brain) = Walled("Goblin");
        for (var i = 0; i < 6; i++) g.Wait();
        Assert.False(brain.Locked);
        foreach (var o in g.Zone.AllObjects().Where(o => o.Blueprint == "Rock").ToList()) g.Zone.Remove(o);
        g.Zone.TryMove(goblin, g.Player.X + 4, 12);
        for (var i = 0; i < 4; i++) g.Wait();
        Assert.True(brain.Locked);
    }
}
