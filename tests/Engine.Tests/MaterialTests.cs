using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 製造的材料從哪裡來：礦坑、砍樹、剝皮、水邊的亞麻
public class MaterialTests
{
    public MaterialTests() => TestData.Load();

    internal static int Have(GameState g, string blueprint) => g.Bag.Objects.Where(o => o.Blueprint == blueprint).Sum(o => o.Count);

    internal static void Hold(GameState g, string blueprint)
    {
        g.Body.Equipped.Clear();
        g.Equip(g.Bag.Add(GameObjectFactory.Create(blueprint)), Body.Slots.Single(s => s.Id == "RightHand"));
    }

    private static readonly string[] Trees = { "OakTree", "PineTree", "BanyanTree", "AcaciaTree", "MahoganyTree", "PalmTree", "DatePalm" };

    [Fact]
    public void 每種樹拿斧頭砍一次就倒_得到兩到四段_留下可以走的樹樁()
    {
        var g = ConditionTests.Field();
        Hold(g, "CopperBattleAxe");
        var amounts = new HashSet<int>();
        foreach (var kind in Trees.SelectMany(t => Enumerable.Repeat(t, 6)))
        {
            g.Bag.Objects.Clear();
            var tree = ConditionTests.Put(g, kind, 1, 0);
            var wood = tree.GetPart<Choppable>()!.Wood;
            Assert.Equal(Choppable.Chop, g.UseOf(tree)!.Command);
            var turns = g.TurnsSurvived;
            g.Perform(tree, Choppable.Chop);
            Assert.Equal(turns + 1, g.TurnsSurvived);
            Assert.Null(tree.Zone);
            Assert.InRange(Have(g, wood), 2, 4);
            amounts.Add(Have(g, wood));
            var stump = Assert.Single(g.Zone.ObjectsAt(41, 12));
            Assert.Equal("Stump", stump.Blueprint);
            Assert.True(g.Zone.CanEnter(g.Player, 41, 12));
            g.Zone.Remove(stump);
        }
        Assert.Equal(new[] { 2, 3, 4 }, amounts.Order());
    }

    [Fact]
    public void 沒有斧頭_拿鎬_附近有敵人都砍不了_不花時間()
    {
        var g = ConditionTests.Field();
        var tree = ConditionTests.Put(g, "OakTree", 1, 0);
        foreach (var tool in new[] { "CopperLongSword", "Pickaxe" })
        {
            Hold(g, tool);
            Assert.Null(g.UseOf(tree));
            var before = g.Actions.Segments;
            g.Perform(tree, Choppable.Chop);
            Assert.Equal("你手上沒有斧頭。", g.Log[^1]);
            Assert.Equal(before, g.Actions.Segments);
        }
        Hold(g, "IronBattleAxe");
        ConditionTests.Put(g, "Wolf", -4, 0);
        var now = g.Actions.Segments;
        g.Perform(tree, Choppable.Chop);
        Assert.Equal("附近有敵人，不能砍樹。", g.Log[^1]);
        Assert.Equal((now, g.Zone), (g.Actions.Segments, tree.Zone));
    }

    [Fact]
    public void 香蕉樹_巨菇_晶柱砍不到木材()
    {
        foreach (var kind in new[] { "BananaTree", "GiantMushroom", "CrystalPillar" }) Assert.False(GameObjectFactory.Create(kind).HasPart<Choppable>());
    }

    [Fact]
    public void 旁邊一整片同一種樹_空白鍵只列一棵()
    {
        var g = ConditionTests.Field();
        Hold(g, "CopperBattleAxe");
        foreach (var (dx, dy) in new[] { (1, 0), (1, 1), (0, 1) }) ConditionTests.Put(g, "OakTree", dx, dy);
        ConditionTests.Put(g, "PineTree", -1, 0);
        Assert.Equal(new[] { "OakTree", "PineTree" }, g.UsableNearby.Select(o => o.Blueprint).Order());
    }

    [Fact]
    public void 木材到了上限_樹照樣倒_得不到東西()
    {
        var g = ConditionTests.Field();
        Hold(g, "CopperBattleAxe");
        var full = GameObjectFactory.Create("OakWood");
        full.GetPart<Stacker>()!.Count = 40;
        g.Bag.Add(full);
        var tree = ConditionTests.Put(g, "OakTree", 1, 0);
        g.Perform(tree, Choppable.Chop);
        Assert.Null(tree.Zone);
        Assert.Equal(40, Have(g, "OakWood"));
    }

    [Fact]
    public void 舊存檔的樹讀進來也砍得倒_鐵砧也能用()
    {
        var g = ConditionTests.Field();
        ConditionTests.Put(g, "OakTree", 1, 0);
        ConditionTests.Put(g, "Anvil", 0, 1);
        var path = Path.Combine(Path.GetTempPath(), $"fe-wood-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            json["FormatVersion"] = 41;
            json.AsObject().Remove("KnownRecipes");
            foreach (var o in json["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()))
                foreach (var p in o!["Parts"]!.AsArray().Where(p => (string?)p!["Type"] is nameof(Choppable) or nameof(Anvil)).ToList()) o["Parts"]!.AsArray().Remove(p);
            File.WriteAllText(path, json.ToJsonString());
            var back = SaveGame.Load(path)!;
            Assert.Empty(back.KnownRecipes);
            Assert.True(back.AnvilNear);
            Assert.Equal("OakWood", back.Zone.ObjectsAt(41, 12).Single().GetPart<Choppable>()!.Wood);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 切屍體約四分之一多一張皮_舊版沒有皮的不出皮()
    {
        var g = ConditionTests.Field();
        const int n = 1200;
        for (var i = 0; i < n; i++) Cut("WolfMeat");
        Assert.Equal(n, Have(g, "WolfMeat"));
        // 四個標準差約 5%
        Assert.InRange(Have(g, "WolfPelt") / (double)n, 0.20, 0.30);
        for (var i = 0; i < 60; i++) Cut("HydraMeat");
        Assert.Equal(new[] { "WolfPelt" }, g.Bag.Objects.Select(o => o.Blueprint).Where(b => b.EndsWith("Pelt")));

        void Cut(string meat)
        {
            var corpse = GameObjectFactory.Create("Corpse");
            corpse.AddPart(new Butcherable { Meat = meat });
            g.Zone.Add(corpse, 40, 12);
            g.Perform(corpse, Butcherable.Butcher);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 亞麻長在離水兩格內的泥土上_開局那一帶的河邊與草原水池旁找得到()
    {
        var world = new ZoneManager(11);
        foreach (var (land, take, least) in new[] { (TerrainFeatures.River, 12, 12), ("WorldGrassland", 60, 5) })
        {
            var zones = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
                where world.TerrainAt(x, y) == land && !world.IsVillage(x, y) select (x, y)).Take(take).Select(p => world.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();
            var found = zones.SelectMany(z => z.AllObjects().Where(o => o.Blueprint == "FlaxPlant")).ToList();
            Assert.InRange(found.Count, least, int.MaxValue);
            Assert.All(found, o =>
            {
                Assert.All(o.Zone!.ObjectsAt(o.X, o.Y).Where(u => u != o && !u.IsCreature), u => Assert.True(u.HasTag("Floor") && !u.IsWater && !u.HasTag("Road")));
                Assert.Contains(from dx in Enumerable.Range(-2, 5) from dy in Enumerable.Range(-2, 5) where Zone.Inside(o.X + dx, o.Y + dy)
                    from w in o.Zone!.ObjectsAt(o.X + dx, o.Y + dy) select w, w => w.IsWater || w.GetPart<LiquidVolume>() is { IsPool: true });
            });
        }
    }

    [Fact]
    public void 錫礦與煤從礦坑挖得到_上限照舊版()
    {
        Assert.Contains("TinOre", Mine.ParseWeights(Terrains.Tag("WorldCanyon", "Mine")).Keys);
        Assert.Contains("TinOre", Mine.ParseWeights(Terrains.Tag("WorldCraters", "Mine")).Keys);
        Assert.Contains("Coal", Mine.ParseWeights(Terrains.Tag("WorldHills", "Mine")).Keys);
        foreach (var (what, cap) in new[] { ("TinOre", "40"), ("Coal", "120"), ("Flax", "40"), ("OakWood", "40") })
            Assert.Equal(cap, GameObjectFactory.Get(what).Tags["Cap"]);
    }
}
