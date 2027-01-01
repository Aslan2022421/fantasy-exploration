using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 針葉林、凍原、冰原：生物、樹、植株、礦、皮毛（Wildlife5.xml、WorldTerrain3.xml）
public class ColdLandTests
{
    public ColdLandTests() => TestData.Load();

    private static readonly Lazy<List<ZoneManager>> Worlds = new(() => Enumerable.Range(40, 12).Select(s => new ZoneManager(s)).ToList());

    // 走得到、不在聚落裡、沒有據點與遺跡的區；wild 是比對住著哪種地形的生物，不是比對地形
    private static List<Zone> ZonesOf(string land, int count, bool wild = false) => Worlds.Value.SelectMany(zm =>
        (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where (wild ? zm.WildAt(x, y) : zm.TerrainAt(x, y)) == land && zm.CanReach(x, y) && zm.SettlementAt(x, y) == null && zm.Lairs.At(x, y) == null && zm.Ruins.At(x, y) == null
            select (zm, x, y)).Where((_, i) => i % 7 == 0).Take(count / 3 + 1)).Take(count).Select(p => p.zm.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();

    [Theory]
    [InlineData("Elk", "麋鹿", 12, 40, 3, false)]
    [InlineData("Mammoth", "長毛象", 29, 175, 8, false)]
    [InlineData("PolarBear", "北極熊", 15, 50, 6, true)]
    [InlineData("WinterWolf", "冬狼", 18, 20, 0, true)]
    [InlineData("SaberTooth", "劍齒虎", 12, 45, 7, true)]
    [InlineData("Yeti", "雪怪", 30, 90, 7, true)]
    [InlineData("IceMephit", "冰霜魔", 12, 30, 3, true)]
    public void 數值照借的那一隻_吃草的不惹牠不理人(string blueprint, string name, int level, int hp, int av, bool hostile)
    {
        var o = GameObjectFactory.Create(blueprint);
        Assert.Equal((name, level, hp, av), (o.Name, o.Stat(Stats.Level), o.Stat(Stats.Hitpoints), o.ArmorValue));
        Assert.Equal(hostile, GameState.StartsHostile(blueprint));
        Assert.NotEqual("", o.Description);
    }

    // 世界地圖上的字加顏色不能撞，區裡的生物也一樣
    [Fact]
    public void 字與顏色不跟別種生物撞()
    {
        var looks = GameObjectFactory.Names.Where(n => GameObjectFactory.Get(n).Tags.ContainsKey("Creature")).Select(n => (Name: n, Look: GameObjectFactory.Create(n).GetPart<Render>()!)).ToList();
        foreach (var name in new[] { "Elk", "Mammoth", "PolarBear", "WinterWolf", "SaberTooth", "Yeti", "IceMephit" })
        {
            var mine = looks.Single(l => l.Name == name).Look;
            Assert.DoesNotContain(looks, l => l.Name != name && (l.Look.RenderString, l.Look.Color) == (mine.RenderString, mine.Color));
        }
    }

    [Theory]
    [InlineData("Taiga", "Elk", 47.5, 2, 12)]
    [InlineData("Taiga", "Wolf", 23.75, 1, 4)]
    [InlineData("Taiga", "BrownBear", 23.75, 1, 2)]
    [InlineData("Tundra", "Mammoth", 14.25, 1, 2)]
    [InlineData("Tundra", "PolarBear", 23.75, 1, 2)]
    [InlineData("Tundra", "WinterWolf", 23.75, 1, 4)]
    public void 生成表的機率與數量(string table, string blueprint, double percent, int min, int max)
    {
        const int times = 20_000;
        var rng = new Random(3);
        var counts = Enumerable.Range(0, times).SelectMany(_ => Populations.Roll(table, rng)).Where(p => p.Blueprint == blueprint).Select(p => p.Count).ToList();
        Assert.InRange(100.0 * counts.Count / times, percent * 0.85, percent * 1.15);
        Assert.Equal((min, max), (counts.Min(), counts.Max()));
    }

    [Theory]
    [InlineData("Taiga", "BrownBear,Elk,Wolf")]
    [InlineData("Tundra", "Mammoth,PolarBear,WinterWolf")]
    [InlineData("IceField", "IceMephit,WinterWolf,Yeti")]
    [InlineData("ColdMountains", "BrownBear,GiantEagle,Goat,HillGiant,Orc,SaberTooth")]
    public void 每種地形只有說好的那幾種(string table, string kinds) =>
        Assert.Equal(kinds.Split(','), Populations.BlueprintsIn(table).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("WorldTaiga", "Elk,Wolf,BrownBear")]
    [InlineData("WorldTundra", "Mammoth,PolarBear,WinterWolf")]
    [InlineData("WorldIceField", "Yeti,WinterWolf,IceMephit")]
    public void 真的走進去碰得到(string land, string kinds)
    {
        var seen = ZonesOf(land, 60).SelectMany(z => z.Creatures).Select(o => o.Blueprint).ToHashSet();
        Assert.Superset(kinds.Split(',').ToHashSet(), seen);
    }

    [Fact]
    public void 劍齒虎在緊鄰針葉林與凍原的山上_世界地圖上還是山地()
    {
        foreach (var zm in Worlds.Value)
            foreach (var (x, y) in Geography.Cells.Where(p => zm.Terrains.WildAt(p.x, p.y) == Terrains.ColdMountains && zm.Terrains.Land.IsLand(p.x, p.y)))
                Assert.Equal((Terrains.Mountains, 4), (zm.Terrains.At(x, y), Terrains.Number(Terrains.ColdMountains, "Tier")));
        Assert.Contains(ZonesOf(Terrains.ColdMountains, 90, wild: true).SelectMany(z => z.Creatures), o => o.Blueprint == "SaberTooth");
        Assert.DoesNotContain("SaberTooth", Populations.BlueprintsIn("Mountains"));
    }

    [Fact]
    public void 針葉林雲杉為主_有寒地漿果_凍原沒有樹_有杜香與苔蘚_冰原只有冰雪()
    {
        int Count(IEnumerable<Zone> zones, string blueprint) => zones.Sum(z => z.AllObjects().Count(o => o.Blueprint == blueprint));
        int Trees(IEnumerable<Zone> zones) => zones.Sum(z => z.AllObjects().Count(o => o.HasTag("Tree")));
        var (taiga, tundra, ice) = (ZonesOf("WorldTaiga", 20), ZonesOf("WorldTundra", 20), ZonesOf("WorldIceField", 20));
        Assert.True(Count(taiga, "SpruceTree") > 3 * Count(taiga, "BirchTree") && Count(taiga, "BirchTree") > 0);
        Assert.Equal(Trees(taiga), Count(taiga, "SpruceTree") + Count(taiga, "BirchTree"));
        Assert.InRange(Count(taiga, "ColdBerryPlant") / 20.0, 5, 12);
        Assert.Equal(0, Trees(tundra));
        Assert.InRange(Count(tundra, "LabradorTeaPlant") / 20.0, 8, 20);
        Assert.True(Count(tundra, "Moss") > 0);
        Assert.Equal(0, Trees(ice));
        Assert.True(Count(ice, "Snow") > 0);
        Assert.DoesNotContain(ice.SelectMany(z => z.AllObjects()), o => o.HasPart<Harvestable>() || o.HasPart<OreRock>());
    }

    [Fact]
    public void 礦岩多半是鐵礦岩_有少量冰晶礦岩()
    {
        foreach (var land in new[] { "WorldTaiga", "WorldTundra" })
        {
            var weights = OreBuilder.OnSurface(land);
            Assert.Equal((45, 6), (weights["IronOre"], weights["FrostCrystal"]));
            Assert.Equal("IronOre", OreBuilder.MainOre(land));
            var zm = Worlds.Value[0];
            var kinds = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
                where zm.TerrainAt(x, y) == land select OreBuilder.KindsBelow(zm, x, y, Zone.SurfaceZ + 1)).ToList();
            Assert.InRange(kinds.Count(k => k[0] == "IronOre") / (double)kinds.Count, 0.55, 0.75);
            Assert.InRange(kinds.Count(k => k.Contains("FrostCrystal")) / (double)kinds.Count, 0.1, 0.35);
        }
    }

    [Theory]
    [InlineData("Elk", "麋鹿")]
    [InlineData("Mammoth", "長毛象")]
    [InlineData("PolarBear", "北極熊")]
    [InlineData("WinterWolf", "冬狼")]
    [InlineData("SaberTooth", "劍齒虎")]
    public void 切得到肉與皮毛_肉烤得熟_皮能鞣(string blueprint, string name)
    {
        var meat = GameObjectFactory.Create(blueprint).GetPart<Corpse>()!.Meat;
        Assert.Equal(name + "肉", GameObjectFactory.NameOf(meat));
        Assert.Equal("烤" + name + "肉", GameObjectFactory.NameOf(GameObjectFactory.Create(meat).GetPart<Food>()!.Roasted));
        var pelt = GameObjectFactory.Get(meat).Tags["Pelt"];
        Assert.Equal((name + "皮", "Pelt"), (GameObjectFactory.NameOf(pelt), GameObjectFactory.Get(pelt).Tags["Material"]));
    }

    // 生物不給技能：冬狼不吐寒氣，只會咬；圍攻跟狼一樣
    [Fact]
    public void 冬狼只會咬()
    {
        var (winter, wolf) = (GameObjectFactory.Create("WinterWolf"), GameObjectFactory.Create("Wolf"));
        Assert.Equal(wolf.Parts.Select(p => p.GetType()).Order(Comparer<Type>.Create((a, b) => string.CompareOrdinal(a.Name, b.Name))),
            winter.Parts.Select(p => p.GetType()).Order(Comparer<Type>.Create((a, b) => string.CompareOrdinal(a.Name, b.Name))));
        Assert.Equal(120, winter.Stat(Stats.Speed));
    }
}
