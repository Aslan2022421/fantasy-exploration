using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 礦坑：放在哪裡、挖一次、組成、上限、挖空、存讀檔
public class MineTests
{
    public MineTests() => TestData.Load();

    private const string Copper = "CopperOre:20,Stone:10";
    private static readonly string[] Lands = { "WorldHills", "WorldCanyon", "WorldMountains", "WorldCraters", "WorldCrystalLand" };

    private static List<Mine> MinesIn(Zone z) => z.AllObjects().Select(o => o.GetPart<Mine>()).OfType<Mine>().ToList();
    private static bool Solid(Zone z, int x, int y) => z.ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true);

    // 冒險者在 (40, 12)，礦坑佔 (41～43, 11～13)
    private static (GameState G, Mine Mine) Site(string yields = Copper, bool armed = true, int seed = 5)
    {
        var g = ConditionTests.Field(seed);
        g.Body.Equipped.Clear();
        if (armed) g.Equip(g.Bag.Add(GameObjectFactory.Create("Pickaxe")), Body.Slots.Single(s => s.Id == "RightHand"));
        foreach (var (x, y) in from x in Enumerable.Range(38, 9) from y in Enumerable.Range(9, 7) select (x, y)) g.Zone.Add(GameObjectFactory.Create("Dirt"), x, y);
        MineBuilder.Put(g.Zone, yields, 41, 11, new Random(seed));
        return (g, g.Zone.ObjectsAt(41, 12).Select(o => o.GetPart<Mine>()).OfType<Mine>().Single());
    }

    private static void Dig(GameState g, Mine m) => g.Perform(m.Parent, Mine.Dig);

    private static List<(string Land, Zone Zone)> Surface(IEnumerable<string> lands, int perLand)
    {
        var world = new ZoneManager(11);
        var all = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight) where !world.IsVillage(x, y) select (x, y)).GroupBy(p => world.TerrainAt(p.x, p.y)).ToDictionary(g => g.Key, g => g.ToList());
        return lands.SelectMany(l => all[l].Take(perLand).Select(p => (l, world.GetZone(p.x, p.y, Zone.SurfaceZ)))).ToList();
    }

    [Fact]
    public void 空地上約兩成二的區有一處_沒有標籤的地形不放()
    {
        var hits = 0;
        const int n = 3000;
        for (var i = 0; i < n; i++)
        {
            var z = new Zone();
            MineBuilder.Place(z, "WorldHills", new Random(i * 7919));
            var count = MinesIn(z).Count;
            Assert.True(count is 0 or 9);
            if (count == 9) hits++;
        }
        Assert.InRange(hits / (double)n, 0.195, 0.245);
        for (var i = 0; i < 100; i++)
        {
            var z = new Zone();
            MineBuilder.Place(z, "WorldGrassland", new Random(i));
            Assert.Empty(MinesIn(z));
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 真的地表_九格在空地上_外圍走得過去_不把區切斷()
    {
        var zones = Surface(Lands, 60);
        var found = 0;
        foreach (var (land, z) in zones)
        {
            var mines = MinesIn(z);
            if (mines.Count == 0) continue;
            found++;
            Assert.Equal(9, mines.Count);
            Assert.Equal(9, mines[4].Cells.Count);
            Assert.Equal(Terrains.Tag(land, "Mine").Split(':')[0] + "Mine", mines[0].Parent.Blueprint);
            Assert.Contains(mines[0].Left, new[] { 12, 16, 20 });
            Assert.Single(mines.Select(m => (m.Site, m.Layers, m.Left)).Distinct());
            int x0 = mines.Min(m => m.Parent.X), y0 = mines.Min(m => m.Parent.Y);
            Assert.InRange(x0, 2, Zone.Width - 5);
            Assert.InRange(y0, 2, Zone.Height - 5);
            for (var x = x0 - 1; x <= x0 + 3; x++)
                for (var y = y0 - 1; y <= y0 + 3; y++)
                {
                    var inside = x >= x0 && y >= y0 && x < x0 + 3 && y < y0 + 3;
                    Assert.Equal(inside, Solid(z, x, y));
                    if (inside) Assert.All(z.ObjectsAt(x, y), o => Assert.True(o.HasPart<Mine>() || (o.HasTag("Floor") && !o.IsWater && !o.HasTag("Road"))));
                }
            // 拿掉礦坑前後，走得到的格子只差那九格
            var with = ZoneBuilder.Reachable(z, x0 - 1, y0 - 1);
            foreach (var m in mines) z.Remove(m.Parent);
            var without = ZoneBuilder.Reachable(z, x0 - 1, y0 - 1);
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                    if (!(x >= x0 && y >= y0 && x < x0 + 3 && y < y0 + 3)) Assert.Equal(without[x, y], with[x, y]);
        }
        Assert.InRange(found / (double)zones.Count, 0.12, 0.32);
        Assert.All(Surface(new[] { "WorldGrassland", "WorldDesert" }, 40), p => Assert.Empty(MinesIn(p.Zone)));
    }

    [Fact]
    public void 樣子照圖樣_查看寫剩幾層()
    {
        var (g, m) = Site();
        string Row(int y) => string.Concat(Enumerable.Range(41, 3).Select(x => g.Zone.TopRender(x, y)!.RenderString));
        Assert.Equal(new[] { "•♦•", "♦♦♦", "•♦•" }, new[] { Row(11), Row(12), Row(13) });
        Assert.True(g.Zone.BlocksSight(42, 12));
        foreach (var c in m.Cells) c.Left = 9;
        Assert.Equal("還剩三層。", m.Look);
        foreach (var c in m.Cells) c.Left = 8;
        Assert.Equal("還剩兩層。", m.Look);
        Assert.EndsWith("還剩兩層。", m.Parent.Description);
    }

    [Fact]
    public void 沒鎬或附近有敵人都挖不了_不花時間()
    {
        var (g, m) = Site(armed: false);
        var (seg, left) = (g.Actions.Segments, m.Left);
        Dig(g, m);
        Assert.Equal("你手上沒有挖掘工具。", g.Log[^1]);
        Assert.Equal((seg, left), (g.Actions.Segments, m.Left));

        var (g2, m2) = Site();
        ConditionTests.Put(g2, "Wolf", -3, 0);
        seg = g2.Actions.Segments;
        Dig(g2, m2);
        Assert.Equal("附近有敵人，不能挖礦。", g2.Log[^1]);
        Assert.Equal((seg, m2.Layers * 4), (g2.Actions.Segments, m2.Left));
    }

    [Fact]
    public void 貼著一格就能挖任一格_一次一個動作_一到兩塊()
    {
        var (g, m) = Site();
        var far = g.Zone.ObjectsAt(43, 13).Single(o => o.HasPart<Mine>());
        Assert.True(g.UseOf(far) is { Command: Mine.Dig });
        Assert.Single(g.UsableNearby, o => o.HasPart<Mine>());
        var (turns, left) = (g.TurnsSurvived, m.Left);
        g.Perform(far, Mine.Dig);
        Assert.Equal(turns + 1, g.TurnsSurvived);
        Assert.All(m.Cells, c => Assert.Equal(left - 1, c.Left));
        var got = g.Bag.Objects.Single(o => o.Blueprint is "CopperOre" or "Stone");
        Assert.InRange(got.Count, 1, 2);
        Assert.Contains($"你挖到了{got.PlainName}（{got.Count}）。", g.Log);

        // 隔一格就挖不到
        g.Zone.TryMove(g.Player, 39, 12);
        g.Perform(m.Parent, Mine.Dig);
        Assert.Equal(left - 1, m.Left);
    }

    // 背包裝到剛好不超重，再多 1 就走不動
    private static void FillUp(GameState g)
    {
        var heavy = GameObjectFactory.Create("OakWood");
        heavy.GetPart<Physics>()!.Weight = (int)(g.Player.MaxCarriedWeight - g.Player.CarriedWeight);
        g.Bag.Add(heavy);
        Assert.False(g.Player.IsOverburdened);
    }

    private const string TooHeavy = "你帶的東西太重，走不動了。";

    [Fact]
    public void 挖礦與切肉後太重會提醒_不重的不提()
    {
        var (light, lightMine) = Site();
        Dig(light, lightMine);
        Assert.DoesNotContain(TooHeavy, light.Log);
        var (g, m) = Site();
        FillUp(g);
        Dig(g, m);
        Assert.Single(g.Log, l => l == TooHeavy);

        foreach (var full in new[] { false, true })
        {
            var at = ConditionTests.Field();
            if (full) FillUp(at);
            var corpse = GameObjectFactory.Create("Corpse");
            corpse.AddPart(new Butcherable { Meat = "WolfMeat", Amount = 2 });
            at.Zone.Add(corpse, 40, 12);
            at.Perform(corpse, Butcherable.Butcher);
            Assert.Equal(full ? 1 : 0, at.Log.Count(l => l == TooHeavy));
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 組成第一次挖就固定_金屬礦兩種都有_晶礦一到兩種_丘陵只出石塊與煤()
    {
        var kinds = new HashSet<string>();
        for (var seed = 1; seed <= 30; seed++)
        {
            var (g, m) = Site(seed: seed);
            Dig(g, m);
            var seam = m.Seam;
            kinds.Add(string.Join(",", Mine.ParseWeights(seam).Keys.Order()));
            for (var i = 0; i < 6; i++) Dig(g, m);
            Assert.All(m.Cells, c => Assert.Equal(seam, c.Seam));
            var ores = g.Bag.Objects.Where(o => o.Blueprint is "CopperOre" or "Stone").Select(o => o.Blueprint);
            Assert.All(ores, o => Assert.Contains(o, Mine.ParseWeights(seam).Keys));
        }
        Assert.Equal(new[] { "CopperOre,Stone" }, kinds);

        var crystal = new HashSet<string>();
        for (var seed = 1; seed <= 30; seed++)
        {
            var (g, m) = Site(Terrains.Tag("WorldCrystalLand", "Mine"), seed: seed);
            Dig(g, m);
            crystal.Add(string.Join(",", Mine.ParseWeights(m.Seam).Keys.Order()));
        }
        Assert.Equal(new[] { "FrostCrystal", "FrostCrystal,Stone", "Stone" }, crystal.Order());

        var (h, hill) = Site(Terrains.Tag("WorldHills", "Mine"));
        Assert.Equal("石礦", hill.Parent.Name);
        for (var i = 0; i < 8; i++) Dig(h, hill);
        Assert.Subset(new HashSet<string> { "Stone", "Coal" }, Mine.ParseWeights(hill.Seam).Keys.ToHashSet());
        Assert.InRange(h.Existing("Stone") + h.Existing("Coal"), 8, 16);
    }

    [Fact]
    public void 到上限挖不到_照樣花時間與次數()
    {
        var (g, m) = Site("SilverOre:6");
        var full = GameObjectFactory.Create("SilverOre");
        full.GetPart<Stacker>()!.Count = 15;
        g.Bag.Add(full);
        var (turns, left) = (g.TurnsSurvived, m.Left);
        Dig(g, m);
        Assert.Equal("什麼都沒挖到。", g.Log[^1]);
        Assert.Equal((turns + 1, left - 1, 15), (g.TurnsSurvived, m.Left, g.Existing("SilverOre")));
    }

    [Fact]
    public void 每層四次_挖空變碎石地可以走()
    {
        var (g, m) = Site();
        var (total, layers) = (m.Left, m.Layers);
        Assert.Equal(layers * 4, total);
        for (var i = 1; i < total; i++) Dig(g, m);
        Assert.Equal(1, m.Left);
        Assert.Equal(layers - 1, g.Log.Count(l => l.Contains("變淺了")));
        Dig(g, m);
        Assert.Contains("銅礦坑挖空了。", g.Log);
        Assert.Empty(MinesIn(g.Zone));
        for (var x = 41; x <= 43; x++)
            for (var y = 11; y <= 13; y++) Assert.StartsWith("Gravel", Assert.Single(g.Zone.ObjectsAt(x, y)).Blueprint);
        // 一整座的銅礦背著走不動，先放下
        g.Bag.Objects.Clear();
        g.PlayerStep(1, 0);
        Assert.Equal((41, 12), (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 存讀檔後還是同一處_剩餘次數與組成不變()
    {
        var (g, m) = Site();
        for (var i = 0; i < 5; i++) Dig(g, m);
        var back = ConditionTests.Reload(g);
        var again = back.Zone.ObjectsAt(43, 11).Select(o => o.GetPart<Mine>()).OfType<Mine>().Single();
        Assert.Equal(9, again.Cells.Count);
        Assert.All(again.Cells, c => Assert.Equal((m.Site, m.Layers, m.Left, m.Seam, m.Yields), (c.Site, c.Layers, c.Left, c.Seam, c.Yields)));
        Dig(back, again);
        Assert.All(again.Cells, c => Assert.Equal(m.Left - 1, c.Left));
    }

    [Fact]
    public void 拿鎬撞上去不會挖牆_自動走路繞開()
    {
        var (g, m) = Site();
        var (seg, left) = (g.Actions.Segments, m.Left);
        g.PlayerStep(1, 0);
        Assert.Equal((40, 12, seg, left), (g.Player.X, g.Player.Y, g.Actions.Segments, m.Left));
        Assert.Contains("被銅礦坑擋住了。", g.Log);
        for (var i = 0; i < 20 && g.WalkToward(45, 12); i++) { }
        Assert.Equal((45, 12, left), (g.Player.X, g.Player.Y, m.Left));
    }
}
