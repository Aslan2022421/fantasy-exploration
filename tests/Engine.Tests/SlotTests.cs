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
}
