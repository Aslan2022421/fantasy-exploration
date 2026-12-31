using FantasyExploration.Engine;
using Xunit.Abstractions;

namespace FantasyExploration.Engine.Tests;

// 會繁殖的蚯蚓（Breeder）
public class BreederTests
{
    private readonly ITestOutputHelper output;

    public BreederTests(ITestOutputHelper output)
    {
        TestData.Load();
        this.output = output;
    }

    // 不會自己走動的一隻，旁邊只有空地
    private static GameObject Worm(GameState g, int dx, int dy)
    {
        var o = GameObjectFactory.Create("Earthworm");
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        TestData.SetHostile(o, false);
        return o;
    }

    private static List<GameObject> Worms(GameState g) => g.Zone.Creatures.Where(o => o.Blueprint == "Earthworm" && !o.IsDead).ToList();
    private static int ChanceOf(GameObject o) => o.GetPart<Breeder>()!.Chance;

    [Fact]
    public void 數值照借的那一隻()
    {
        var o = GameObjectFactory.Create("Earthworm");
        Assert.Equal((7, 18, 4, 125), (o.Stat(Stats.Level), o.Stat(Stats.Hitpoints), o.ArmorValue, o.Stat(Stats.Speed)));
        Assert.Equal((20, 10, 25, 4), (o.Stat(Stats.Strength), o.Stat(Stats.Agility), o.Stat(Stats.Constitution), o.Stat(Stats.Intelligence)));
        Assert.Equal((5, 50), (ChanceOf(o), o.GetPart<Breeder>()!.ReductionChance));
        Assert.Equal((1, 3, WeaponKind.Axe), (o.GetPart<MeleeWeapon>()!.MinDamage, o.GetPart<MeleeWeapon>()!.MaxDamage, WeaponKinds.Of(o)));
        // 7 級 ÷ 2 × 50
        Assert.Equal(175, GameState.XpValue(o));
    }

    [Fact]
    public void 生一隻就少一_小的接下降過的機率_一半再少一()
    {
        var g = ConditionTests.Field();
        var less = 0;
        const int times = 400;
        for (var i = 0; i < times; i++)
        {
            var worm = Worm(g, 15, 0);
            worm.GetPart<Breeder>()!.Chance = 100;
            worm.ApplyEffect(new ParalyzedEffect { Duration = Effect.Indefinite });
            g.Wait();
            var child = Assert.Single(Worms(g).Where(o => o != worm));
            Assert.Equal(1, Math.Max(Math.Abs(child.HomeOf().x - (g.Player.X + 15)), Math.Abs(child.HomeOf().y - g.Player.Y)));
            Assert.Equal(99, ChanceOf(worm));
            Assert.InRange(ChanceOf(child), 98, 99);
            if (ChanceOf(child) == 98) less++;
            foreach (var o in Worms(g)) g.Zone.Remove(o);
        }
        Assert.InRange(less, times * 0.42, times * 0.58);
    }

    [Fact]
    public void 旁邊沒有空格就不生_機率也不少()
    {
        var g = ConditionTests.Field();
        var worm = Worm(g, 15, 0);
        foreach (var (x, y) in GameState.Neighbors(worm.X, worm.Y)) g.Zone.Add(GameObjectFactory.Create("HouseWall"), x, y);
        worm.GetPart<Breeder>()!.Chance = 100;
        for (var i = 0; i < 20; i++) g.Wait();
        Assert.Equal((1, 100), (Worms(g).Count, ChanceOf(worm)));
    }

    [Fact]
    public void 小的跟父母同一派_打同一個目標_跟同一個隊長()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        var (worm, leader) = (Worm(g, 15, 0), ConditionTests.Put(g, "Goat", 20, 5, hostile: false));
        TestData.SetHostile(worm, true);
        worm.GetPart<Brain>()!.TargetId = Brain.PlayerTarget;
        Follower.Follow(worm, leader);
        worm.GetPart<Breeder>()!.Chance = 100;
        g.Wait();
        var child = Assert.Single(Worms(g).Where(o => o != worm));
        Assert.Equal(("Goblins", Brain.PlayerTarget, leader), (child.GetPart<Brain>()!.Faction, child.GetPart<Brain>()!.TargetId, child.GetPart<Follower>()!.Leader));
    }

    // 期望值：N(c) ＝ 1.5 N(c−1) ＋ 0.5 N(c−2)，N(0) ＝ N(−1) ＝ 1，所以 5% 的一隻最後平均 19.8 隻、最多 32 隻
    [Fact]
    public void 繁殖會自己停下來_一隻平均變二十隻()
    {
        var g = ConditionTests.Field();
        g.Player.RemovePart(g.Player.GetPart<NaturalHealing>()!);
        const int families = 24;
        var rng = new Random(8);
        var totals = new List<int>();
        for (var f = 0; f < families; f++)
        {
            Worm(g, 20, 0);
            // 只跑回合結束的那一步，幾千回合才跑得快；代替走動的是隨機換一格，不然中間的會被圍住生不出來
            var turns = 0;
            while (Worms(g).Any(o => ChanceOf(o) > 0) && turns < 20_000)
            {
                turns++;
                foreach (var o in Worms(g))
                {
                    g.Zone.TryMove(o, rng.Next(Zone.Width), rng.Next(Zone.Height));
                    Tick(o, rng);
                }
            }
            Assert.All(Worms(g), o => Assert.True(ChanceOf(o) <= 0));
            totals.Add(Worms(g).Count);
            foreach (var o in Worms(g)) g.Zone.Remove(o);
        }
        output.WriteLine($"{families} 窩：平均 {totals.Average():0.0} 隻，最少 {totals.Min()}，最多 {totals.Max()}");
        Assert.InRange(totals.Average(), 16, 24);
        Assert.InRange(totals.Max(), 20, 32);
    }

    private static void Tick(GameObject o, Random rng)
    {
        var e = EndTurnEvent.FromPool();
        e.Rng = rng;
        o.FireEvent(e);
        e.Return();
    }

    [Fact]
    public void 真的遊戲裡跑兩百回合_會變多但不超過上限()
    {
        var g = ConditionTests.Field();
        Worm(g, 20, 0);
        var counts = new List<string>();
        for (var turn = 1; turn <= 200; turn++)
        {
            g.Wait();
            if (turn % 20 == 0) counts.Add($"{turn}:{Worms(g).Count}");
        }
        output.WriteLine(string.Join(' ', counts));
        Assert.InRange(Worms(g).Count, 2, 32);
        Assert.All(Worms(g), o => Assert.True(ChanceOf(o) < 5));
    }

    [Fact]
    public void 人離開停住的區不繁殖_回來也不補()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        var home = g.Zone;
        var worm = Worm(g, 15, 0);
        var (wx, wy) = (home.WX, home.WY);
        TestData.Travel(g, wx + 3, wy, turns: 0);
        for (var i = 0; i < GameState.ZoneStaysActiveTurns + 2; i++) g.Wait();
        worm.GetPart<Breeder>()!.Chance = 100;
        var before = home.Creatures.Count;
        Assert.False(g.IsRunning(home));
        for (var i = 0; i < 30; i++) g.Wait();
        TestData.Travel(g, wx, wy, turns: 0);
        Assert.False(g.PlayerDead);
        Assert.Equal((before + 1, 100), (home.Creatures.Count, ChanceOf(worm)));
        // 又開始跑就接著生
        g.Wait();
        g.Wait();
        Assert.InRange(ChanceOf(worm), 97, 99);
    }

    [Fact]
    public void 存讀檔_剩下的機率還在()
    {
        var g = ConditionTests.Field();
        var worm = Worm(g, 15, 0);
        worm.GetPart<Breeder>()!.Chance = 2;
        Worm(g, 20, 0).GetPart<Breeder>()!.Chance = -1;
        Assert.Equal(new[] { -1, 2 }, Worms(ConditionTests.Reload(g)).Select(ChanceOf).Order());
    }

    [Fact]
    public void 出現在第二階的洞穴()
    {
        var rng = new Random(4);
        var rolls = Enumerable.Range(0, 20_000).SelectMany(_ => Populations.Roll("Cave 2", rng)).Where(p => p.Blueprint == "Earthworm").Select(p => p.Count).ToList();
        // 一區挑 3 次，每次 55 份裡的 5 份
        Assert.InRange(rolls.Count / 20_000.0, 0.25, 0.295);
        Assert.Equal((1, 3), (rolls.Min(), rolls.Max()));
        Assert.All(new[] { "Cave 1", "Cave 3", "Cave 4", "Cave 5", "Cave 7" }, t =>
            Assert.DoesNotContain(Enumerable.Range(0, 1000).SelectMany(_ => Populations.Roll(t, rng)), p => p.Blueprint == "Earthworm"));
    }
}

internal static class HomeHelp
{
    // 第一次放進區裡的那一格
    public static (int x, int y) HomeOf(this GameObject o) => (o.GetPart<Brain>()!.HomeX, o.GetPart<Brain>()!.HomeY);
}
