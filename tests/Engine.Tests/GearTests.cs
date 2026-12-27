using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 第 1～5 階的裝備（Items.xml、Weapons.xml、Armor.xml）、掉落（Loot.xml、Loot2.xml）與舊存檔換名字
public class GearTests
{
    public GearTests() => TestData.Load();

    private static int? TierOf(string blueprint) => int.TryParse(GameObjectFactory.Get(blueprint).Tags.GetValueOrDefault("Tier"), out var t) ? t : null;

    [Theory]
    [InlineData("CopperDagger", "銅匕首", 1, 1, 2, 1)]
    [InlineData("BronzeDagger", "青銅匕首", 2, 1, 4, 3)]
    [InlineData("IronLongSword", "鐵長劍", 3, 1, 8, 4)]
    [InlineData("SteelBattleAxe", "鋼戰斧", 4, 2, 7, 5)]
    [InlineData("AdamantWarHammer", "精金戰鎚", 5, 3, 9, 6)]
    public void 武器照階級變強(string blueprint, string name, int tier, int min, int max, int cap)
    {
        var o = GameObjectFactory.Create(blueprint);
        var w = o.GetPart<MeleeWeapon>()!;
        Assert.Equal((name, tier, min, max, cap), (o.Name, TierOf(blueprint), w.MinDamage, w.MaxDamage, w.MaxStrengthBonus));
    }

    [Fact]
    public void 名字_描述_代號_顏色是同一種金屬()
    {
        var metals = new[] { ("Copper", "銅", DfColor.LightRed, 1), ("Bronze", "青銅", DfColor.Brown, 2), ("Iron", "鐵", DfColor.DarkGray, 3), ("Steel", "鋼", DfColor.White, 4), ("Adamant", "精金", DfColor.LightCyan, 5) };
        var seen = 0;
        foreach (var name in GameObjectFactory.Names.ToList())
            foreach (var (code, metal, color, tier) in metals)
            {
                if (!name.StartsWith(code) || TierOf(name) == null) continue;
                var o = GameObjectFactory.Create(name);
                seen++;
                Assert.StartsWith(metal, o.Name);
                Assert.Equal((color, (int?)tier), (o.GetPart<Render>()!.Color, TierOf(name)));
                foreach (var (_, other, _, _) in metals)
                    if (o.Description.Replace("青銅", "") is var text && other != metal && other != "青銅") Assert.DoesNotContain(other, text);
            }
        // 裝備一階幾件，再加青銅錠、鐵錠、鋼錠
        Assert.Equal(7 + 8 + 15 + 13 + 12 + 3, seen);
    }

    [Theory]
    [InlineData("CopperSpear", "銅長矛", 1, 2, 4, 1)]
    [InlineData("BronzeSpear", "青銅長矛", 2, 3, 6, 3)]
    [InlineData("IronSpear", "鐵長矛", 3, 4, 7, 4)]
    [InlineData("SteelSpear", "鋼長矛", 4, 5, 8, 5)]
    [InlineData("AdamantSpear", "精金長矛", 5, 5, 10, 6)]
    public void 長矛照階級變強_穿透加一_要兩隻手(string blueprint, string name, int tier, int min, int max, int cap)
    {
        武器照階級變強(blueprint, name, tier, min, max, cap);
        var w = GameObjectFactory.Create(blueprint).GetPart<MeleeWeapon>()!;
        Assert.Equal((1, true), (w.PenBonus, w.UsesTwoSlots));
        // 普通掉落（NC）與稀有掉落（低一階的 NR）都抽得到
        var rng = new Random(tier);
        Assert.Contains(Enumerable.Range(0, 500).SelectMany(_ => Populations.Roll($"Melee {tier}C", rng)), p => p.Blueprint == blueprint);
        if (tier > 1) Assert.Contains(Enumerable.Range(0, 500).SelectMany(_ => Populations.Roll($"Melee {tier - 1}R", rng)), p => p.Blueprint == blueprint);
    }

    [Theory]
    [InlineData("RightHand", "LeftHand")]
    [InlineData("LeftHand", "RightHand")]
    public void 長矛佔兩隻手_兩手原本的都換下_卸下一起空(string hand, string other)
    {
        var g = new GameState(5);
        g.Equip(g.Bag.Add(GameObjectFactory.Create("Torch")), Slot("LeftHand"));
        var shield = g.Bag.Add(GameObjectFactory.Create("WoodenShield"));
        g.Equip(shield, Slot("LeftArm"));
        Assert.True(g.Equip(g.Bag.Add(GameObjectFactory.Create("IronSpear")), Slot(hand)));
        Assert.Equal("IronSpear", g.Body.In(hand)!.Blueprint);
        Assert.Same(g.Body.In(hand), g.Body.In(other));
        // 劍與火把回到背包，手臂上的盾不受影響
        Assert.Contains(g.Bag.Objects, o => o.Blueprint == "CopperLongSword");
        Assert.Contains(g.Bag.Objects, o => o.Blueprint == "Torch");
        Assert.Same(shield, g.Body.In("LeftArm"));

        var back = Reload(g);
        Assert.Same(back.Body.In(hand), back.Body.In(other));
        // 另一隻手換上單手武器，整支長矛卸下
        g.Equip(g.Bag.Objects.First(o => o.Blueprint == "CopperLongSword"), Slot(other));
        Assert.Null(g.Body.In(hand));
        Assert.Contains(g.Bag.Objects, o => o.Blueprint == "IronSpear");
        // 從沒記的那一格卸下也行
        back.Unequip(Slot(other));
        Assert.Null(back.Body.In(hand));
    }

    [Fact]
    public void 裝備組在長矛與劍加火把之間來回換()
    {
        var g = new GameState(5);
        g.Equip(g.Bag.Add(GameObjectFactory.Create("Torch")), Slot("LeftHand"));
        var sword = g.SaveLoadout();
        g.Equip(g.Bag.Add(GameObjectFactory.Create("BronzeSpear")), Slot("RightHand"));
        var spear = g.SaveLoadout();
        g.EquipLoadout(sword);
        Assert.Equal(("CopperLongSword", "Torch"), (g.Body.In("RightHand")!.Blueprint, g.Body.In("LeftHand")!.Blueprint));
        g.EquipLoadout(spear);
        Assert.Equal(("BronzeSpear", "BronzeSpear"), (g.Body.In("RightHand")!.Blueprint, g.Body.In("LeftHand")!.Blueprint));
    }

    [Fact]
    public void 投擲武器格的長矛只佔那一格()
    {
        var g = new GameState(5);
        g.Equip(g.Bag.Add(GameObjectFactory.Create("CopperSpear")), Slot(Body.ThrownSlot));
        Assert.Equal("CopperLongSword", g.Body.In("RightHand")!.Blueprint);
        Assert.Null(g.Body.In("LeftHand"));
    }

    [Fact]
    public void 戰鎚擲兩顆骰_中間的比較常出現()
    {
        var hammer = GameObjectFactory.Create("IronWarHammer").GetPart<MeleeWeapon>()!;
        var rng = new Random(3);
        var rolls = Enumerable.Range(0, 9000).Select(_ => hammer.RollDamage(rng)).ToList();
        Assert.Equal((2, 6), (rolls.Min(), rolls.Max()));
        Assert.InRange(rolls.Count(r => r == 4) / 9000.0, 0.30, 0.37);
        Assert.InRange(rolls.Count(r => r == 2) / 9000.0, 0.09, 0.13);
    }

    [Theory]
    [InlineData("Loot")]
    [InlineData("Chest")]
    public void 第二到五階抽一千次_只出該階以上的裝備(string table)
    {
        for (var tier = 2; tier <= 5; tier++)
        {
            var rng = new Random(tier);
            var gear = Enumerable.Range(0, 1000).SelectMany(_ => Populations.Roll($"{table} {tier}", rng)).Select(p => TierOf(p.Blueprint)).OfType<int>().ToList();
            Assert.True(gear.Count > 300);
            Assert.All(gear, t => Assert.True(t >= tier, $"{table} {tier} 出了第 {t} 階"));
            Assert.Contains(tier, gear);
        }
    }

    [Fact]
    public void 沒有斷掉的參照_沒有空的表_第八階用第五階的()
    {
        Assert.Empty(Populations.MissingReferences());
        foreach (var name in new[] { "Melee 1R", "Armor 4R", "Melee 5", "Loot 5R" }) Assert.NotEmpty(Populations.Roll(name, new Random(1)));
        Assert.False(Populations.Has("Chest 6"));
        var rng = new Random(9);
        var gear = Enumerable.Range(0, 300).SelectMany(_ => Populations.Create("Chest", 8, rng)).Select(o => TierOf(o.Blueprint)).OfType<int>().ToList();
        Assert.NotEmpty(gear);
        Assert.All(gear, t => Assert.Equal(5, t));
    }

    [Fact]
    public void 第一階還是以銅為主_難得出現青銅()
    {
        var rng = new Random(4);
        var melee = Enumerable.Range(0, 4000).SelectMany(_ => Populations.Roll("Melee 1", rng)).Select(p => TierOf(p.Blueprint)!.Value).ToList();
        Assert.InRange(melee.Count(t => t == 1) / 4000.0, 0.92, 0.97);
        Assert.InRange(melee.Count(t => t == 2) / 4000.0, 0.03, 0.08);
    }

    // ---- 裝備給的數值 ----

    private static int Heat(GameState g) => g.Player.Stat(Stats.HeatResistance);
    private static BodySlot Slot(string id) => Body.Slots.Single(s => s.Id == id);

    private static GameObject WearScale(GameState g, string slot = "Body")
    {
        var scale = g.Bag.Add(GameObjectFactory.Create("AdamantScaleArmor"));
        Assert.True(g.Equip(scale, Slot(slot)));
        return g.Body.In(slot)!;
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 抗性_穿上加_每一種拿下來的方法都退回()
    {
        void Check(Action<GameState, GameObject> takeOff)
        {
            var g = new GameState(5);
            var scale = WearScale(g);
            Assert.Equal((12, 3), (Heat(g), g.Player.Stat(Stats.AcidResistance)));
            takeOff(g, scale);
            Assert.Equal((0, 0), (Heat(g), g.Player.Stat(Stats.AcidResistance)));
        }
        Check((g, _) => g.Unequip(Slot("Body")));
        Check((g, o) => g.Drop(o));
        Check((g, _) => g.Equip(g.Bag.Objects.First(o => o.Blueprint == "LeatherArmor"), Slot("Body")));
        // 壞掉：自動卸下
        Check((_, o) => o.FireEvent(new TakeDamageEvent { Damage = 20 }));
        Check((g, _) => g.Body.Equipped.Remove("Body"));
        // 死掉：東西掉在地上
        Check((g, _) => g.Body.HandleEvent(new DeathEvent()));
    }

    [Fact]
    public void 投擲武器格不加_裝備組換上才加()
    {
        var g = new GameState(5);
        WearScale(g, Body.ThrownSlot);
        Assert.Equal(0, Heat(g));
        g.Unequip(Slot(Body.ThrownSlot));
        var leather = g.SaveLoadout();
        WearScale(g);
        var scale = g.SaveLoadout();
        g.EquipLoadout(leather);
        Assert.Equal(0, Heat(g));
        g.EquipLoadout(scale);
        Assert.Equal(12, Heat(g));
    }

    private static GameState Reload(GameState g, Action<JsonNode>? edit = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe-gear-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            if (edit != null)
            {
                var root = JsonNode.Parse(File.ReadAllText(path))!;
                edit(root);
                File.WriteAllText(path, root.ToJsonString());
            }
            return SaveGame.Load(path)!;
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 讀檔後抗性照算_不會疊兩次()
    {
        var g = new GameState(5);
        WearScale(g);
        var back = Reload(Reload(g));
        Assert.Equal(12, Heat(back));
        back.Unequip(Slot("Body"));
        Assert.Equal(0, Heat(back));
    }

    // ---- 舊存檔 ----

    [Fact]
    public void 舊存檔的青銅與鐵換成同一階的東西()
    {
        var g = new GameState(5);
        g.Bag.Objects.Clear();
        foreach (var b in new[] { "CopperDagger", "BronzeArrow", "Club" }) g.Bag.Add(GameObjectFactory.Create(b));
        g.SetAutoPick(GameObjectFactory.Create("CopperDagger"), true);
        g.SaveLoadout();
        // 做成第 28 版的樣子：代號用舊的，也沒有 Tier、Mods 標籤
        var back = Reload(g, root =>
        {
            root["FormatVersion"] = 28;
            var me = root["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()).Single(o => (string?)o!["Blueprint"] == "Adventurer")!;
            JsonNode Part(string type) => me["Parts"]!.AsArray().Single(p => (string?)p!["Type"] == type)!;
            foreach (var o in Part("Inventory")["@Objects"]!.AsArray())
            {
                o!["Blueprint"] = (string)o["Blueprint"]! switch { "CopperDagger" => "BronzeDagger", "BronzeArrow" => "IronArrow", var same => same };
                o["Tags"] = new JsonObject { ["Category"] = "近戰武器" };
            }
            Part("Body")["@Equipped"]!["RightHand"]!["Blueprint"] = "IronLongSword";
            root["Loadouts"]![0]!["Slots"]!["RightHand"] = "BronzeLongSword";
            root["AutoPickOverrides"] = new JsonObject { ["BronzeDagger"] = true };
        });
        Assert.Equal("CopperLongSword", back.Body.In("RightHand")!.Blueprint);
        Assert.Equal(new[] { "BronzeArrow", "Club", "CopperDagger" }, back.Bag.Objects.Select(o => o.Blueprint).Order());
        var dagger = back.Bag.Objects.Single(o => o.Blueprint == "CopperDagger");
        Assert.Equal(("銅匕首", 2), (dagger.Name, dagger.GetPart<MeleeWeapon>()!.MaxDamage));
        Assert.Equal("CopperLongSword", back.Loadouts[0].Slots["RightHand"]);
        Assert.True(back.AutoPicks(dagger));
        // 跟新的併得成一疊
        back.Bag.Add(GameObjectFactory.Create("CopperDagger"));
        Assert.Equal(2, dagger.Count);
    }

    [Fact]
    public void 新存檔的青銅匕首還是青銅()
    {
        var g = new GameState(5);
        g.Bag.Add(GameObjectFactory.Create("BronzeDagger"));
        g.Bag.Add(GameObjectFactory.Create("IronWarHammer"));
        var back = Reload(g);
        Assert.Contains(back.Bag.Objects, o => o.Name == "青銅匕首");
        var hammer = back.Bag.Objects.Single(o => o.Blueprint == "IronWarHammer").GetPart<MeleeWeapon>()!;
        Assert.Equal(("2d3", 2, 6), (hammer.Damage, hammer.MinDamage, hammer.MaxDamage));
    }
}
