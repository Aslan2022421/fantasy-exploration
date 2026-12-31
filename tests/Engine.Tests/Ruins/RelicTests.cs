using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 遺物（Relics、Relic、GearStats）：底材、加成、名字、專門對付的怪、穿脫、存檔
public class RelicTests
{
    public RelicTests() => TestData.Load();

    private static Ruin Make(RuinKind kind, int tier, string relic, RuinFate fate = RuinFate.Taken, string enemy = "Goblin")
    {
        var fact = new Fact("r:0", "霜門堡", 500, "500 年，尤里做出一件寶物。");
        return new Ruin(0, 0, tier, kind, fate, enemy, "霜門堡", relic, false, new[] { new[] { 1 } }) { Facts = new[] { fact, fact, fact, fact }, Kingdom = new Kingdom("奧德蘭", 1, 2, 3) };
    }

    private static Relic Part(GameObject o) => o.GetPart<Relic>()!;

    [Theory]
    [InlineData(RuinKind.Castle, "力量")]
    [InlineData(RuinKind.Tower, "智力")]
    [InlineData(RuinKind.Temple, "感知")]
    [InlineData(RuinKind.Tomb, "抗寒")]
    [InlineData(RuinKind.Town, "魅力")]
    [InlineData(RuinKind.Mine, "體質")]
    public void 照遺跡的種類加屬性_低階一到二_高階三到四_抗寒照階級(RuinKind kind, string name)
    {
        var of = Relic.StatBonuses.Single(b => b.Name == name).Of;
        for (var tier = 1; tier <= 8; tier++)
            for (var seed = 0; seed < 30; seed++)
            {
                // 武器的普通加成不會加在屬性上，看得到的就是照來歷加的
                var amount = of(Part(Relics.Create(Make(kind, tier, "IronLongSword"), new Random(seed))));
                if (name == "抗寒") Assert.InRange(amount, 20 + Math.Max(0, tier - 4) * 20, 30 + Math.Max(0, tier - 4) * 20);
                else Assert.InRange(amount, tier <= 4 ? 1 : 3, tier <= 4 ? 2 : 4);
            }
    }

    [Fact]
    public void 名字跟著遺跡_顏色不同_查看寫得出來歷_值錢_不擲附加特性()
    {
        ItemMods.Chance = 100;
        try
        {
            foreach (var (blueprint, name) in new[] { ("SteelLongSword", "劍"), ("IronHelmet", "盔"), ("CopperBuckler", "盾"), ("ShortBow", "弓"), ("SteelBoots", "靴"), ("AdamantScaleArmor", "甲"), ("Club", "棍"), ("BronzeWarHammer", "鎚") })
            {
                var o = Relics.Create(Make(RuinKind.Castle, 4, blueprint), new Random(1));
                Assert.Equal(("霜門堡之" + name, DfColor.LightMagenta), (o.Name, o.GetPart<Render>()!.Color));
                Assert.Equal("出自霜門堡。500 年，尤里做出一件寶物。", o.Description);
                Assert.False(o.HasPart<ItemMods>());
                Assert.Equal(1100, o.ValueEach);
                Assert.True(o.IsImportant);
                Assert.Contains("打中哥布林時，4% 機率砍下頭", Part(o).Lines);
            }
        }
        finally { ItemMods.Chance = 0; }
        Assert.Equal("", Part(Relics.Create(Make(RuinKind.Castle, 4, "IronHelmet", RuinFate.Abandoned), new Random(1))).Prey);
    }

    [Fact]
    public void 每一件都有一項普通加成()
    {
        foreach (var blueprint in Enumerable.Range(1, 5).SelectMany(Ruins.RelicBases).Distinct())
        {
            var plain = GameObjectFactory.Create(blueprint);
            var texts = new HashSet<string>();
            for (var seed = 0; seed < 40; seed++)
            {
                var o = Relics.Create(Make(RuinKind.Tower, 2, blueprint), new Random(seed));
                var relic = Part(o);
                texts.Add(relic.Extra + string.Join("、", Relic.StatBonuses.Where(b => b.Name != "智力" && b.Of(relic) != 0).Select(b => b.Name)));
                if (o.GetPart<MeleeWeapon>() is { } w && plain.GetPart<MeleeWeapon>() is { } was && !o.HasPart<Armor>())
                    Assert.True(w.MinDamage + w.MaxDamage + w.MaxStrengthBonus + w.HitBonus + w.PenBonus > was.MinDamage + was.MaxDamage + was.MaxStrengthBonus + was.HitBonus + was.PenBonus, blueprint);
                Assert.Equal((plain.GetStat(Stats.Hitpoints)?.BaseValue ?? 0) + (plain.GetStat(Stats.Hitpoints) == null ? 0 : 100), o.GetStat(Stats.Hitpoints)?.BaseValue ?? 0);
            }
            Assert.True(texts.Count >= 2, $"{blueprint} 的加成只有 {string.Join("／", texts)}");
        }
    }

    // ---- 穿戴 ----

    [Fact]
    public void 拿在手上就加_放下就退回_體質連生命上限一起()
    {
        var g = new GameState(3);
        g.Player.GetStat(Stats.Level)!.BaseValue = 11;
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        var (max, constitution) = (hp.BaseValue, g.Player.Stat(Stats.Constitution));
        var sword = Relics.Create(Make(RuinKind.Mine, 8, "IronLongSword"), new Random(2));
        Part(sword).Constitution = 4;
        g.Bag.Add(sword);
        Assert.True(g.Equip(sword, Body.Slots.Single(s => s.Id == "RightHand")));
        Assert.Equal(constitution + 4, g.Player.Stat(Stats.Constitution));
        // 4 點加上修正 +2 × 10 級
        Assert.Equal(max + 4 + 20, hp.BaseValue);
        g.Body.Equipped.Remove("RightHand");
        Assert.Equal((constitution, max), (g.Player.Stat(Stats.Constitution), hp.BaseValue));
    }

    [Fact]
    public void 專門對付的那一種打中時有機率砍下頭_別種不會_穿著的護甲也算()
    {
        var g = new GameState(4);
        g.Actions.VaryEnergy = false;
        var helmet = Relics.Create(Make(RuinKind.Castle, 8, "AdamantHelmet"), new Random(1));
        Part(helmet).SlayPercent = 100;
        g.Bag.Add(helmet);
        g.Equip(helmet, Body.Slots.Single(s => s.Id == "Head"));
        var (dx, dy) = TestData.FreeDir(g);
        GameObject Fight(string kind)
        {
            var foe = GameObjectFactory.Create(kind);
            foe.GetStat(Stats.Hitpoints)!.BaseValue = 5000;
            g.Zone.Add(foe, g.Player.X + dx, g.Player.Y + dy);
            var hits = g.Log.Count;
            while (!foe.IsDead && !g.Log.Skip(hits).Any(l => l.StartsWith("你") && l.Contains($"中{foe.Name}") && !l.Contains("沒")))
            {
                g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
                g.AttackObject(foe);
            }
            return foe;
        }
        var orc = Fight("Orc");
        Assert.False(orc.IsDead);
        orc.Zone!.Remove(orc);
        Assert.True(Fight("Goblin").IsDead);
        Assert.Contains("你砍下哥布林的頭！", g.Log);
    }

    [Fact]
    public void 存檔讀回來加成一樣_不會越讀越多_裝備組記得是哪一件()
    {
        var dir = Path.Combine(Path.GetTempPath(), "fe-relic-tests");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "relic.json");
        var g = new GameState(3);
        var sword = Relics.Create(Make(RuinKind.Mine, 8, "SteelLongSword"), new Random(2));
        g.Bag.Add(sword);
        g.Bag.Add(GameObjectFactory.Create("SteelLongSword"));
        g.Equip(sword, Body.Slots.Single(s => s.Id == "RightHand"));
        var loadout = g.SaveLoadout();
        Assert.Equal("霜門堡之劍", loadout.NameAt("RightHand", g));
        var (hp, constitution) = (g.Player.GetStat(Stats.Hitpoints)!.BaseValue, g.Player.Stat(Stats.Constitution));
        for (var i = 0; i < 3; i++)
        {
            SaveGame.Save(g, path);
            g = SaveGame.Load(path)!;
            Assert.Equal((hp, constitution), (g.Player.GetStat(Stats.Hitpoints)!.BaseValue, g.Player.Stat(Stats.Constitution)));
        }
        Assert.Equal(Part(sword).Lines, g.Body.In("RightHand")!.GetPart<Relic>()!.Lines);
        var worn = g.Body.In("RightHand")!;
        g.Body.Equipped.Remove("RightHand");
        g.Bag.Add(worn);
        g.EquipLoadout(g.Loadouts[0]);
        Assert.Equal("霜門堡之劍", g.Body.In("RightHand")!.Name);
    }
}
