using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 採集植株（Harvestable、PlantBuilder、GameState.Harvesting）
public class HarvestTests
{
    public HarvestTests() => TestData.Load();

    private const int Day = Calendar.TurnsPerDay;

    // 沒有別的生物、不會餓的一局；時間先往前推幾天，採的那一回合才能往回調
    private static GameState Quiet(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.Creatures.Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
        TestData.NeverThirsty(g);
        g.Actions.VaryEnergy = false;
        g.Actions.Segments = 50L * Day * ActionManager.SegmentsPerTurn;
        g.Wait();
        return g;
    }

    // 在冒險者旁邊放一株，生成時熟不熟由 ripe 決定
    private static (GameObject o, Harvestable h) Beside(GameState g, string blueprint, bool ripe = true)
    {
        var o = Make(blueprint, ripe);
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return (o, o.GetPart<Harvestable>()!);
    }

    private static GameObject Make(string blueprint, bool ripe)
    {
        for (var seed = 0; ; seed++)
            if (GameObjectFactory.Create(blueprint, new Random(seed)) is { } o && o.GetPart<Harvestable>()!.Ripe == ripe) return o;
    }

    private static int Have(GameState g, string blueprint) => g.Bag.Objects.Where(o => o.Blueprint == blueprint).Sum(o => o.Count);

    private static bool Pickable(GameState g, GameObject o) => g.ActionsFor(o).Any(a => a.Command == Harvestable.Harvest);

    [Theory]
    [InlineData("YarrowPlant", "Yarrow", "蓍草")]
    [InlineData("MintPlant", "Mint", "薄荷")]
    [InlineData("AloePlant", "Aloe", "蘆薈")]
    [InlineData("LemongrassPlant", "Lemongrass", "香茅")]
    [InlineData("ReedRootPlant", "ReedRoot", "蘆葦根")]
    [InlineData("BananaTree", "Banana", "香蕉")]
    public void 熟的採得到一到兩個_花一個動作_採完留著變沒熟(string plant, string product, string name)
    {
        var g = Quiet();
        var (o, h) = Beside(g, plant);
        var ripeColor = o.GetPart<Render>()!.Color;
        Assert.Contains(o, g.UsableNearby);
        Assert.Equal(Harvestable.Harvest, g.UseOf(o)!.Command);
        var before = g.Actions.Segments;
        g.Perform(o, Harvestable.Harvest);
        var got = Have(g, product);
        Assert.InRange(got, 1, 2);
        Assert.Contains($"你採下了{name}（{got}）。", g.Log);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments - before);
        Assert.Equal(g.Zone, o.Zone);
        Assert.False(h.Ripe);
        Assert.False(Pickable(g, o));
        Assert.EndsWith("（沒熟）", o.Name);
        Assert.NotEqual(ripeColor, o.GetPart<Render>()!.Color);
    }

    [Fact]
    public void 沒熟的沒有採集_過六十天還是沒熟()
    {
        var g = Quiet();
        var (o, h) = Beside(g, "YarrowPlant", ripe: false);
        Assert.False(Pickable(g, o));
        Assert.DoesNotContain(o, g.UsableNearby);
        Assert.EndsWith("（沒熟）", o.Name);
        Leave(g, 60 * Day);
        Assert.False(h.Ripe);
    }

    [Fact]
    public void 附近有敵人不能採_不花時間()
    {
        var g = Quiet();
        var (o, h) = Beside(g, "MintPlant");
        var foe = GameObjectFactory.Create("Goblin");
        TestData.SetHostile(foe, true);
        var at = (from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 } select (x: g.Player.X + dx, y: g.Player.Y + dy))
            .First(p => p != (g.Player.X, g.Player.Y) && g.Zone.CanEnter(foe, p.x, p.y));
        g.Zone.Add(foe, at.x, at.y);
        var before = g.Actions.Segments;
        g.Perform(o, Harvestable.Harvest);
        Assert.Equal("附近有敵人，不能採集。", g.Log[^1]);
        Assert.Equal(before, g.Actions.Segments);
        Assert.True(h.Ripe);
    }

    // 去隔壁區過 turns 回合再回來，等一回合讓這一區跑起來
    private static void Leave(GameState g, int turns)
    {
        var (wx, wy) = (g.Zone.WX, g.Zone.WY);
        TestData.Travel(g, wx + 1, wy, turns);
        g.GoTo(wx, wy);
        g.Wait();
    }

    [Fact]
    public void 離開再回來_不到三十天沒長_三十天長回來()
    {
        var g = Quiet();
        var (o, h) = Beside(g, "MintPlant");
        g.Perform(o, Harvestable.Harvest);
        Leave(g, 29 * Day);
        Assert.False(h.Ripe);
        Leave(g, Day);
        Assert.True(h.Ripe);
        Assert.Equal("薄荷", o.Name);
        Assert.True(Pickable(g, o));
    }

    [Fact]
    public void 一直待在同一區也會長()
    {
        var g = Quiet();
        var (o, h) = Beside(g, "MintPlant");
        g.Perform(o, Harvestable.Harvest);
        // 當成 29 天前採的：再過一天才長，每天看一次，所以最慢再晚一天
        h.PickedTurn -= 29 * Day;
        for (var i = 0; i < Day - 10; i++) g.Wait();
        Assert.False(h.Ripe);
        for (var i = 0; i < Day + 10; i++) g.Wait();
        Assert.True(h.Ripe);
    }

    // 一年的第幾天（1 月 1 日是第 0 天）
    private static long DayOfYear(GameState g) => g.Now.Ticks / Day % Calendar.DaysPerYear;

    [Theory]
    [InlineData(50, 50)]
    [InlineData(120, 345)]
    [InlineData(200, 265)]
    public void 香蕉採完等到下一次進入產季(int pickedOn, int daysToSeason)
    {
        var g = Quiet();
        g.Actions.Segments += (pickedOn - DayOfYear(g) + Calendar.DaysPerYear) % Calendar.DaysPerYear * Day * ActionManager.SegmentsPerTurn;
        g.Wait();
        Assert.Equal(pickedOn, DayOfYear(g));
        var (o, h) = Beside(g, "BananaTree");
        g.Perform(o, Harvestable.Harvest);
        Leave(g, (daysToSeason - 1) * Day);
        Assert.False(h.Ripe);
        Leave(g, Day);
        Assert.True(h.Ripe);
    }

    [Fact]
    public void 到上限採不到_照樣花時間_算採過()
    {
        var g = Quiet();
        var full = GameObjectFactory.Create("Mint");
        full.GetPart<Stacker>()!.Count = 30;
        g.Bag.Add(full);
        var (o, h) = Beside(g, "MintPlant");
        var before = g.Actions.Segments;
        g.Perform(o, Harvestable.Harvest);
        Assert.Contains("什麼都沒採到。", g.Log);
        Assert.Equal(30, Have(g, "Mint"));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments - before);
        Assert.False(h.Ripe);
        Assert.True(h.PickedTurn >= 0);
    }

    [Fact]
    public void 舊存檔裡的發光菇讀到就略過_其他東西都在()
    {
        var g = Quiet();
        g.Bag.Add(GameObjectFactory.Create("Mint"));
        g.Bag.Add(GameObjectFactory.Create("Aloe"));
        var (plant, _) = Beside(g, "LemongrassPlant");
        var path = Path.Combine(Path.GetTempPath(), $"fe-glow-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            // 借薄荷與香茅的位置，換成那時候的藍圖名
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"Blueprint\":\"Mint\"", "\"Blueprint\":\"GlowMushroom\"").Replace("\"Blueprint\":\"LemongrassPlant\"", "\"Blueprint\":\"GlowMushroomPlant\""));
            var back = SaveGame.Load(path)!;
            Assert.Equal((0, 1), (Have(back, "Mint"), Have(back, "Aloe")));
            Assert.DoesNotContain(back.World.Zones.Values.SelectMany(z => z.AllObjects()), o => o.Blueprint.StartsWith("GlowMushroom"));
            Assert.NotEmpty(back.Zone.ObjectsAt(plant.X, plant.Y));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 存檔讀回來_熟不熟與哪時候採的都在()
    {
        var g = Quiet();
        var (picked, h) = Beside(g, "MintPlant");
        g.Perform(picked, Harvestable.Harvest);
        var (ripe, _) = Beside(g, "YarrowPlant");
        var path = Path.Combine(Path.GetTempPath(), $"fe-harvest-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            GameObject Same(GameObject o) => back.Zone.ObjectsAt(o.X, o.Y).First(b => b.Blueprint == o.Blueprint);
            var p = Same(picked);
            Assert.Equal((false, h.PickedTurn), (p.GetPart<Harvestable>()!.Ripe, p.GetPart<Harvestable>()!.PickedTurn));
            Assert.Equal((picked.Name, picked.GetPart<Render>()!.Color), (p.Name, p.GetPart<Render>()!.Color));
            Assert.True(Pickable(back, Same(ripe)));
            Leave(back, 30 * Day);
            Assert.True(p.GetPart<Harvestable>()!.Ripe);
            Assert.Equal("薄荷", p.Name);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("WorldGrassland", "YarrowPlant", 10, 25, 20)]
    [InlineData("WorldMarsh", "MintPlant", 2, 5, 100)]
    [InlineData("WorldDesert", "AloePlant", 1, 4, 100)]
    [InlineData("WorldJungle", "LemongrassPlant", 2, 5, 100)]
    [InlineData("WorldReedMarsh", "ReedRootPlant", 160, 200, 5)]
    [InlineData("WorldBananaGrove", "BananaTree", 1, 2000, 2)]
    public void 各地形長出該有的植株_熟的比例差不多_不長在路上與別的東西上(string land, string plant, int min, int max, int percent)
    {
        var world = new ZoneManager(11);
        var zones = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where world.TerrainAt(x, y) == land && !world.IsVillage(x, y) select (x, y)).Take(40).Select(p => world.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();
        var all = new List<GameObject>();
        foreach (var z in zones)
        {
            var here = z.AllObjects().Where(o => o.Blueprint == plant).ToList();
            Assert.InRange(here.Count, min, max);
            all.AddRange(here);
            if (plant == "BananaTree") continue;
            Assert.All(here, o =>
            {
                Assert.False(o.GetPart<Physics>()!.Solid || o.GetPart<Physics>()!.Takeable);
                var under = z.ObjectsAt(o.X, o.Y).Where(u => u != o && !u.IsCreature).ToList();
                Assert.All(under, u => Assert.True(u.HasTag("Floor") && !u.HasTag("Road") && !u.GetPart<Physics>()!.Solid, $"{z.Id} 的 {u.Blueprint}"));
                if (plant != "ReedRootPlant") Assert.DoesNotContain(under, u => u.IsWater);
            });
        }
        // 允許四個標準差
        var spread = 4 * Math.Sqrt(percent / 100.0 * (1 - percent / 100.0) / all.Count);
        Assert.InRange(all.Count(o => o.GetPart<Harvestable>()!.Ripe) / (double)all.Count, percent / 100.0 - spread, percent / 100.0 + spread);
        if (plant == "ReedRootPlant") Assert.Contains(all, o => o.Zone!.ObjectsAt(o.X, o.Y).Any(u => u.IsWater));
    }
}
