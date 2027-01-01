using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 敵人進村（使用者定）：衛兵主動打野獸與獸人，打不過的不惹；一般村民避開，被打了才還手，血少就撤退；哥布林先動手才還手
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
    [InlineData("Guard", "Wolf", "Beasts", true)]
    [InlineData("Guard", "Hyena", "Beasts", true)]
    // 獸人 15 級，1 級的衛兵看是「非常難」
    [InlineData("Guard", "Orc", "Orcs", false)]
    [InlineData("Guard", "Goblin", "Goblins", false)]
    [InlineData("Guard", "Tiger", "Beasts", false)]
    [InlineData("Villager", "Wolf", "Beasts", false)]
    [InlineData("Merchant", "Orc", "Orcs", false)]
    [InlineData("Goat", "Wolf", "Beasts", false)]
    public void 只有衛兵主動打野獸與獸人_太強的不惹(string who, string blueprint, string faction, bool attacks)
    {
        var g = Field();
        var villager = Villager(g, who, -6, 0);
        var foe = ConditionTests.Put(g, blueprint, -10, 0, hostile: false);
        foe.GetPart<Brain>()!.Faction = faction;
        foe.ApplyEffect(new ParalyzedEffect { Duration = 200 });
        for (var i = 0; i < 60; i++) g.Wait();
        Assert.Equal(attacks, foe.GetStat(Stats.Hitpoints)!.Penalty > 0);
        Assert.Equal(attacks, villager.GetPart<Brain>()!.TargetId != 0);
    }

    [Fact]
    public void 一般村民往遠處躲_被打了停下來還手()
    {
        var g = Field();
        var villager = Villager(g, "Villager", -6, 0);
        var wolf = ConditionTests.Put(g, "Wolf", -10, 0, hostile: false);
        wolf.GetPart<Brain>()!.Faction = "Beasts";
        wolf.ApplyEffect(new ParalyzedEffect { Duration = 9999 });
        for (var i = 0; i < 25; i++) g.Wait();
        var self = villager.GetPart<SelfPreservation>()!;
        Assert.True(self.Hiding && self.RetreatTurns > 0);
        Assert.True(Math.Abs(villager.X - wolf.X) > 15, $"只離了 {Math.Abs(villager.X - wolf.X)} 格");
        // 狼走到旁邊咬他
        g.Zone.Remove(wolf);
        var (x, y) = GameState.Neighbors(villager.X, villager.Y).First(p => g.Zone.CanEnter(wolf, p.x, p.y));
        g.Zone.Add(wolf, x, y);
        wolf.RemoveEffect(wolf.GetEffect<ParalyzedEffect>()!);
        for (var i = 0; i < 20 && wolf.GetStat(Stats.Hitpoints)!.Penalty == 0; i++) g.Wait();
        Assert.True(wolf.GetStat(Stats.Hitpoints)!.Penalty > 0);
    }

    [Theory]
    [InlineData("Villager", 30)]
    [InlineData("VillageElder", 40)]
    [InlineData("Merchant", 40)]
    public void 生命剩到門檻就撤退_放下目標(string blueprint, int percent)
    {
        var g = Field();
        var villager = Villager(g, blueprint, -6, 0);
        // 惹過他的哥布林：會去打牠
        var wolf = ConditionTests.Put(g, "Goblin", -7, 0, hostile: false);
        wolf.GetPart<Brain>()!.Faction = "Goblins";
        wolf.ApplyEffect(new ParalyzedEffect { Duration = 200 });
        villager.GetPart<Brain>()!.AddOpinion(wolf, OpinionKind.Attack, g.TurnsSurvived);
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
