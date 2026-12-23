using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V10 全部拿走：腳下與箱子、屍體與家具不拿、太重照樣拿、有新的敵人就停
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
    public void 腳下全部拿走_屍體與箱子留著_一樣花一個動作()
    {
        var g = Quiet();
        foreach (var b in new[] { "IronLongSword", "Club", "LeatherCap", "Corpse", "Chest" }) Drop(g, b);
        var before = g.Actions.Segments;
        g.TakeAll(null);
        Assert.Equal(new[] { "Chest", "Corpse" }, g.TakeableHere.Select(o => o.Blueprint).Order());
        Assert.Equal(3, g.Bag.Objects.Count(o => o.Blueprint is "IronLongSword" or "Club" or "LeatherCap"));
        Assert.Equal(before + 3 * ActionManager.SegmentsPerTurn, g.Actions.Segments);
    }

    [Fact]
    public void 太重照樣拿_最後只寫一次()
    {
        var g = Quiet();
        for (var i = 0; i < 3; i++) Drop(g, "Club").GetPart<Physics>()!.Weight = 300 + i;
        g.TakeAll(null);
        Assert.Empty(g.TakeableHere);
        Assert.Equal(1, g.Log.Count(l => l == "你帶的東西太重，走不動了。"));
    }

    [Fact]
    public void 箱子裡全部拿走_不花時間()
    {
        var g = Quiet();
        var (dx, dy) = TestData.FreeDir(g);
        var chest = GameObjectFactory.Create("Chest", new Random(1));
        var box = chest.GetPart<Inventory>()!;
        box.Objects.Clear();
        foreach (var b in new[] { "IronLongSword", "Club", "Corpse" }) box.Add(GameObjectFactory.Create(b));
        g.Zone.Add(chest, g.Player.X + dx, g.Player.Y + dy);
        g.TakeAll(chest);
        Assert.Equal("Corpse", Assert.Single(box.Objects).Blueprint);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 撿到一半看到新的敵人就停()
    {
        var g = Quiet();
        foreach (var b in new[] { "IronLongSword", "Club", "LeatherCap", "LeatherBoots" }) Drop(g, b).GetPart<Physics>()!.Owner = "村民";
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(GameObjectFactory.Create("Villager"), g.Player.X + dx, g.Player.Y + dy);
        g.TakeAll(null);
        // 看到的村民翻臉：拿了第一樣就停
        Assert.Equal(3, g.TakeableHere.Count);
        Assert.Contains("你停下撿東西，因為看到村民。", g.Log);
    }
}
