using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// G13 溺水：不會游泳的在深水連待 10 回合溺死，離開重新算；會游泳的不受影響；開始時說剩幾回合，剩 3 警告；自動走與尋路避開深水
public class DrowningTests
{
    public DrowningTests() => TestData.Load();

    private static GameState Quiet()
    {
        var g = new GameState(5) { UseLight = false };
        g.Actions.VaryEnergy = false;
        g.Options.AskBeforeSwimming = false;
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        TestData.NeverThirsty(g);
        TestData.Look(g);
        return g;
    }

    private static void AddDeep(GameState g, int x, int y)
    {
        var pool = GameObjectFactory.Create("Pool");
        var v = pool.GetPart<LiquidVolume>()!;
        (v.Contents, v.Volume, v.Lasting) = ("Water:1000", 3000, true);
        v.Refresh();
        g.Zone.Add(pool, x, y);
    }

    private static (int dx, int dy) DeepBeside(GameState g)
    {
        var (dx, dy) = TestData.FreeDir(g);
        AddDeep(g, g.Player.X + dx, g.Player.Y + dy);
        return (dx, dy);
    }

    [Fact]
    public void 深水開始顯示剩幾回合_剩3回合警告_滿10回合溺死()
    {
        var g = Quiet();
        var (dx, dy) = DeepBeside(g);
        g.PlayerStep(dx, dy);
        var drown = g.Player.GetEffect<DrowningEffect>();
        Assert.NotNull(drown);
        Assert.Contains(g.Log, l => l.Contains("還剩 10 回合就會溺死"));
        Assert.True(g.Player.HasEffect<SwimmingEffect>());
        var guard = 0;
        while (drown!.TurnsLeft > DrowningEffect.WarnAt && !g.PlayerDead && guard++ < 40) g.Wait();
        Assert.Equal(DrowningEffect.WarnAt, drown.TurnsLeft);
        Assert.False(g.PlayerDead);
        Assert.Contains(g.Warnings, w => w.Title == "快要溺水" && w.Text.Contains("還剩 3 回合"));
        guard = 0;
        while (!g.PlayerDead && guard++ < 20) g.Wait();
        Assert.True(g.PlayerDead);
        Assert.Contains(g.Log, l => l.Contains("溺死了"));
    }

    [Fact]
    public void 離開深水重新計算_會游泳的生物不會溺水()
    {
        var g = Quiet();
        var (dx, dy) = DeepBeside(g);
        g.PlayerStep(dx, dy);
        var drown = g.Player.GetEffect<DrowningEffect>()!;
        drown.TurnsLeft = 1;
        // 旁邊是一格上岸的地方：找一格不是深水的空地走過去
        var land = GameState.Neighbors(g.Player.X, g.Player.Y).First(p => Zone.Inside(p.x, p.y) && !g.Zone.IsDeep(p.x, p.y)
            && g.Zone.CanEnter(g.Player, p.x, p.y));
        var (sx, sy) = (land.x - g.Player.X, land.y - g.Player.Y);
        g.PlayerStep(sx, sy);
        Assert.False(g.Player.HasEffect<DrowningEffect>());
        // 再走回深水：重新從 10 算起
        g.PlayerStep(-sx, -sy);
        var again = g.Player.GetEffect<DrowningEffect>()!;
        Assert.True(again.TurnsLeft > 1 && again.TurnsLeft <= DrowningEffect.Turns);

        // 鱷魚（Swims）與河魚（WaterOnly）在深水裡不會溺水
        var g2 = Quiet();
        AddDeep(g2, g2.Player.X + 2, g2.Player.Y);
        var croc = GameObjectFactory.Create("Croc");
        var fish = GameObjectFactory.Create("RiverFish");
        g2.Zone.Add(croc, g2.Player.X + 2, g2.Player.Y);
        g2.Zone.Add(fish, g2.Player.X + 2, g2.Player.Y);
        Assert.False(croc.HasEffect<DrowningEffect>());
        Assert.False(fish.HasEffect<DrowningEffect>());
        for (var i = 0; i < 15; i++) g2.Wait();
        Assert.False(croc.IsDead);
        Assert.False(fish.IsDead);
    }

    [Fact]
    public void 不會游泳的生物在深水會溺死_自動走與尋路避開深水()
    {
        var g = Quiet();
        AddDeep(g, g.Player.X + 1, g.Player.Y);
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 1, g.Player.Y);
        Assert.True(wolf.HasEffect<DrowningEffect>());
        for (var i = 0; i < 25; i++) g.Wait();
        Assert.True(wolf.IsDead);

        // 自動走與尋路都不會走進深水；會游泳的可以
        var g2 = Quiet();
        var deep = (g2.Player.X + 1, g2.Player.Y);
        AddDeep(g2, deep.Item1, deep.Item2);
        Assert.False(Pathfinder.StaysAshore(g2.Zone, g2.Player, deep.Item1, deep.Item2));
        g2.Player.ApplyEffect(new SwimmingEffect());
        Assert.False(Pathfinder.StaysAshore(g2.Zone, g2.Player, deep.Item1, deep.Item2));
        var walker = GameObjectFactory.Create("Wolf");
        g2.Zone.Add(walker, g2.Player.X, g2.Player.Y + 1);
        var step = Pathfinder.Chase(g2.Zone, walker, g2.Player);
        Assert.True(step == null || (walker.X + step.Value.dx, walker.Y + step.Value.dy) != deep);
        var croc = GameObjectFactory.Create("Croc");
        Assert.True(Pathfinder.StaysAshore(g2.Zone, croc, deep.Item1, deep.Item2));
    }
}
