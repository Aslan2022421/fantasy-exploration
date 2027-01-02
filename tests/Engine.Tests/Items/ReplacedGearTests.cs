using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 換掉 Qud 科幻裝備的那些（design/items.md，Clothes2.xml、Weapons2.xml）
public class ReplacedGearTests
{
    public ReplacedGearTests() => TestData.Load();

    private static BodySlot Slot(string id) => Body.Slots.Single(s => s.Id == id);
    private static GameObject Wear(GameState g, string blueprint, string slot)
    {
        var o = g.Bag.Add(GameObjectFactory.Create(blueprint));
        Assert.True(g.Equip(o, Slot(slot)));
        return g.Body.In(slot)!;
    }

    // 對照表寫的每一件都有、都會掉；表裡沒寫的也不該有
    [Fact]
    public void 對照表跟藍圖對得上()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "FantasyExploration.sln"))) dir = dir.Parent;
        var table = File.ReadAllText(Path.Combine(dir.FullName, "design", "items.md"));
        var drops = Enumerable.Range(1, 5).SelectMany(t => Populations.BlueprintsIn($"Loot {t}")).ToHashSet();
        var added = GameObjectFactory.Names.Where(n => GameObjectFactory.Get(n).Tags.ContainsKey("NoRelic")).ToList();
        var picks = added.Where(n => GameObjectFactory.Create(n).HasPart<DiggingTool>()).ToList();
        Assert.Equal(5, picks.Count);
        Assert.Equal("AdamantPickaxe", Assert.Single(picks.Where(drops.Contains)));
        added = added.Except(picks).ToList();
        Assert.Equal(24 + 25 + 7, added.Count);
        Assert.All(added, n => Assert.Contains($"| {GameObjectFactory.NameOf(n)} |", table));
        Assert.All(added, n => Assert.Equal(!GameObjectFactory.Get(n).Tags.ContainsKey("Legacy"), drops.Contains(n)));
    }

    [Fact]
    public void 宮廷法師的東西穿著時彈回傷害()
    {
        var g = new GameState(5);
        var foe = GameObjectFactory.Create("Goblin");
        foe.GetStat(Stats.Hitpoints)!.BaseValue = 100;
        int Reflected()
        {
            var before = foe.GetStat(Stats.Hitpoints)!.Penalty;
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
            Damage.Deal(g.Player, 40, foe);
            return foe.GetStat(Stats.Hitpoints)!.Penalty - before;
        }
        Assert.Equal(0, Reflected());
        Wear(g, "CourtMageCape", "Back");
        Assert.Equal(2, Reflected());
        Wear(g, "CourtMageGloves", "Hands");
        Assert.Equal(4, Reflected());
    }

    [Fact]
    public void 塗油鋼靴不會卡住_脫掉就會()
    {
        var g = new GameState(5);
        Wear(g, "GreasedBoots", "Feet");
        Assert.False(g.Player.ApplyEffect(new StuckEffect { Duration = 5 }));
        g.Unequip(Slot("Feet"));
        Assert.True(g.Player.ApplyEffect(new StuckEffect { Duration = 5 }));
    }

    [Fact]
    public void 不吃力量的刀_力氣小也一樣利()
    {
        var saber = GameObjectFactory.Create("SteelSaber").GetPart<MeleeWeapon>()!;
        var weak = GameObjectFactory.Create("Goblin");
        weak.GetStat(Stats.Strength)!.BaseValue = 6;
        Assert.Equal((0, 5, 1, 8), (saber.StatModOf(weak), saber.PenBonus, saber.MinDamage, saber.MaxDamage));
    }

    [Fact]
    public void 礦工盔戴著會亮()
    {
        var g = new GameState(5);
        Assert.Equal((6, true), (Wear(g, "MinerHelmet", "Head").GetPart<LightSource>()!.Radius, g.Body.In("Head")!.GetPart<LightSource>()!.Lit));
    }
}
