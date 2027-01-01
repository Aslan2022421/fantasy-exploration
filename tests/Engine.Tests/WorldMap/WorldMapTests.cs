using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// D13-1～D13-4 放大世界、世界地圖、迷路、地下多層；D3-1 光線層
public class WorldMapTests
{
    public WorldMapTests() => TestData.Load();

    private static GameState OnMap(int seed)
    {
        var g = new GameState(seed) { CanGetLost = false };
        TestData.NeverTired(g);
        Assert.True(g.EnterWorldMap());
        return g;
    }

    // 從 (x, y) 不穿過擋路的東西走得到的格子
    private static HashSet<(int x, int y)> Reach(Zone z, int x, int y)
    {
        var seen = new HashSet<(int x, int y)> { (x, y) };
        var queue = new Queue<(int x, int y)>(seen);
        while (queue.TryDequeue(out var at))
            for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                {
                    var n = (x: at.x + dx, y: at.y + dy);
                    if (!Zone.Inside(n.x, n.y) || z.ObjectsAt(n.x, n.y).Any(o => o.GetPart<Physics>()?.Solid == true) || !seen.Add(n)) continue;
                    queue.Enqueue(n);
                }
        return seen;
    }

    // ---- 世界 ----

    [Fact]
    public void 世界是240乘75區_村莊約28個_各在一格的正中央()
    {
        Assert.Equal((240, 75, 49), (ZoneManager.WorldWidth, ZoneManager.WorldHeight, ZoneManager.MaxZ));
        for (var seed = 0; seed < 60; seed++)
        {
            var zm = new ZoneManager(seed);
            Assert.InRange(zm.Villages.Count - 1, 22, 34);
            Assert.All(zm.Villages, v => Assert.Equal((1, 1), (v.x % 3, v.y % 3)));
            Assert.Equal(zm.Villages.Count, zm.Villages.Distinct().Count());
            Assert.Equal(zm.Villages, new ZoneManager(seed).Villages);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 地表約百分之五的區有樓梯_村莊的洞口在村外()
    {
        var zm = new ZoneManager(4);
        var all = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where zm.TerrainAt(x, y) != TerrainFeatures.DeepSea && zm.Lairs.At(x, y) == null && zm.Ruins.At(x, y) == null && !zm.IsVillageCave(x, y) select (x, y)).ToList();
        Assert.InRange(all.Count(p => zm.HasStairsDown(p.x, p.y, Zone.SurfaceZ)) / (double)all.Count, 0.04, 0.06);
        Assert.All(zm.Villages, v => Assert.False(zm.HasStairsDown(v.x, v.y, Zone.SurfaceZ)));
        // 九區都蓋滿的大聚落沒有郊外，也就沒有洞口（R21）
        Assert.All(zm.Villages.Where(v => zm.SettlementAt(v.x, v.y)!.Zones.Count < 9), v => Assert.True(zm.HasStairsDown(zm.VillageCave(v.x, v.y)!.Value.x, zm.VillageCave(v.x, v.y)!.Value.y, Zone.SurfaceZ)));
        var without = all.First(p => !zm.HasStairsDown(p.x, p.y, Zone.SurfaceZ));
        Assert.DoesNotContain(zm.GetZone(without.x, without.y, Zone.SurfaceZ).AllObjects(), o => o.HasTag("Stairs"));
    }

    // ---- 地下 ----

    [Fact]
    public void 迷宮整座連通_兩邊的出口對得上()
    {
        const int w = 20, h = 12, d = 9;
        var maze = new CaveMaze(w, h, d, 5);
        var seen = new HashSet<(int x, int y, int z)> { (0, 0, 0) };
        var queue = new Queue<(int x, int y, int z)>(seen);
        while (queue.TryDequeue(out var c))
        {
            var e = maze.At(c.x, c.y, c.z);
            foreach (var (go, back, n) in new[]
                     {
                         (CaveMaze.Exits.North, CaveMaze.Exits.South, (c.x, c.y - 1, c.z)), (CaveMaze.Exits.South, CaveMaze.Exits.North, (c.x, c.y + 1, c.z)),
                         (CaveMaze.Exits.East, CaveMaze.Exits.West, (c.x + 1, c.y, c.z)), (CaveMaze.Exits.West, CaveMaze.Exits.East, (c.x - 1, c.y, c.z)),
                         (CaveMaze.Exits.Up, CaveMaze.Exits.Down, (c.x, c.y, c.z - 1)), (CaveMaze.Exits.Down, CaveMaze.Exits.Up, (c.x, c.y, c.z + 1)),
                     })
            {
                if (!e.HasFlag(go)) continue;
                Assert.True(maze.At(n.Item1, n.Item2, n.Item3).HasFlag(back));
                if (seen.Add(n)) queue.Enqueue(n);
            }
        }
        Assert.Equal(w * h * d, seen.Count);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [Trait("Speed", "Slow")]
    public void 每一區的樓梯與洞口互相走得到_跟隔壁與上下對得上(int seed)
    {
        var zm = new ZoneManager(seed);
        var rng = new Random(seed);
        for (var i = 0; i < 25; i++)
        {
            int wx = rng.Next(1, ZoneManager.WorldWidth - 1), wy = rng.Next(1, ZoneManager.WorldHeight - 1), z = rng.Next(11, ZoneManager.MaxZ + 1);
            var zone = zm.GetZone(wx, wy, z);
            var openings = zm.CaveOpenings(wx, wy, z);
            var reach = Reach(zone, openings[0].x, openings[0].y);
            Assert.All(openings, o => Assert.Contains(o, reach));
            Assert.Equal(zm.HasStairsDown(wx, wy, z), zone.AllObjects().Any(o => o.HasPart<StairsDown>()));
            Assert.Equal(zm.HasStairsDown(wx, wy, z - 1), zone.AllObjects().Any(o => o.HasPart<StairsUp>()));
            // 地圖邊緣只有洞口是開的，而且隔壁區同一個位置也開著
            for (var y = 0; y < Zone.Height; y++)
                foreach (var (x, side) in new[] { (0, -1), (Zone.Width - 1, 1) })
                {
                    var open = zone.ObjectsAt(x, y).All(o => o.GetPart<Physics>()?.Solid != true);
                    Assert.Equal(openings.Contains((x, y)), open);
                    if (open) Assert.All(zm.GetZone(wx + side, wy, z).ObjectsAt(Zone.Width - 1 - x, y), o => Assert.NotEqual("Rock", o.Blueprint));
                }
        }
    }

    [Fact]
    public void 從開局的村莊一路走得到第49層()
    {
        var zm = new ZoneManager(7);
        var seen = new HashSet<(int x, int y, int z)>();
        var queue = new Queue<(int x, int y, int z)>();
        queue.Enqueue((zm.Villages[0].x, zm.Villages[0].y, 11));
        while (queue.TryDequeue(out var c) && c.z < ZoneManager.MaxZ)
        {
            var e = zm.CaveExits(c.x, c.y, c.z);
            void Go(CaveMaze.Exits way, int dx, int dy, int dz) { if (e.HasFlag(way) && seen.Add((c.x + dx, c.y + dy, c.z + dz))) queue.Enqueue((c.x + dx, c.y + dy, c.z + dz)); }
            Go(CaveMaze.Exits.North, 0, -1, 0); Go(CaveMaze.Exits.South, 0, 1, 0); Go(CaveMaze.Exits.West, -1, 0, 0);
            Go(CaveMaze.Exits.East, 1, 0, 0); Go(CaveMaze.Exits.Up, 0, 0, -1); Go(CaveMaze.Exits.Down, 0, 0, 1);
        }
        Assert.Contains(seen, c => c.z == ZoneManager.MaxZ);
    }

    [Fact]
    public void 地下可以走過洞口到隔壁區()
    {
        var g = new GameState(5);
        var (wx, wy, z) = (from y in Enumerable.Range(20, 30) from x in Enumerable.Range(20, 60)
            where g.World.CaveExits(x, y, 12).HasFlag(CaveMaze.Exits.East) select (x, y, 12)).First();
        var here = g.World.GetZone(wx, wy, z);
        var next = g.World.GetZone(wx + 1, wy, z);
        foreach (var zone in new[] { here, next })
            foreach (var o in zone.AllObjects().Where(o => o.IsCreature).ToList()) zone.Remove(o);
        var mouth = g.World.CaveOpenings(wx, wy, z).Single(p => p.x == Zone.Width - 1);
        g.Zone.Remove(g.Player);
        here.Add(g.Player, mouth.x, mouth.y);
        typeof(GameState).GetProperty("Zone")!.SetValue(g, here);
        g.PlayerStep(1, 0);
        Assert.Same(next, g.Zone);
        Assert.Equal((0, mouth.y), (g.Player.X, g.Player.Y));
        Assert.Equal($"{g.World.PlaceName(next.WX, next.WY)}，地下第2層", next.Location);
    }

    // ---- 世界地圖 ----

    [Fact]
    public void 上去再下來_沒動過回原來那一格_動過到正中央那一區()
    {
        var g = new GameState(5) { CanGetLost = false };
        var (home, x, y) = (g.Zone, g.Player.X, g.Player.Y);
        Assert.True(g.EnterWorldMap());
        var (mx, my) = (home.WX / 3, home.WY / 3);
        Assert.Equal((mx, my), (g.Player.X, g.Player.Y));
        Assert.Equal("世界地圖", g.Zone.Location);
        Assert.False(g.EnterWorldMap());
        Assert.True(g.LeaveWorldMap());
        Assert.Same(home, g.Zone);
        Assert.Equal((x, y), (g.Player.X, g.Player.Y));

        Assert.True(g.EnterWorldMap());
        g.PlayerStep(1, 0);
        Assert.Equal((mx + 1, my), (g.Player.X, g.Player.Y));
        Assert.True(g.LeaveWorldMap());
        Assert.Equal((home.WX + 3, home.WY, Zone.SurfaceZ), (g.Zone.WX, g.Zone.WY, g.Zone.Z));
        // 走出去再走回來，回到村莊那一區
        Assert.True(g.EnterWorldMap());
        g.PlayerStep(-1, 0);
        Assert.True(g.LeaveWorldMap());
        Assert.Same(home, g.Zone);
    }

    [Theory]
    [InlineData(100, 300)]
    [InlineData(200, 150)]
    [InlineData(50, 600)]
    public void 走一格花的回合照迅捷(int quickness, int turns)
    {
        var g = OnMap(5);
        g.Player.GetStat(Stats.Speed)!.BaseValue = quickness;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 10;
        g.PlayerStep(0, 1);
        Assert.Equal(turns, g.TurnsSurvived);
        Assert.Equal(16, g.Player.Stat(Stats.Hitpoints));
    }

    [Fact]
    public void 深海與世界盡頭走不過去_在地圖上不能丟東西射箭與自動走()
    {
        var g = OnMap(5);
        // 一直往北走，走到岸邊為止
        for (var i = 0; i < 25; i++) g.PlayerStep(0, -1);
        Assert.Equal(TerrainFeatures.DeepSea, g.World.TerrainAt(g.Player.X * 3, g.Player.Y * 3 - 3));
        var before = g.TurnsSurvived;
        g.PlayerStep(0, -1);
        Assert.Equal("那裡是深海，走不過去。", g.Log[^1]);
        var at = (g.Player.X, g.Player.Y);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, at.X, 0);
        g.PlayerStep(0, -1);
        Assert.Equal("不能往那裡走。", g.Log[^1]);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, at.X, at.Y);
        Assert.Equal(before, g.TurnsSurvived);
        var count = g.Bag.Objects.Count;
        g.Drop(g.Bag.Objects[0]);
        Assert.Equal(count, g.Bag.Objects.Count);
        Assert.NotNull(g.CannotFire());
        Assert.False(g.WalkToward(50, 5));
        Assert.False(g.StartWalkTo(50, 5));
        Assert.False(g.StartWalkEdge(1, 0));
        Assert.False(g.StartExplore());
        Assert.NotNull(g.CannotThrow());
        Assert.Equal(before, g.TurnsSurvived);
    }

    [Fact]
    public void 地圖上看得出去過的村莊_聽說的村莊_任務()
    {
        var g = new GameState(5) { CanGetLost = false };
        g.HearOfVillage();
        var heard = g.KnownVillages.Single().Split('.').Select(int.Parse).ToArray();
        Assert.True(g.EnterWorldMap());
        Render At(int x, int y) => g.Zone.ObjectsAt(x, y).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!;
        var home = g.World.Villages[0];
        var here = At(home.x / 3, home.y / 3);
        Assert.Equal(("=", DfColor.Yellow, g.VillageName(home.x, home.y)), (here.RenderString, here.Color, here.DisplayName));
        var h = At(heard[0] / 3, heard[1] / 3);
        Assert.Equal(("=", DfColor.Brown), (h.RenderString, h.Color));
        // 沒聽過的村莊看起來就是那裡的地形
        var hidden = g.World.Villages.First(v => !g.KnowsVillage(v.x, v.y));
        Assert.NotEqual("=", At(hidden.x / 3, hidden.y / 3).RenderString);
        Assert.StartsWith(GameObjectFactory.NameOf(g.World.TerrainAt(hidden.x, hidden.y)), At(hidden.x / 3, hidden.y / 3).DisplayName);
        g.Quests.Add(new Quest { Id = 1, GiverZone = ZoneManager.MakeId(home.x, home.y, 10), Kind = QuestKind.Fetch, Target = ZoneManager.MakeId(home.x, home.y, 11), Need = 1 });
        g.RefreshWorldMap();
        Assert.Equal("!", here.RenderString);
    }

    [Fact]
    public void 路過村莊約一成機率發現_不去就記住位置_去了就到那一區()
    {
        var g = OnMap(5);
        var v = g.World.Villages[1];
        var (mx, my) = (v.x / 3, v.y / 3);
        var side = mx > 0 ? -1 : 1;
        int found = 0, passes = 0;
        for (; passes < 600; passes++)
        {
            g.Zone.Remove(g.Player);
            g.Zone.Add(g.Player, mx + side, my);
            g.PlayerStep(-side, 0);
            if (g.Discovery == null) continue;
            found++;
            g.AnswerDiscovery(false);
            Assert.True(g.OnWorldMap);
            // 記住了、還沒去過，地圖上是暗黃的 =；經驗要真的走到才有
            Assert.True(g.KnowsVillage(v.x, v.y) && !g.VisitedVillage(v.x, v.y));
            var mark = g.Zone.ObjectsAt(mx, my).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!;
            Assert.Equal(("=", DfColor.Brown, 0), (mark.RenderString, mark.Color, g.Xp));
            // 忘掉再試，才量得出機率
            g.KnownVillages.Clear();
        }
        Assert.InRange(found / 600.0, 0.06, 0.14);
        while (g.Discovery == null)
        {
            g.Zone.Remove(g.Player);
            g.Zone.Add(g.Player, mx + side, my);
            g.PlayerStep(-side, 0);
        }
        g.AnswerDiscovery(true);
        Assert.Equal((v.x, v.y), (g.Zone.WX, g.Zone.WY));
        Assert.Equal(GameState.VillageXp * g.Zone.Tier, g.Xp);
        Assert.True(g.KnowsVillage(v.x, v.y));
    }

    // ---- 迷路 ----

    // 測試用的機率（%）；遊戲裡是 1，走到迷路要很久
    private const int TestLostPercent = 12;

    private static void EasyToLose(GameState g)
    {
        foreach (var o in g.World.WorldMap.AllObjects())
            if (o.GetPart<TerrainTravel>() is { LostPercent: > 0 } t) t.LostPercent = TestLostPercent;
    }

    [Fact]
    public void 每種地形迷路的機率都是一_深海不會()
    {
        Assert.Equal(1, new TerrainTravel().LostPercent);
        var g = new GameState(5);
        foreach (var o in g.World.WorldMap.AllObjects().Where(o => o.HasPart<TerrainTravel>()))
            Assert.True(o.GetPart<TerrainTravel>()!.LostPercent == (TerrainFeatures.IsSea(o.Blueprint) && o.GetPart<TerrainTravel>()!.LostPercent == 0 ? 0 : 1), o.Blueprint);
    }

    // 走到迷路為止
    private static GameState GetLost(int seed)
    {
        var g = new GameState(seed);
        EasyToLose(g);
        TestData.NeverTired(g);
        Assert.True(g.EnterWorldMap());
        for (var i = 0; i < 500 && !g.IsLost; i++) g.PlayerStep(i % 2 == 0 ? 1 : -1, 0);
        Assert.True(g.IsLost);
        return g;
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 每離開一格照地形的機率迷路_掉到那一格的某一區()
    {
        int steps = 0, lost = 0;
        for (var seed = 0; seed < 40; seed++)
        {
            var g = new GameState(seed);
            EasyToLose(g);
            TestData.NeverTired(g);
            Assert.True(g.EnterWorldMap());
            for (var i = 0; i < 30 && !g.IsLost; i++)
            {
                var from = (g.Player.X, g.Player.Y);
                g.PlayerStep(1, 0);
                steps++;
                if (!g.IsLost) continue;
                lost++;
                Assert.Equal(from, (g.Zone.WX / 3, g.Zone.WY / 3));
                Assert.False(g.EnterWorldMap());
                Assert.Contains(g.Player.Effects, e => e.Name == "迷路");
            }
        }
        Assert.InRange(lost / (double)steps, 0.07, 0.17);
    }

    [Fact]
    public void 走回迷路前去過的區就認得路()
    {
        var g = GetLost(3);
        var home = g.World.Villages[0];
        // 迷路之後才走過的區不算
        var here = g.Zone;
        for (var i = 0; i < 3; i++) g.GoTo(here.WX, here.WY);
        Assert.True(g.IsLost);
        g.GoTo(home.x, home.y);
        Assert.False(g.IsLost);
        Assert.Contains("你認得這裡，不再迷路了！", g.Log);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 每走進一個新的地表區約兩成弄清楚方向_地下不會()
    {
        var zones = 0;
        const int runs = 60;
        for (var seed = 0; seed < runs; seed++)
        {
            var g = GetLost(seed);
            // 深海沒有落腳的地方
            var land = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
                where g.World.CanReach(x, y) && !g.VisitedZone(x, y) && g.World.SettlementAt(x, y) == null select (x, y)).Take(60).ToList();
            for (var i = 0; g.IsLost; i++) { g.GoTo(land[i].x, land[i].y); zones++; }
        }
        // 平均要走 5 區
        Assert.InRange(zones / (double)runs, 3.4, 6.8);
        var under = GetLost(1);
        var move = typeof(GameState).GetMethod("MoveTo", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        for (var x = 30; x < 70; x++)
        {
            var zone = under.World.GetZone(x, 50, 11);
            var at = under.World.CaveOpenings(x, 50, 11)[0];
            move.Invoke(under, new object[] { zone, at.x, at.y });
        }
        Assert.True(under.IsLost);
    }

    [Fact]
    public void 走進沒去過的聚落就不迷路_從聚落出發不會在聚落裡迷路()
    {
        var g = GetLost(3);
        var town = g.World.Villages.First(v => !g.VisitedZone(v.x, v.y));
        g.GoTo(town.x, town.y);
        Assert.False(g.IsLost);
        Assert.Contains($"這裡是{g.VillageName(town.x, town.y)}，你不再迷路了！", g.Log);

        for (var seed = 0; seed < 15; seed++) Assert.Null(GetLost(seed) is var lost ? lost.World.SettlementAt(lost.Zone.WX, lost.Zone.WY) : null);
    }

    [Fact]
    public void 跟人問路就不迷路()
    {
        var g = GetLost(4);
        g.AskWhereIAm();
        Assert.False(g.IsLost);
    }

    [Fact]
    public void 在世界地圖上與迷路時存檔都讀得回來()
    {
        var path = Path.Combine(Path.GetTempPath(), $"fe-map-{Guid.NewGuid():N}.json");
        try
        {
            var g = OnMap(5);
            var before = g.MapReturn;
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.True(back.OnWorldMap);
            Assert.Equal(before, back.MapReturn);
            Assert.True(back.LeaveWorldMap());
            Assert.Equal(g.World.Villages[0], (back.Zone.WX, back.Zone.WY));

            var lost = GetLost(3);
            SaveGame.Save(lost, path);
            Assert.True(SaveGame.Load(path)!.IsLost);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 存檔只寫跟藍圖不同的_讀回來每樣東西都一樣()
    {
        static string Dump(GameObject o) => $"{o.Blueprint}@{o.X},{o.Y}|" +
            string.Join(";", o.Statistics.Values.OrderBy(s => s.Name).Select(s => $"{s.Name}={s.BaseValue},{s.Bonus},{s.Penalty},{s.Min},{s.Max}")) + "|" +
            string.Join(";", o.Tags.OrderBy(t => t.Key).Select(t => t.Key + "=" + t.Value)) + "|" +
            string.Join(";", o.Parts.Select(p => p.GetType().Name + ":" + string.Join(",", GameObjectFactory.SavedProperties(p.GetType()).Select(q => q.GetValue(p))))) + "|" +
            string.Join("/", (o.GetPart<Inventory>()?.Objects ?? new()).Select(Dump)) + "|" +
            string.Join("/", (o.GetPart<Body>()?.Equipped.AsEnumerable() ?? []).Select(kv => kv.Key + Dump(kv.Value)));

        var g = new GameState(12);
        var v = g.World.Villages[0];
        g.World.GetZone(v.x, v.y, 11);
        g.World.GetZone(v.x + 1, v.y, 10);
        for (var i = 0; i < 20; i++) g.Wait();
        // 改回跟型別預設一樣、但跟藍圖不一樣的值也要存得到
        var villager = g.Zone.AllObjects().First(o => o.Blueprint == "Villager");
        villager.GetPart<Brain>()!.Calm = false;
        villager.GetPart<Brain>()!.Faction = "";
        villager.Tags.Remove("Humanoid");
        var path = Path.Combine(Path.GetTempPath(), $"fe-compact-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            foreach (var (id, zone) in g.World.Zones)
                Assert.Equal(zone.AllObjects().Select(Dump), back.World.Zones[id].AllObjects().Select(Dump));
            Assert.InRange(new FileInfo(path).Length / g.World.Zones.Count, 0, 260_000);
        }
        finally { File.Delete(path); }
    }

    // ---- 光線 ----

    private static (Zone Zone, GameObject Lamp) Dark(int radius)
    {
        var z = new Zone();
        var lamp = new GameObject { Blueprint = "test" };
        lamp.AddPart(new LightSource { Radius = radius });
        z.Add(lamp, 20, 12);
        return (z, lamp);
    }

    [Fact]
    public void 光源照亮半徑內的圓_牆會擋_沒點著不亮()
    {
        var (z, lamp) = Dark(4);
        z.Add(GameObjectFactory.Create("Rock"), 22, 12);
        var map = Lighting.Compute(z, null);
        Assert.Equal((LightLevel.Light, LightLevel.Light, LightLevel.None), (map[20, 12], map[16, 12], map[15, 12]));
        Assert.Equal((LightLevel.Light, LightLevel.None), (map[22, 12], map[23, 12]));
        Assert.Equal(LightLevel.None, map[17, 9]);
        lamp.GetPart<LightSource>()!.Lit = false;
        Assert.Equal(LightLevel.None, Lighting.Compute(z, null)[20, 12]);
    }

    [Fact]
    public void 身上裝備的也照_背包裡的不照_夜視只有自己算數()
    {
        var z = new Zone();
        var me = GameObjectFactory.Create("Adventurer");
        z.Add(me, 10, 10);
        var lamp = GameObjectFactory.Create("Club");
        var light = lamp.AddPart(new LightSource { Radius = 3 });
        me.GetPart<Inventory>()!.Objects.Add(lamp);
        Assert.Equal(LightLevel.None, Lighting.Compute(z, me)[10, 10]);
        me.GetPart<Body>()!.Equipped["LeftHand"] = lamp;
        Assert.Equal(LightLevel.Light, Lighting.Compute(z, me)[12, 10]);
        light.Darkvision = true;
        Assert.Equal(LightLevel.Darkvision, Lighting.Compute(z, me)[12, 10]);
        Assert.Equal(LightLevel.None, Lighting.Compute(z, null)[12, 10]);
        Assert.Equal(LightLevel.Light, Lighting.Compute(z, null, LightLevel.Light)[70, 20]);
    }

    [Fact]
    public void 打開光線之後_夜裡月光外的暗處看不到_遠處有燈的看得到()
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>() || o.HasPart<LightSource>())).ToList()) g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 40, 12);
        Array.Clear(g.Zone.Seen);
        var lamp = new GameObject { Blueprint = "test" };
        lamp.AddPart(new LightSource { Radius = 2 });
        g.Zone.Add(lamp, 60, 12);
        g.Actions.Segments = 700 * ActionManager.SegmentsPerTurn; // 晚上
        g.Wait();
        Assert.True(g.Visible[40, 12]);
        Assert.True(g.Visible[40 + Lighting.MoonRadius, 12]);
        Assert.False(g.Visible[41 + Lighting.MoonRadius, 12]);
        Assert.False(g.Seen[41 + Lighting.MoonRadius, 12]);
        // 遠處有光的地方看得到
        Assert.True(g.Visible[60, 12]);
        Assert.True(g.Seen[60, 12]);
        g.Actions.Segments = 0;
        g.Wait();
        Assert.True(g.Visible[41 + Lighting.MoonRadius, 12]);
    }
}
