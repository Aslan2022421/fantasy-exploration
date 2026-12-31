using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 圍攻（Swarmer）：同伴圍著同一個目標時，第二隻起每隻讓近戰命中與穿透 +1
public class SwarmTests
{
    public SwarmTests() => TestData.Load();

    private static GameState Field()
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true)).ToList()) g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 20, 12);
        return g;
    }

    private static GameObject Put(GameState g, string blueprint, int dx, int dy)
    {
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return o;
    }

    private static int Bonus(GameState g, GameObject o) => o.GetPart<Swarmer>()!.BonusAgainst(g.Player);

    [Fact]
    public void 第二隻同伴起每隻加一_狼和哥布林一起算()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 1, 0);
        Assert.Equal(0, Bonus(g, wolf));
        Put(g, "Wolf", -1, 0);
        Assert.Equal(0, Bonus(g, wolf));
        var goblin = Put(g, "Goblin", 0, 1);
        Assert.Equal((1, 1), (Bonus(g, wolf), Bonus(g, goblin)));
        Put(g, "Goblin", 0, -1);
        Assert.Equal(2, Bonus(g, wolf));
    }

    [Fact]
    public void 離遠的_不敵對的_不會圍攻的都不算()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 1, 0);
        Put(g, "Wolf", -1, 0);
        Put(g, "Wolf", 0, 2);
        Put(g, "Goat", 0, -1);
        Assert.Equal(0, Bonus(g, wolf));
        Put(g, "Goblin", 1, 1);
        Assert.Equal(1, Bonus(g, wolf));
        // 自己不在旁邊就沒有
        Assert.Equal(0, Bonus(g, Put(g, "Wolf", 5, 0)));
        g.Reputations["Goblins"] = 0;
        Assert.Equal(0, Bonus(g, wolf));
    }

    [Fact]
    public void 命中率與穿透率真的提高_查看寫得出來()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 1, 0);
        MeleeResult Hit()
        {
            var rng = new Random(1);
            for (;;) if (MeleeCombat.Resolve(wolf, g.Player, wolf.GetPart<MeleeWeapon>()!, rng) is { Hit: true, Critical: false, BlockedByShield: false } r) return r;
        }
        var alone = Hit();
        Assert.Contains("現在 +0", g.SwarmTextOf(wolf));
        foreach (var (dx, dy) in new[] { (-1, 0), (0, 1), (0, -1) }) Put(g, "Wolf", dx, dy);
        var together = Hit();
        Assert.Equal(alone.HitPercent + 10, together.HitPercent);
        Assert.True(together.PenetrationPercent > alone.PenetrationPercent);
        Assert.Contains("現在 +2", g.SwarmTextOf(wolf));
        Assert.Equal("", g.SwarmTextOf(Put(g, "Goat", 3, 3)));
    }
}
