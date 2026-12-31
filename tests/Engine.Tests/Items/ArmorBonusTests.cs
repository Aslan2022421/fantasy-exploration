using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 護甲的其他加成（D7-8，照 Qud 的 Armor）：屬性、移動速度、近戰命中、負重上限的百分比
public class ArmorBonusTests
{
    public ArmorBonusTests()
    {
        TestData.Load();
        GameObjectFactory.LoadXml("""
            <objects>
              <object Name="TBonusHat" Inherits="Equipment">
                <part Name="Render" DisplayName="試帽" />
                <part Name="Armor" WornOn="Head" Strength="2" Intelligence="1" Charisma="1" ToHit="-1" />
              </object>
              <object Name="TBonusPack" Inherits="Equipment">
                <part Name="Render" DisplayName="試背包" />
                <part Name="Armor" WornOn="Back" CarryBonus="20" />
              </object>
              <object Name="TBonusVest" Inherits="Equipment">
                <part Name="Render" DisplayName="試背心" />
                <part Name="Armor" WornOn="Body" CarryBonus="5" />
              </object>
              <object Name="TBonusShoes" Inherits="Equipment">
                <part Name="Render" DisplayName="試鞋" />
                <part Name="Armor" WornOn="Feet" MoveSpeed="20" />
              </object>
            </objects>
            """);
    }

    private static BodySlot Slot(string id) => Body.Slots.Single(s => s.Id == id);
    private static void Wear(GameState g, string blueprint, string slot) => Assert.True(g.Equip(g.Bag.Add(GameObjectFactory.Create(blueprint)), Slot(slot)));

    [Fact]
    public void 屬性與移動速度_穿上加_卸下退回()
    {
        var g = new GameState(5);
        int[] Now() => new[] { Stats.Strength, Stats.Intelligence, Stats.Charisma, Stats.MoveSpeed }.Select(s => g.Player.Stat(s)).ToArray();
        var before = Now();
        Wear(g, "TBonusHat", "Head");
        Wear(g, "TBonusShoes", "Feet");
        Assert.Equal(new[] { before[0] + 2, before[1] + 1, before[2] + 1, before[3] + 20 }, Now());
        g.Unequip(Slot("Head"));
        g.Unequip(Slot("Feet"));
        Assert.Equal(before, Now());
    }

    [Fact]
    public void 負重上限好幾件各乘一次()
    {
        var g = new GameState(5);
        var max = g.Player.MaxCarriedWeight;
        Wear(g, "TBonusPack", "Back");
        Assert.Equal((int)(max * 1.2), g.Player.MaxCarriedWeight);
        Wear(g, "TBonusVest", "Body");
        Assert.Equal((int)(max * 1.2 * 1.05), g.Player.MaxCarriedWeight);
        // 投擲武器格裡的不算
        g.Equip(g.Bag.Add(GameObjectFactory.Create("TBonusPack")), Slot(Body.ThrownSlot));
        Assert.Equal((int)(max * 1.2 * 1.05), g.Player.MaxCarriedWeight);
    }

    [Fact]
    public void 命中少一點就少百分之五()
    {
        var g = new GameState(5);
        var target = GameObjectFactory.Create("Goblin");
        var weapon = g.Body.In("RightHand")!.GetPart<MeleeWeapon>()!;
        int Percent() => MeleeCombat.Resolve(g.Player, target, weapon, new Random(1)).HitPercent;
        var before = Percent();
        Wear(g, "TBonusHat", "Head");
        Assert.Equal(before - 5, Percent());
    }

    [Fact]
    public void 說明與換裝比較都寫出來()
    {
        var hat = GameObjectFactory.Create("TBonusHat");
        Assert.Equal(new[] { "力量 +2", "智力 +1", "魅力 +1", "近戰命中率 -5%" }, hat.GetPart<Armor>()!.BonusTexts);
        Assert.Contains("負重上限 +20 → +5%", GearCompare.Changes(GameObjectFactory.Create("TBonusPack"), GameObjectFactory.Create("TBonusVest"), Slot("Back")));
    }
}
