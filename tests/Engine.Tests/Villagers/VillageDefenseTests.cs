using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S4 敵人進村：村民主動打野獸與獸人，血少就撤退；哥布林先動手才還手
public class VillageDefenseTests
{
    public VillageDefenseTests() => TestData.Load();

    private static GameObject Villager(GameState g, string blueprint, int dx, int dy)
    {
        var v = ConditionTests.Put(g, blueprint, dx, dy, hostile: false);
        v.GetPart<Brain>()!.Faction = Factions.OfVillage(g.Zone.WX, g.Zone.WY);
        return v;
    }

    // 整區都看過、有光：找目標只看探索過的格子
    private static GameState Field()
    {
        var g = ConditionTests.Field();
        g.UseLight = false;
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++) g.Zone.Seen[x, y] = true;
        return g;
    }

    // 敵人麻痺不動，看村民自己會不會過去打
    [Theory]
    [InlineData("Wolf", "Beasts", true)]
    [InlineData("Orc", "Orcs", true)]
    [InlineData("Goblin", "Goblins", false)]
    public void 看到野獸會主動去打_哥布林不會(string blueprint, string faction, bool attacks)
    {
        var g = Field();
        var villager = Villager(g, "Villager", -6, 0);
        var foe = ConditionTests.Put(g, blueprint, -10, 0, hostile: false);
        foe.GetPart<Brain>()!.Faction = faction;
        foe.ApplyEffect(new ParalyzedEffect { Duration = 200 });
        for (var i = 0; i < 60; i++) g.Wait();
        Assert.Equal(attacks, foe.GetStat(Stats.Hitpoints)!.Penalty > 0);
        Assert.Equal(attacks, villager.GetPart<Brain>()!.TargetId != 0);
    }

    [Theory]
    [InlineData("Villager", 30)]
    [InlineData("VillageElder", 40)]
    [InlineData("Merchant", 40)]
    public void 生命剩到門檻就撤退_放下目標(string blueprint, int percent)
    {
        var g = Field();
        var villager = Villager(g, blueprint, -6, 0);
        var wolf = ConditionTests.Put(g, "Wolf", -7, 0, hostile: false);
        wolf.GetPart<Brain>()!.Faction = "Beasts";
        wolf.ApplyEffect(new ParalyzedEffect { Duration = 200 });
        var hp = villager.GetStat(Stats.Hitpoints)!;
        villager.RemovePart(villager.GetPart<NaturalHealing>()!);
        hp.Penalty = hp.BaseValue * (100 - percent - 1) / 100;
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.Equal(0, villager.GetPart<SelfPreservation>()!.RetreatTurns);
        hp.Penalty = hp.BaseValue * (100 - percent) / 100;
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.True(villager.GetPart<SelfPreservation>()!.RetreatTurns > 0);
        Assert.Equal(0, villager.GetPart<Brain>()!.TargetId);
        Assert.True(Math.Abs(villager.X - wolf.X) > 1);
    }

    [Fact]
    public void 村民對冒險者還是中立()
    {
        var g = Field();
        var villager = Villager(g, "Villager", 1, 0);
        for (var i = 0; i < 20; i++) g.Wait();
        Assert.False(g.IsHostile(villager));
        Assert.True(g.CanTalk(villager));
    }
}
