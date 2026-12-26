using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V10 全部拿走：腳下與箱子、只有屍體不拿、一樣一個動作、有敵人就不開始或停下
public class TakeAllTests
{
    public TakeAllTests() => TestData.Load();

    private static GameState Quiet(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        foreach (var o in g.TakeableHere) g.Zone.Remove(o);
        return g;
    }

    private static GameObject Drop(GameState g, string blueprint)
    {
        var o = GameObjectFactory.Create(blueprint, new Random(1));
        g.Zone.Add(o, g.Player.X, g.Player.Y);
        return o;
    }

    [Fact]
    public void 腳下全部拿走_只有屍體留著_一樣花一個動作()
    {
        var g = Quiet();
        foreach (var b in new[] { "BronzeBattleAxe", "Club", "LeatherCap", "Corpse", "Chest" }) Drop(g, b);
        var before = g.Actions.Segments;
        g.TakeAll(null);
        Assert.Equal("Corpse", Assert.Single(g.TakeableHere).Blueprint);
        Assert.Equal(4, g.Bag.Objects.Count(o => o.Blueprint is "BronzeBattleAxe" or "Club" or "LeatherCap" or "Chest"));
        Assert.Equal(before + 4 * ActionManager.SegmentsPerTurn, g.Actions.Segments);
    }

    [Fact]
    public void 拿了會太重_先讓畫面問_拿完只寫一次()
    {
        var g = Quiet();
        Drop(g, "LeatherCap");
        Assert.False(g.TakeAllOverloads(null));
        for (var i = 0; i < 3; i++) Drop(g, "Club").GetPart<Physics>()!.Weight = 300 + i;
        Assert.True(g.TakeAllOverloads(null));
        g.TakeAll(null);
        Assert.Empty(g.TakeableHere);
        // 本來就太重：不再問
        Drop(g, "Club");
        Assert.False(g.TakeAllOverloads(null));
        Assert.Equal(1, g.Log.Count(l => l == "你帶的東西太重，走不動了。"));
    }

    [Fact]
    public void 只拿平常會自動撿的_其他留著()
    {
        var g = Quiet();
        foreach (var b in new[] { "Coin", "Club", "LeatherCap" }) Drop(g, b);
        Assert.Equal("Coin", Assert.Single(g.TakeAllOf(null, auto: true)).Blueprint);
        g.SetAutoPick(g.TakeableHere.First(o => o.Blueprint == "Club"), true);
        g.TakeAll(null, auto: true);
        Assert.Equal("LeatherCap", Assert.Single(g.TakeableHere).Blueprint);
    }

    [Fact]
    public void 箱子裡全部拿走_一樣也花一個動作()
    {
        var g = Quiet();
        var (dx, dy) = TestData.FreeDir(g);
        var chest = GameObjectFactory.Create("Chest", new Random(1));
        var box = chest.GetPart<Inventory>()!;
        box.Objects.Clear();
        foreach (var b in new[] { "BronzeBattleAxe", "Club", "Corpse" }) box.Add(GameObjectFactory.Create(b));
        g.Zone.Add(chest, g.Player.X + dx, g.Player.Y + dy);
        g.TakeAll(chest);
        Assert.Equal("Corpse", Assert.Single(box.Objects).Blueprint);
        Assert.Equal(2 * ActionManager.SegmentsPerTurn, g.Actions.Segments);
    }

    [Fact]
    public void 看得到敵人就不讓開始()
    {
        var g = Quiet();
        foreach (var b in new[] { "BronzeBattleAxe", "Club" }) Drop(g, b);
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(GameObjectFactory.Create("Wolf"), g.Player.X + dx, g.Player.Y + dy);
        g.TakeAll(null);
        Assert.Equal(2, g.TakeableHere.Count);
        Assert.Equal(0, g.Actions.Segments);
        Assert.Equal("看到狼，不能開始撿東西。", g.Log[^1]);
    }

    [Fact]
    public void 撿到一半看到敵人就停()
    {
        var g = Quiet();
        foreach (var b in new[] { "BronzeBattleAxe", "Club", "LeatherCap", "LeatherBoots" }) Drop(g, b).GetPart<Physics>()!.Owner = "Village:1.1";
        var (dx, dy) = TestData.FreeDir(g);
        var villager = GameObjectFactory.Create("Villager");
        // 之前偷過（−30），再闖入一次（−25）就超過 −50
        villager.GetPart<Brain>()!.Faction = "Village:1.1";
        villager.GetPart<Brain>()!.AddOpinion(g.Player, OpinionKind.Theft, g.TurnsSurvived, 1.5);
        g.Zone.Add(villager, g.Player.X + dx, g.Player.Y + dy);
        Assert.False(g.IsHostile(villager));
        g.TakeAll(null);
        // 看到的村民翻臉：拿了第一樣就停
        Assert.Equal(3, g.TakeableHere.Count);
        Assert.Contains("你停下撿東西，因為看到村民。", g.Log);
    }
}
