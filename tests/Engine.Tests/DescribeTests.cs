using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// V7 換裝差別、V8 目標與查看的一行
public class DescribeTests
{
    public DescribeTests() => TestData.Load();

    private static BodySlot Slot(string id) => Body.Slots.First(s => s.Id == id);
    private static List<string> Changes(string old, string now, string slot) =>
        GearCompare.Changes(GameObjectFactory.Create(old), GameObjectFactory.Create(now), Slot(slot));

    [Fact]
    public void 換裝只寫有變的()
    {
        Assert.Equal(new[] { "傷害 1～3 → 1～4", "力量加成 +1 → +2" }, Changes("BronzeLongSword", "IronLongSword", "RightHand"));
        Assert.Empty(Changes("BronzeDagger", "Club", "RightHand"));
        Assert.Equal(new[] { "每發多偏 11 → 5 度" }, Changes("ShortBow", "CompoundBow", Body.RightMissileSlot));
        // 盾換成武器：沒有的寫無或 0
        Assert.Equal(new[] { "傷害 無 → 1～2", "力量加成 0 → +1", "格擋時護甲值 +1 → 0", "閃避值 -1 → 0" }, Changes("WoodenShield", "Club", "LeftHand"));
    }

    private static (GameState G, GameObject Wolf) WithWolf()
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        var (dx, dy) = TestData.FreeDir(g);
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + dx, g.Player.Y + dy);
        g.SetTarget(wolf);
        return (g, wolf);
    }

    [Fact]
    public void 目標寫態度難度傷勢_沒有生命數字()
    {
        var (g, wolf) = WithWolf();
        Assert.Equal("狼（敵對，普通，完好）", g.TargetText(wolf));
        wolf.GetStat(Stats.Hitpoints)!.Penalty = 1;
        Assert.Equal("狼（敵對，普通，輕傷）", g.TargetText(wolf));
        wolf.GetStat(Stats.Level)!.BaseValue = 30;
        Assert.Equal("敵對，不可能，輕傷", g.ConditionOf(wolf));
        Assert.Equal("完好", g.ConditionOf(g.Player));
    }

    [Fact]
    public void 失明時目標只寫名字_走到看不見的地方照樣寫()
    {
        var (g, wolf) = WithWolf();
        g.Player.ApplyEffect(new BlindEffect { Duration = 5 });
        Assert.Equal("狼", g.TargetText(wolf));
        g.Player.RemoveEffects(_ => true);
        Assert.Equal("狼（敵對，普通，完好）", g.TargetText(wolf));
        var (x, y) = (from hx in Enumerable.Range(0, Zone.Width) from hy in Enumerable.Range(0, Zone.Height)
            where !g.Visible[hx, hy] && g.Zone.CanEnter(wolf, hx, hy) select (hx, hy)).First();
        g.Zone.Remove(wolf);
        g.Zone.Add(wolf, x, y);
        Assert.Equal("狼（敵對，普通，完好）", g.TargetText(wolf));
    }
}
