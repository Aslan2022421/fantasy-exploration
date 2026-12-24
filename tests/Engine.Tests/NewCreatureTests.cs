using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 換掉的 4 種與新加的 9 種生物：生得出來、出現在哪裡、反彈、射箭、丟石頭、舊存檔（Wildlife2.xml、Wildlife3.xml）
public class NewCreatureTests
{
    public NewCreatureTests() => TestData.Load();

    [Theory]
    [InlineData("Ogre", "食人魔", 22, 45, 3)]
    [InlineData("LizardMan", "蜥蜴人", 30, 100, 4)]
    [InlineData("Hydra", "九頭蛇", 32, 180, 8)]
    [InlineData("AmethystMan", "紫晶人", 22, 40, 5)]
    [InlineData("Kobold", "狗頭人", 3, 14, 0)]
    [InlineData("Troglodyte", "穴居人", 8, 16, 0)]
    [InlineData("Zombie", "殭屍", 18, 45, 0)]
    [InlineData("Mummy", "木乃伊", 22, 100, 0)]
    [InlineData("Ghoul", "食屍鬼", 23, 110, 0)]
    [InlineData("Centaur", "半人馬", 9, 40, 0)]
    [InlineData("Orc", "獸人", 15, 60, 5)]
    [InlineData("HillGiant", "山丘巨人", 21, 85, 5)]
    [InlineData("Treant", "樹人", 23, 120, 8)]
    public void 生得出來_數值照借的那一隻_有派系也有描述(string blueprint, string name, int level, int hp, int av)
    {
        var o = GameObjectFactory.Create(blueprint);
        Assert.Equal((name, level, hp, av), (o.Name, o.Stat(Stats.Level), o.Stat(Stats.Hitpoints), o.ArmorValue));
        Assert.True(Factions.Get(o.GetPart<Brain>()!.Faction)!.StartReputation <= -475);
        Assert.NotEqual("", o.Description);
        Assert.NotEqual(blueprint == "Hydra", o.HasTag("Humanoid"));
    }

    [Theory]
    [InlineData("BananaGrove", "Ogre", 50, 2, 6)]
    [InlineData("GreatLake", "LizardMan", 12, 1, 1)]
    [InlineData("GreatLake", "Hydra", 5, 1, 1)]
    [InlineData("Hills", "Centaur", 14.25, 1, 2)]
    [InlineData("Mountains", "Orc", 23.75, 1, 4)]
    [InlineData("Mountains", "HillGiant", 2.85, 1, 3)]
    [InlineData("Cave 1", "Kobold", 25, 1, 4)]
    public void 生成表的機率與數量(string table, string blueprint, double percent, int min, int max)
    {
        const int times = 20_000;
        var rng = new Random(3);
        var counts = Enumerable.Range(0, times).SelectMany(_ => Populations.Roll(table, rng)).Where(p => p.Blueprint == blueprint).Select(p => p.Count).ToList();
        Assert.InRange(100.0 * counts.Count / times, percent * 0.85, percent * 1.15);
        Assert.Equal((min, max), (counts.Min(), counts.Max()));
    }

    // 沒有的階級與地形也要確定沒有
    [Theory]
    [InlineData("Kobold", "Cave 1,Cave 2")]
    [InlineData("Troglodyte", "Cave 2,Cave 3")]
    [InlineData("Zombie", "Ruins")]
    [InlineData("Mummy", "AncientCity")]
    [InlineData("Ghoul", "AncientCity")]
    [InlineData("Treant", "DeepJungle")]
    [InlineData("AmethystMan", "CrystalLand")]
    public void 只在說好的地方(string blueprint, string where)
    {
        var tables = new[] { "Cave 1", "Cave 2", "Cave 3", "Cave 4", "Cave 5", "Cave 7", "Grassland", "Canyon", "Marsh", "Hills", "Desert", "Jungle", "Mountains",
            "ReedMarsh", "Craters", "River", "Ruins", "BananaGrove", "FungalForest", "DeepJungle", "GreatLake", "CoralReef", "AncientCity", "CrystalLand" };
        var rng = new Random(4);
        Assert.Equal(where.Split(','), tables.Where(t => Enumerable.Range(0, 1000).Any(_ => Populations.Roll(t, rng).Any(p => p.Blueprint == blueprint))));
    }

    [Theory]
    [InlineData("WorldRuins", "Zombie", 1)]
    [InlineData("WorldAncientCity", "Ghoul", 1)]
    [InlineData("WorldMountains", "Orc", 1)]
    [InlineData("WorldHills", "Centaur", 0)]
    [InlineData("WorldBananaGrove", "Ogre", 0)]
    public void 真的走進那種地形就碰得到_成群的站在一起(string land, string blueprint, int pack)
    {
        for (var seed = 1; seed < 6; seed++)
        {
            var world = new ZoneManager(seed);
            var spots = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
                where world.TerrainAt(x, y) == land && !world.IsVillage(x, y) select (x, y)).Take(12);
            foreach (var (x, y) in spots)
            {
                var found = world.GetZone(x, y, Zone.SurfaceZ).Creatures.Where(o => o.Blueprint == blueprint).ToList();
                if (found.Count <= pack) continue;
                // 每一隻身邊 6 格內都有同伴（都在第一隻的 3 格內）
                if (pack == 1) Assert.All(found, o => Assert.Contains(found, p => p != o && Math.Max(Math.Abs(p.X - o.X), Math.Abs(p.Y - o.Y)) <= 6));
                return;
            }
        }
        Assert.Fail($"{land} 找不到 {blueprint}");
    }

    // ---- 反彈 ----

    [Theory]
    [InlineData(1, 1)]
    [InlineData(39, 1)]
    [InlineData(40, 2)]
    [InlineData(100, 5)]
    public void 紫晶人彈回百分之五_至少一點(int damage, int back)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        var man = ConditionTests.Put(g, "AmethystMan", 1, 0);
        var other = ConditionTests.Put(g, "AmethystMan", 2, 0);
        Assert.Equal(damage, Damage.Deal(man, damage, g.Player));
        Assert.Equal(back, g.Player.GetStat(Stats.Hitpoints)!.Penalty);
        Assert.Contains(g.Log, l => l == $"紫晶人把 {back} 點傷害彈回給你。");
        // 兩個紫晶人互打：彈回去的不再彈回來
        Damage.Deal(man, damage, other);
        Assert.Equal((damage * 2, back), (man.GetStat(Stats.Hitpoints)!.Penalty, other.GetStat(Stats.Hitpoints)!.Penalty));
        // 沒有人打的傷害不彈
        Damage.Deal(man, 10);
        Assert.Equal(back, g.Player.GetStat(Stats.Hitpoints)!.Penalty);
    }

    [Fact]
    public void 射箭打紫晶人也會彈回()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        var man = ConditionTests.Put(g, "AmethystMan", 5, 0);
        man.ApplyEffect(new ParalyzedEffect { Duration = 9000 });
        man.GetStat(Stats.AV)!.BaseValue = 0;
        g.Bag.Add(TestData.Arrows(60));
        for (var i = 0; i < 40 && g.Player.GetStat(Stats.Hitpoints)!.Penalty == 0; i++) g.Fire(man.X, man.Y);
        Assert.Contains(g.Log, l => l.Contains("彈回給你"));
    }

    [Fact]
    public void 丟石頭的人被彈死_石頭照樣落地()
    {
        var g = ConditionTests.Field();
        var man = ConditionTests.Put(g, "AmethystMan", 5, 0);
        man.GetPart<ReflectDamage>()!.Percent = 100_000;
        man.GetStat(Stats.AV)!.BaseValue = 0;
        man.ApplyEffect(new ParalyzedEffect { Duration = 9000 });
        var giant = GameObjectFactory.Create("HillGiant");
        g.Zone.Add(giant, man.X + 4, man.Y);
        giant.GetPart<Brain>()!.AddOpinion(man, OpinionKind.Attack, 0);
        for (var i = 0; i < 30 && !giant.IsDead; i++) g.Wait();
        Assert.True(giant.IsDead);
        Assert.Contains(g.Zone.AllObjects(), o => o.Blueprint == "LargeStone");
        Assert.Equal(5, g.Zone.AllObjects().Where(o => o.Blueprint == "LargeStone").Sum(o => o.Count));
    }

    // ---- 射箭與丟石頭 ----

    // 一隻原樣的生物站在冒險者東邊 dx 格
    private static (GameState g, GameObject foe) Meet(string blueprint, int dx)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        var foe = GameObjectFactory.Create(blueprint, new Random(1));
        g.Zone.Add(foe, g.Player.X + dx, g.Player.Y);
        return (g, foe);
    }

    private static int Carried(GameObject o, string blueprint) => o.GetPart<Inventory>()!.Objects.Where(i => i.Blueprint == blueprint).Sum(i => i.Count);

    [Fact]
    public void 半人馬用裝備的弓射箭_射完走過來用匕首()
    {
        var (g, centaur) = Meet("Centaur", 8);
        var body = centaur.GetPart<Body>()!;
        Assert.Equal(("ShortBow", "CopperDagger"), (body.In(Body.RightMissileSlot)!.Blueprint, body.In("RightHand")!.Blueprint));
        Assert.InRange(Carried(centaur, "WoodenArrow"), 10, 20);
        var before = Carried(centaur, "WoodenArrow");
        for (var i = 0; i < 4; i++) g.Wait();
        Assert.InRange(before - Carried(centaur, "WoodenArrow"), 1, 8);
        Assert.Equal(g.Player.X + 8, centaur.X);
        for (var i = 0; i < 80; i++) g.Wait();
        Assert.Equal(0, Carried(centaur, "WoodenArrow"));
        Assert.Contains(g.Log, l => l.Contains("半人馬用銅匕首") && l.Contains("你"));
        var counts = Enumerable.Range(0, 200).Select(i => Carried(GameObjectFactory.Create("Centaur", new Random(i)), "WoodenArrow")).ToList();
        Assert.Equal((10, 20), (counts.Min(), counts.Max()));
    }

    [Fact]
    public void 山丘巨人丟完五顆石頭就走過來打()
    {
        var (g, giant) = Meet("HillGiant", 7);
        Assert.Equal(5, Carried(giant, "LargeStone"));
        g.Wait();
        g.Wait();
        Assert.Contains(g.Log, l => l.StartsWith("山丘巨人") && l.Contains("大石"));
        Assert.Equal(g.Player.X + 7, giant.X);
        for (var i = 0; i < 30; i++) g.Wait();
        Assert.Equal(0, Carried(giant, "LargeStone"));
        Assert.Equal(5, g.Zone.AllObjects().Where(o => o.Blueprint == "LargeStone").Sum(o => o.Count));
        Assert.Contains(g.Log, l => l.Contains("山丘巨人") && l.Contains("砸中你"));
    }

    // ---- 舊存檔 ----

    [Fact]
    public void 舊存檔裡換掉的四種讀進來是新的_屍體也是()
    {
        var renamed = new (string Old, string OldName, string New, string Name, string Meat)[]
        {
            ("CyclopsApe", "獨眼猿", "Ogre", "食人魔", ""), ("WaterSprite", "水妖", "LizardMan", "蜥蜴人", ""),
            ("SultanCroc", "巨鱷", "Hydra", "九頭蛇", "HydraMeat"), ("CrystalBeast", "水晶獸", "AmethystMan", "紫晶人", ""),
        };
        var g = ConditionTests.Field();
        for (var i = 0; i < 4; i++)
        {
            var o = GameObjectFactory.Create(renamed[i].New);
            g.Zone.Add(o, 60, 5 + i * 3);
            o.GetStat(Stats.Hitpoints)!.Penalty = 7;
            var corpse = GameObjectFactory.Create("Corpse");
            corpse.GetPart<Render>()!.DisplayName = renamed[i].OldName + "的屍體";
            if (i is 0 or 2) corpse.AddPart(new Butcherable { Meat = i == 0 ? "ApeMeat" : "CrocMeat" });
            g.Zone.Add(corpse, 70, 5 + i * 3);
        }
        g.Player.ApplyEffect(new TerrifiedEffect { Duration = 5, Source = g.Zone.Creatures.First(o => o.Blueprint == "Hydra") });

        var path = Path.Combine(Path.GetTempPath(), $"fe-new-{Guid.NewGuid():N}.json");
        GameState back;
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!;
            root["FormatVersion"] = 29;
            foreach (var o in root["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()))
            {
                var parts = o!["Parts"]!.AsArray();
                foreach (var p in parts.Where(p => (string?)p!["SourceBlueprint"] == "Hydra")) p!["SourceBlueprint"] = "SultanCroc";
                if (Array.FindIndex(renamed, r => r.New == (string?)o["Blueprint"]) is var i and >= 0) o["Blueprint"] = renamed[i].Old;
                if (parts.FirstOrDefault(p => (string?)p!["Type"] == nameof(ReflectDamage)) is { } later) parts.Remove(later);
            }
            File.WriteAllText(path, root.ToJsonString());
            back = SaveGame.Load(path)!;
        }
        finally { File.Delete(path); }

        Assert.Equal("Hydra", back.Player.GetEffect<TerrifiedEffect>()!.SourceBlueprint);
        for (var i = 0; i < 4; i++)
        {
            var o = back.Zone.CreatureAt(60, 5 + i * 3)!;
            Assert.Equal((renamed[i].New, renamed[i].Name, 7), (o.Blueprint, o.Name, o.GetStat(Stats.Hitpoints)!.Penalty));
            Assert.Equal(GameObjectFactory.Create(renamed[i].New).GetPart<Brain>()!.Faction, o.GetPart<Brain>()!.Faction);
            Assert.Equal(i != 2, o.HasTag("Humanoid"));
            var corpse = back.Zone.ObjectsAt(70, 5 + i * 3).Single(c => c.HasTag("Corpse"));
            Assert.Equal((renamed[i].Name + "的屍體", renamed[i].Meat), (corpse.Name, corpse.GetPart<Butcherable>()?.Meat ?? ""));
        }
        Assert.Equal(5, back.Zone.CreatureAt(60, 14)!.GetPart<ReflectDamage>()!.Percent);
        for (var i = 0; i < 20; i++) back.Wait();
    }
}
