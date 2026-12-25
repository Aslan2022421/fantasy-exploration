using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 穿戴部位（照 Qud 的 Bodies.xml Humanoid，加上每個人都有的遠程、投擲、浮在身邊）與第 1～4 階各部位的衣物（Clothes.xml）
public class SlotTests
{
    public SlotTests()
    {
        TestData.Load();
        GameObjectFactory.LoadXml("""
            <objects>
              <object Name="TFloatingRock" Inherits="Equipment">
                <part Name="Render" DisplayName="浮石" />
                <part Name="Physics" Weight="30" />
                <part Name="Armor" WornOn="Floating" DV="1" />
              </object>
            </objects>
            """);
    }

    private static BodySlot Slot(string id) => Body.Slots.Single(s => s.Id == id);

    [Fact]
    public void 人形的部位都有()
    {
        Assert.Equal(new[] { "頭", "臉", "身體", "背", "右臂", "左臂", "右手", "左手", "雙手", "腳", "右手遠程", "左手遠程", "投擲武器", "身邊" },
            Body.Slots.Select(s => s.Name));
        Assert.Equal(Body.Slots.Length, Body.Slots.Select(s => s.Id).Distinct().Count());
    }

    [Fact]
    public void 浮在身邊的東西算閃避_不算重量()
    {
        var g = new GameState(5);
        var (dodge, weight) = (g.Player.DodgeValue, g.Player.CarriedWeight);
        var rock = g.Bag.Add(GameObjectFactory.Create("TFloatingRock"));
        Assert.Equal(weight + 30, g.Player.CarriedWeight);
        Assert.True(g.Equip(rock, Slot(Body.FloatingSlot)));
        Assert.Equal((dodge + 1, weight), (g.Player.DodgeValue, g.Player.CarriedWeight));
        g.Unequip(Slot(Body.FloatingSlot));
        Assert.Equal((dodge, weight + 30), (g.Player.DodgeValue, g.Player.CarriedWeight));
    }

    // 數值照 Qud 的同一件
    [Theory]
    [InlineData("FaceVeil", "面紗", "Face", 0, 1, 2, 9, "抗熱 +10")]
    [InlineData("BoneHelmet", "骨盔", "Head", 1, 0, 5, 20, "自我 +1")]
    [InlineData("LeatherBackpack", "皮背包", "Back", 0, 0, 10, 75, "負重上限 +20%")]
    [InlineData("ShellHelmet", "殼盔", "Head", 2, -1, 8, 25, "近戰命中率 -5%")]
    [InlineData("SnakeskinArmlet", "蛇皮臂環", "RightArm", 0, 2, 1, 35, "")]
    [InlineData("ShadeLens", "遮光鏡片", "Floating", 0, 1, 1, 35, "")]
    [InlineData("SteelCloak", "鋼織披風", "Back", 1, 0, 6, 200, "")]
    [InlineData("SilkShoes", "絲鞋", "Feet", 0, 1, 1, 35, "移動速度 +20")]
    public void 各部位的東西穿得上(string blueprint, string name, string slot, int av, int dv, int weight, double value, string bonus)
    {
        var g = new GameState(5);
        var o = g.Bag.Add(GameObjectFactory.Create(blueprint));
        var armor = o.GetPart<Armor>()!;
        Assert.Equal((name, av, dv, weight, value, bonus), (o.Name, armor.AV, armor.DV, o.Weight, o.ValueEach, string.Join("、", armor.BonusTexts)));
        Assert.True(g.Equip(o, Slot(slot)));
    }

    [Fact]
    public void 每個部位在掉落表裡都有東西()
    {
        var found = new HashSet<string>();
        for (var tier = 1; tier <= 5; tier++)
            foreach (var blueprint in Populations.BlueprintsIn($"Loot {tier}"))
                found.UnionWith(Body.SlotsFor(GameObjectFactory.Create(blueprint)).Select(s => s.Id));
        Assert.Empty(Body.Slots.Select(s => s.Id).Where(id => id != Body.ThrownSlot).Except(found));
        // 稀有那一張真的抽得到
        for (var tier = 1; tier <= 3; tier++)
            Assert.Contains(Populations.BlueprintsIn($"Armor {tier}R"), b => GameObjectFactory.Get(b).Tags.ContainsKey("NoRelic"));
    }

    // 遺跡照種子現算：底的清單變了，舊存檔的遺物就會換一件
    [Fact]
    public void 新的衣物不當遺物的底()
    {
        Assert.Equal(new[] { 11, 9, 13, 9, 11 }, Enumerable.Range(1, 5).Select(t => Ruins.RelicBases(t).Count));
        Assert.DoesNotContain(Enumerable.Range(1, 5).SelectMany(Ruins.RelicBases), b => GameObjectFactory.Get(b).Tags.ContainsKey("NoRelic"));
    }
}
