using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 會改 ItemMods.Chance 的測試要等別的都跑完，單獨跑
[CollectionDefinition(nameof(AloneCollection), DisableParallelization = true)]
public class AloneCollection;

// 附加特性怎麼擲（照 Qud 的 ModificationFactory.ApplyModifications）
[Collection(nameof(AloneCollection))]
public class ItemModRollTests : IDisposable
{
    public ItemModRollTests()
    {
        TestData.Load();
        ItemMods.Chance = 3;
    }

    public void Dispose() => ItemMods.Chance = 0;

    private static List<string[]> Roll(string blueprint, int times, int seed = 1)
    {
        var rng = new Random(seed);
        return Enumerable.Range(0, times).Select(_ => GameObjectFactory.Create(blueprint, rng).GetPart<ItemMods>()?.List.Split(',') ?? Array.Empty<string>()).ToList();
    }

    [Fact]
    public void 十萬件裡約百分之八點六有特性_最多三個_不重複_照稀有度()
    {
        var all = Roll("SteelLongSword", 100000);
        Assert.InRange(all.Count(m => m.Length > 0) / 100000.0, 0.083, 0.090);
        Assert.True(all.Max(m => m.Length) <= 3);
        Assert.Contains(all, m => m.Length == 2);
        Assert.All(all, m => Assert.Equal(m.Length, m.Distinct().Count()));
        var picked = all.SelectMany(m => m).ToList();
        double Share(params string[] ids) => picked.Count(ids.Contains) / (double)picked.Count;
        // 常見 100000、少見 40000、稀有 10500；更稀有的沒有東西，落空
        Assert.InRange(Share("sharp", "counterweighted", "slender", "sturdy", "lacquered", "engraved"), 0.64, 0.69);
        Assert.InRange(Share("masterwork"), 0.24, 0.29);
        Assert.InRange(Share("willowy", "jewel"), 0.055, 0.085);
        // 同一級均分
        Assert.InRange(Share("sharp"), 0.095, 0.125);
    }

    [Theory]
    [InlineData("SteelWarHammer", "masterwork,counterweighted,slender,willowy,sturdy,lacquered,engraved,jewel")]
    [InlineData("Pickaxe", "sharp,masterwork,counterweighted,slender,willowy,sturdy,lacquered,engraved,jewel")]
    [InlineData("CompoundBow", "masterwork,slender,willowy,sturdy,lacquered,engraved,jewel")]
    [InlineData("SteelShield", "slender,willowy,sturdy,lacquered,engraved,jewel")]
    [InlineData("LeatherCap", "wooly,slender,willowy,sturdy,lacquered,engraved,jewel")]
    [InlineData("IronHelmet", "visored,wooly,lanterned,slender,willowy,sturdy,lacquered,engraved,jewel")]
    [InlineData("LeatherGloves", "wooly,slender,willowy,sturdy,lacquered,engraved,jewel")]
    [InlineData("IronGauntlets", "sixfingered,wooly,slender,willowy,sturdy,lacquered,engraved,jewel")]
    [InlineData("IronBreastplate", "reinforced,wooly,slender,willowy,sturdy,lacquered,engraved,jewel")]
    [InlineData("LeatherCloak", "wooly,slender,willowy,sturdy,lacquered,engraved,jewel")]
    public void 只套在合適的東西上(string blueprint, string allowed)
    {
        ItemMods.Chance = 100;
        Assert.Equal(allowed.Split(',').Order(), Roll(blueprint, 4000).SelectMany(m => m).Distinct().Order());
    }

    [Theory]
    [InlineData("BronzeArrow")]
    [InlineData("Torch")]
    [InlineData("Coin")]
    [InlineData("SalvePotion")]
    [InlineData("Wolf")]
    public void 沒有標籤的不擲(string blueprint)
    {
        ItemMods.Chance = 100;
        Assert.All(Roll(blueprint, 50), Assert.Empty);
    }

    [Fact]
    public void 特性等級在物品階級上下浮動()
    {
        ItemMods.Chance = 100;
        var rng = new Random(2);
        var radius = Enumerable.Range(0, 20000).Select(_ => GameObjectFactory.Create("AdamantHelmet", rng).GetPart<LightSource>()?.Radius).OfType<int>().ToList();
        Assert.True(radius.Count > 1000);
        Assert.InRange(radius.Count(r => r == 6) / (double)radius.Count, 0.78, 0.86);
        Assert.InRange(radius.Count(r => r == 5) / (double)radius.Count, 0.06, 0.12);
        Assert.InRange(radius.Count(r => r == 7) / (double)radius.Count, 0.06, 0.12);
    }

    [Fact]
    public void 任務報酬有特性時_每次看還是一樣()
    {
        ItemMods.Chance = 100;
        var g = new GameState(3);
        var q = TestData.AnyQuest(g);
        g.Quests.Add(q);
        string Names() => string.Join("/", g.RewardsOf(q).SelectMany(r => r).Select(o => o.Name));
        Assert.Equal(Names(), Names());
    }
}

// 每種附加特性的效果、名字、價值、存檔
public class ItemModTests
{
    public ItemModTests() => TestData.Load();

    private static GameObject Make(string blueprint, int tier, params string[] mods)
    {
        var o = GameObjectFactory.Create(blueprint);
        foreach (var m in mods) Assert.True(ItemMods.Add(o, m, tier));
        return o;
    }

    [Fact]
    public void 名字照固定的順序接在前面()
    {
        Assert.Equal("銳利、配重的鋼長劍", Make("SteelLongSword", 4, "counterweighted", "sharp").Name);
        Assert.Equal("嵌燈的鐵盔", Make("IronHelmet", 3, "lanterned").Name);
        Assert.Equal("鋼長劍", GameObjectFactory.NameOf("SteelLongSword"));
        Assert.Equal(14, ItemMods.All.Length);
    }

    [Fact]
    public void 同一種不會套兩次()
    {
        var o = Make("SteelLongSword", 4, "sharp");
        Assert.False(ItemMods.Add(o, "sharp", 4));
        Assert.Equal(1, o.GetPart<MeleeWeapon>()!.PenBonus);
    }

    [Fact]
    public void 武器的特性()
    {
        var dagger = Make("SteelDagger", 4, "sharp", "masterwork", "counterweighted");
        var w = dagger.GetPart<MeleeWeapon>()!;
        Assert.Equal((1, 1, 2), (w.PenBonus, w.CritBonus, w.HitBonus));
        // 丟出去的加值與上限都加
        var thrown = ThrowCombat.Profile(dagger);
        Assert.Equal((6, 1), (thrown.MaxPenetration, thrown.PenetrationBonus));
        Assert.Equal(1, Make("CompoundBow", 3, "masterwork").GetPart<MissileWeapon>()!.CritBonus);
        Assert.Equal(new[] { 1, 1, 2, 2, 2, 3 }, Enumerable.Range(1, 6).Select(t => Make("Club", t, "counterweighted").GetPart<MeleeWeapon>()!.HitBonus));
    }

    [Fact]
    public void 護甲的特性()
    {
        Assert.Equal(5, Make("IronBreastplate", 3, "reinforced").WornArmorValue);
        Assert.Equal(-2, Make("IronHelmet", 3, "visored").GetPart<Armor>()!.DV);
        Assert.Equal(1, Make("IronGauntlets", 3, "sixfingered").GetPart<Armor>()!.Agility);
        Assert.Equal((10, 10), (Make("LeatherArmor", 1, "wooly").GetPart<Armor>()!.HeatResist, Make("LeatherArmor", 1, "wooly").GetPart<Armor>()!.ColdResist));
        Assert.Equal(5, Make("LeatherBoots", 2, "wooly").GetPart<Armor>()!.HeatResist);
        var lamp = Make("IronHelmet", 3, "lanterned").GetPart<LightSource>()!;
        Assert.Equal((4, true), (lamp.Radius, lamp.Lit));
    }

    [Fact]
    public void 重量與價值乘上倍率()
    {
        Assert.Equal((2, 5), (Make("SteelLongSword", 4, "slender").Weight, GameObjectFactory.Create("SteelLongSword").Weight));
        Assert.Equal(20, Make("AdamantBreastplate", 5, "slender", "willowy").Weight);
        // 整疊加總後才捨去：5×0.5×2＝5
        var pair = Make("SteelLongSword", 4, "slender");
        pair.GetPart<Stacker>()!.Count = 2;
        Assert.Equal(5, pair.Weight);
        foreach (var (id, factor) in new[] { ("sharp", 1.1), ("masterwork", 1.2), ("counterweighted", 1.1), ("slender", 1.1), ("willowy", 1.3), ("sturdy", 1.1), ("engraved", 2), ("jewel", 5) })
            Assert.Equal(95 * factor, Make("SteelLongSword", 4, id).ValueEach, 6);
        foreach (var (blueprint, id, factor) in new[] { ("IronBreastplate", "reinforced", 1.2), ("IronHelmet", "visored", 1.1), ("IronHelmet", "lanterned", 1.2), ("IronHelmet", "wooly", 1.2), ("IronGauntlets", "sixfingered", 1.3) })
            Assert.Equal(GameObjectFactory.Create(blueprint).ValueEach * factor, Make(blueprint, 3, id).ValueEach, 6);
        Assert.Equal(95 * 1.1 * 5, Make("SteelLongSword", 4, "sharp", "jewel").ValueEach, 6);
    }

    [Fact]
    public void 堅固的打到四分之一以下不壞_也不會破甲_打到零照樣沒了()
    {
        var o = Make("IronBreastplate", 3, "sturdy");
        Assert.Equal(31, o.GetStat(Stats.Hitpoints)!.BaseValue);
        o.FireEvent(new TakeDamageEvent { Damage = 28 });
        Assert.False(o.IsBroken);
        Assert.False(o.ApplyEffect(new ShatteredArmorEffect { Duration = 10 }));
        var g = new GameState(5);
        g.Zone.Add(o, g.Player.X, g.Player.Y);
        o.FireEvent(new TakeDamageEvent { Damage = 3 });
        Assert.Null(o.Zone);
        var plain = GameObjectFactory.Create("IronBreastplate");
        plain.FireEvent(new TakeDamageEvent { Damage = 20 });
        Assert.True(plain.IsBroken);
    }

    [Theory]
    [InlineData(false, 0.05)]
    [InlineData(true, 0.10)]
    public void 近戰暴擊率(bool masterwork, double rate)
    {
        var attacker = GameObjectFactory.Create("Goblin");
        var target = GameObjectFactory.Create("Goblin");
        // 閃避高到只剩暴擊打得中：暴擊必中
        target.GetStat(Stats.DV)!.BaseValue = 100;
        var weapon = (masterwork ? Make("SteelLongSword", 4, "masterwork") : GameObjectFactory.Create("SteelLongSword")).GetPart<MeleeWeapon>()!;
        var rng = new Random(8);
        var hits = Enumerable.Range(0, 40000).Select(_ => MeleeCombat.Resolve(attacker, target, weapon, rng)).ToList();
        Assert.InRange(hits.Count(h => h.Critical) / 40000.0, rate - 0.006, rate + 0.006);
        Assert.All(hits, h => Assert.Equal(h.Hit, h.Critical));
        Assert.Equal((int)(rate * 100), hits[0].HitPercent);
    }

    [Theory]
    [InlineData(false, 0.05)]
    [InlineData(true, 0.10)]
    public void 弓的暴擊率_暴擊時穿透加二(bool masterwork, double rate)
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true)).ToList()) g.Zone.Remove(o);
        var target = GameObjectFactory.Create("Goblin");
        g.Zone.Add(target, g.Player.X + 1, g.Player.Y);
        target.GetStat(Stats.AV)!.BaseValue = 6;
        var bow = (masterwork ? Make("ShortBow", 1, "masterwork") : GameObjectFactory.Create("ShortBow")).GetPart<MissileWeapon>()!;
        var arrow = GameObjectFactory.Create("SteelArrow").GetPart<Ammo>()!;
        var rng = new Random(8);
        var shots = Enumerable.Range(0, 40000).Select(_ => MissileCombat.Fly(g.Zone, g.Player, bow, arrow, [(target.X, target.Y)], rng)).ToList();
        Assert.InRange(shots.Count(s => s.Critical) / 40000.0, rate - 0.006, rate + 0.006);
        var armor = target.ArmorValue;
        Assert.Equal(MeleeCombat.PenetrationPercent(2, 7, armor), shots.First(s => s.Critical).PenetrationPercent);
        Assert.Equal(MeleeCombat.PenetrationPercent(0, 5, armor), shots.First(s => s is { Hit: true, Critical: false }).PenetrationPercent);
    }

    private static BodySlot Slot(string id) => Body.Slots.Single(s => s.Id == id);

    [Fact]
    public void 靈巧的護手戴上敏捷加一_脫下退回()
    {
        var g = new GameState(5);
        var before = g.Player.Stat(Stats.Agility);
        g.Equip(g.Bag.Add(Make("IronGauntlets", 3, "sixfingered")), Slot("Hands"));
        Assert.Equal(before + 1, g.Player.Stat(Stats.Agility));
        g.Unequip(Slot("Hands"));
        Assert.Equal(before, g.Player.Stat(Stats.Agility));
    }

    [Fact]
    public void 嵌燈的頭盔戴著會照亮四周()
    {
        var g = new GameState(5);
        var dark = Lighting.Compute(g.Zone, g.Player)[g.Player.X, g.Player.Y];
        g.Equip(g.Bag.Add(Make("IronHelmet", 3, "lanterned")), Slot("Head"));
        Assert.Equal(LightLevel.Light, Lighting.Compute(g.Zone, g.Player)[g.Player.X, g.Player.Y]);
        g.Unequip(Slot("Head"));
        Assert.Equal(dark, Lighting.Compute(g.Zone, g.Player)[g.Player.X, g.Player.Y]);
    }

    [Fact]
    public void 存檔讀回來一樣_拆開的兩份一樣_不同特性不併疊()
    {
        var g = new GameState(5);
        var sword = g.Bag.Add(Make("SteelLongSword", 4, "sharp", "counterweighted", "slender", "sturdy"));
        var helmet = g.Bag.Add(Make("IronHelmet", 3, "lanterned", "wooly", "jewel"));
        Assert.NotSame(sword, g.Bag.Add(GameObjectFactory.Create("SteelLongSword")));
        Assert.NotSame(sword, g.Bag.Add(Make("SteelLongSword", 4, "sharp")));
        Assert.Same(sword, g.Bag.Add(Make("SteelLongSword", 4, "sturdy", "slender", "counterweighted", "sharp")));
        var one = sword.Split(1);
        Assert.Equal((sword.FullName, sword.ValueEach, sword.Weight), (one.FullName, one.ValueEach, one.Weight));
        Assert.True(sword.SameAs(one));

        var path = Path.Combine(Path.GetTempPath(), $"fe-mods-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            foreach (var o in new[] { sword, helmet })
                Assert.True(back.Bag.Objects.Single(b => b.FullName == o.FullName).SameAs(o));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 裝備組換回同一把有特性的()
    {
        var g = new GameState(5);
        g.Bag.Add(GameObjectFactory.Create("SteelLongSword"));
        g.Equip(g.Bag.Add(Make("SteelLongSword", 4, "sharp")), Slot("RightHand"));
        var sharp = g.SaveLoadout();
        g.Equip(g.Bag.Objects.Single(o => o.Name == "鋼長劍"), Slot("RightHand"));
        var plain = g.SaveLoadout();
        g.EquipLoadout(sharp);
        Assert.Equal("銳利的鋼長劍", g.Body.In("RightHand")!.Name);
        g.EquipLoadout(plain);
        Assert.Equal("鋼長劍", g.Body.In("RightHand")!.Name);
        // 有特性的那一把不在了，就用同一種的
        g.Bag.Objects.RemoveAll(o => o.HasPart<ItemMods>());
        g.EquipLoadout(sharp);
        Assert.Equal("鋼長劍", g.Body.In("RightHand")!.Name);
        Assert.DoesNotContain(g.Log, l => l.Contains("背包裡沒有"));
    }

    [Fact]
    public void 換裝比較寫得出特性差在哪()
    {
        var changes = GearCompare.Changes(GameObjectFactory.Create("SteelLongSword"), Make("SteelLongSword", 4, "sharp", "masterwork", "counterweighted", "slender"), Slot("RightHand"));
        Assert.Equal(new[] { "穿透 0 → +1", "命中率 0 → +10%", "暴擊率 5 → 10%", "重量 5 → 2" }, changes);
        Assert.Equal(new[] { "敏捷 0 → +1", "抗熱 0 → +5", "抗寒 0 → +5" }, GearCompare.Changes(GameObjectFactory.Create("IronGauntlets"), Make("IronGauntlets", 3, "sixfingered", "wooly"), Slot("Hands")));
    }
}
