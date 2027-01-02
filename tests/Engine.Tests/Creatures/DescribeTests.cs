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
        Assert.Equal(new[] { "傷害 1～3 → 2～4", "力量加成 +1 → +3" }, Changes("CopperLongSword", "BronzeBattleAxe", "RightHand"));
        Assert.Equal(new[] { "重量 1 → 5" }, Changes("CopperDagger", "Club", "RightHand"));
        Assert.Equal(new[] { "每發多偏 11 → 5 度", "重量 3 → 5" }, Changes("ShortBow", "CompoundBow", Body.RightMissileSlot));
        // 握在手上的盾換成武器；綁手臂的盾只是拿著，本來就沒有作用
        Assert.Equal(new[] { "力量加成 0 → +1", "格擋時護甲值 +3 → 0", "閃避值 -2 → 0", "重量 12 → 5" }, Changes("SteelShield", "Club", "LeftHand"));
        Assert.Equal(new[] { "力量加成 0 → +1" }, Changes("WoodenShield", "Club", "LeftHand"));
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
    public void 目標先寫傷勢再寫態度難度_沒有生命數字()
    {
        var (g, wolf) = WithWolf();
        Assert.Equal("狼（完好，敵對，普通）", g.TargetText(wolf));
        wolf.GetStat(Stats.Hitpoints)!.Penalty = 1;
        Assert.Equal("狼（輕傷，敵對，普通）", g.TargetText(wolf));
        wolf.GetStat(Stats.Level)!.BaseValue = 30;
        Assert.Equal("敵對，不可能，輕傷", g.ConditionOf(wolf));
        Assert.Equal("完好", g.ConditionOf(g.Player));
    }

    [Fact]
    public void 溫和的生物查看時多一行性情()
    {
        var g = new GameState(3);
        foreach (var id in new[] { "Glowfish", "RiverFish", "LizardMan" })
            Assert.Equal("性情：溫順", GameState.DemeanorOf(GameObjectFactory.Create(id)));
        foreach (var id in new[] { "Wolf", "Goblin", "Goat", "OakTree", "Villager", "Merchant" })
            Assert.Equal("", GameState.DemeanorOf(GameObjectFactory.Create(id)));
        Assert.Equal("", GameState.DemeanorOf(g.Player));
        // 村莊的人對冒險者是溫和的
        var villager = GameObjectFactory.Create("Villager");
        villager.GetPart<Brain>()!.Faction = "Village:1.1";
        Assert.Equal("性情：溫順", GameState.DemeanorOf(villager));
    }
}
