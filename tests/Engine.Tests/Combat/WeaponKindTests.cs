using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 武器種類與暴擊效果、穿透用的屬性、手上拿任何東西（D6-6）
public class WeaponKindTests
{
    public WeaponKindTests() => TestData.Load();

    private static BodySlot Slot(string id) => Body.Slots.Single(s => s.Id == id);
    private static GameObject Weapon(string blueprint) => GameObjectFactory.Create(blueprint);

    [Theory]
    [InlineData("CopperDagger", WeaponKind.ShortBlade)]
    [InlineData("SteelLongSword", WeaponKind.LongBlade)]
    [InlineData("IronBattleAxe", WeaponKind.Axe)]
    [InlineData("Pickaxe", WeaponKind.Axe)]
    [InlineData("AdamantWarHammer", WeaponKind.Cudgel)]
    [InlineData("BronzeSpear", WeaponKind.Spear)]
    [InlineData("LeatherCap", WeaponKind.Cudgel)]
    [InlineData("Wolf", WeaponKind.None)]
    [InlineData("ScorpionStinger", WeaponKind.None)]
    public void 每種武器都有種類_不是武器的當棍_爪牙沒有(string blueprint, WeaponKind kind) => Assert.Equal(kind, WeaponKinds.Of(Weapon(blueprint)));

    [Fact]
    public void 藍圖裡的近戰武器都寫了種類()
    {
        foreach (var name in GameObjectFactory.Names.Where(n => !n.StartsWith('T') && GameObjectFactory.Get(n).Tags.GetValueOrDefault("Category") == "近戰武器"))
            Assert.NotEqual(WeaponKind.None, GameObjectFactory.Create(name).GetPart<MeleeWeapon>()!.Kind);
    }

    [Fact]
    public void 暴擊效果照種類()
    {
        var g = new GameState(5);
        GameObject Hit(string weapon, int times = 1)
        {
            var target = GameObjectFactory.Create("Goblin");
            target.GetStat(Stats.AV)!.BaseValue = 3;
            for (var i = 0; i < times; i++) WeaponKinds.CriticalHit(g.Player, target, Weapon(weapon), new Random(1));
            return target;
        }
        var bleeding = Hit("CopperDagger").GetEffect<BleedingEffect>()!;
        Assert.Equal(("1d2-1", 20 + g.Player.StatMod(Stats.Agility), false), (bleeding.DamageDice, bleeding.SaveTarget, bleeding.Stacks));
        Assert.InRange(Hit("Club").GetEffect<DazedEffect>()!.Duration, 1, 4);
        // 破甲只到 1 點，再劈也不加
        var cleft = Hit("CopperBattleAxe", 3);
        Assert.Equal((1, 300, 2), (cleft.GetEffect<ShatterArmorEffect>()!.Penalty, cleft.GetEffect<ShatterArmorEffect>()!.Duration, cleft.ArmorValue));
        Assert.Empty(Hit("CopperSpear").Effects);
        Assert.Empty(Hit("CopperLongSword").Effects);
    }

    [Fact]
    public void 冒險者昏迷時再暈眩不會延長()
    {
        var g = new GameState(5);
        g.Player.ApplyEffect(new DazedEffect { Duration = 3 });
        g.Player.ApplyEffect(new StunEffect { Duration = 2 });
        g.Player.ApplyEffect(new DazedEffect { Duration = 3, DontStunIfPlayer = true });
        Assert.Equal(2, g.Player.GetEffect<StunEffect>()!.Duration);
        g.Player.ApplyEffect(new DazedEffect { Duration = 3 });
        Assert.Equal(3, g.Player.GetEffect<StunEffect>()!.Duration);
    }

    [Fact]
    public void 長刃暴擊穿透多二()
    {
        var attacker = GameObjectFactory.Create("Goblin");
        var target = GameObjectFactory.Create("Goblin");
        target.GetStat(Stats.AV)!.BaseValue = 6;
        int CriticalPercent(WeaponKind kind)
        {
            var w = new MeleeWeapon { Kind = kind, MaxStrengthBonus = 5, CritBonus = 19 };
            return MeleeCombat.Resolve(attacker, target, w, new Random(1)).PenetrationPercent;
        }
        var bonus = attacker.StatMod(Stats.Strength) + 1;
        Assert.Equal(MeleeCombat.PenetrationPercent(bonus, 6, 6), CriticalPercent(WeaponKind.Axe));
        Assert.Equal(MeleeCombat.PenetrationPercent(bonus + 2, 8, 6), CriticalPercent(WeaponKind.LongBlade));
    }

    [Fact]
    public void 穿透用修正最高的那一項_也可以都不吃()
    {
        var who = GameObjectFactory.Create("Goblin");
        (who.GetStat(Stats.Strength)!.BaseValue, who.GetStat(Stats.Agility)!.BaseValue) = (12, 20);
        Assert.Equal(-2, new MeleeWeapon().StatModOf(who));
        Assert.Equal(2, new MeleeWeapon { Stat = "Strength,Agility" }.StatModOf(who));
        Assert.Equal(0, new MeleeWeapon { IgnoreStrength = true }.StatModOf(who));
    }

    [Fact]
    public void 手可以拿任何東西_拿著的護甲沒有作用()
    {
        var g = new GameState(5);
        var (armor, dodge) = (g.Player.ArmorValue, g.Player.DodgeValue);
        var helmet = g.Bag.Add(Weapon("BoneHelmet"));
        var charisma = g.Player.Stat(Stats.Charisma);
        Assert.True(g.Equip(helmet, Slot("RightHand")));
        Assert.Equal((armor, dodge, charisma), (g.Player.ArmorValue, g.Player.DodgeValue, g.Player.Stat(Stats.Charisma)));
        var shield = g.Bag.Add(Weapon("WoodenShield"));
        g.Equip(shield, Slot("LeftHand"));
        Assert.Null(g.Body.ReadyShield);
        // 部位的清單只列武器，不會整個背包都跑出來
        Assert.False(Body.Suggests(helmet, Slot("RightHand")));
        Assert.True(Body.Suggests(Weapon("Torch"), Slot("LeftHand")));
        Assert.Contains("傷害 1～3 → 1～2", GearCompare.Changes(Weapon("CopperLongSword"), helmet, Slot("RightHand")));
        Assert.DoesNotContain(GearCompare.Changes(Weapon("CopperLongSword"), helmet, Slot("RightHand")), c => c.Contains("護甲") || c.Contains("魅力"));
        // 弓拿在手上一樣佔兩隻手
        g.Equip(g.Bag.Add(Weapon("ShortBow")), Slot("RightHand"));
        Assert.Same(g.Body.In("RightHand"), g.Body.In("LeftHand"));
    }

    [Fact]
    public void 手上不是武器的東西照樣敲人()
    {
        var g = new GameState(5) { Actions = { VaryEnergy = false } };
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Equip(g.Bag.Add(Weapon("LeatherCap")), Slot("RightHand"));
        var (dx, dy) = TestData.FreeDir(g);
        var target = GameObjectFactory.Create("Goblin");
        target.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Zone.Add(target, g.Player.X + dx, g.Player.Y + dy);
        g.PlayerStep(dx, dy);
        Assert.Contains(g.Log, l => l.StartsWith("你用皮帽"));
    }
}
