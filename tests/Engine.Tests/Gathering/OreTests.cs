using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 礦岩：敲的途中掉礦、只有鎬有用、存讀檔、放在哪裡與放多少
public class OreTests
{
    public OreTests() => TestData.Load();

    private const string TooHeavy = "你帶的東西太重，走不動了。";

    private static List<OreRock> RocksIn(Zone z) => z.AllObjects().Select(o => o.GetPart<OreRock>()).OfType<OreRock>().ToList();
    private static int Have(GameState g, string blueprint) => g.Bag.Objects.Where(o => o.Blueprint == blueprint).Sum(o => o.Count);

    // 冒險者在 (40, 12)，礦岩在 (41～43, 11～13) 裡，一定佔著正中間的 (42, 12)
    private static GameState Site(string ore = "CopperOre", string rock = "Shale", bool armed = true, int seed = 5)
    {
        var g = ConditionTests.Field(seed);
        g.Body.Equipped.Clear();
        g.Bag.Objects.Clear();
        if (armed) g.Equip(g.Bag.Add(GameObjectFactory.Create("Pickaxe")), Body.Slots.Single(s => s.Id == "RightHand"));
        foreach (var (x, y) in from x in Enumerable.Range(38, 9) from y in Enumerable.Range(9, 7) select (x, y)) g.Zone.Add(GameObjectFactory.Create("Dirt"), x, y);
        OreBuilder.Put(g.Zone, ore, rock, 41, 11, new Random(seed));
        return g;
    }

    private static OreRock Middle(GameState g) => g.Zone.ObjectsAt(42, 12).Select(o => o.GetPart<OreRock>()).OfType<OreRock>().Single();

    // 站到正中間那一塊的西邊
    private static OreRock Face(GameState g)
    {
        foreach (var o in g.Zone.ObjectsAt(41, 12).Where(o => o.HasPart<OreRock>()).ToList()) g.Zone.Remove(o);
        g.Zone.TryMove(g.Player, 41, 12);
        return Middle(g);
    }

    private static void Break(GameState g, OreRock rock)
    {
        for (var i = 0; i < 200 && !rock.Parent.IsDead; i++) g.PlayerStep(1, 0);
        Assert.True(rock.Parent.IsDead);
    }

    // ---- 挖 ----

    [Fact]
    public void 敲的途中掉礦_打穿前掉完_只掉一次()
    {
        var (total, early, twos) = (0, 0, 0);
        const int runs = 150;
        var g = Site();
        for (var seed = 1; seed <= runs; seed++)
        {
            foreach (var r in RocksIn(g.Zone)) g.Zone.Remove(r.Parent);
            g.Bag.Objects.Clear();
            var from = g.Log.Count;
            OreBuilder.Put(g.Zone, "CopperOre", "Shale", 41, 11, new Random(seed));
            var rock = Face(g);
            var due = rock.Yield;
            Assert.InRange(due, 1, 2);
            while (!rock.Parent.IsDead)
            {
                if (Have(g, "CopperOre") > 0) { early++; break; }
                g.PlayerStep(1, 0);
            }
            if (!rock.Parent.IsDead) Break(g, rock);
            Assert.Equal(due, Have(g, "CopperOre"));
            Assert.Contains(g.Log.Skip(from), l => l.StartsWith("你挖到了銅礦（"));
            Assert.Contains("銅礦岩被打壞了。", g.Log.Skip(from));
            total += due;
            if (due == 2) twos++;
        }
        Assert.InRange(twos / (double)runs, 0.22, 0.45);
        Assert.InRange(total / (double)runs, 1.22, 1.45);
        // 大多數在打穿之前就掉了
        Assert.True(early > runs / 2, $"{early}");
    }

    [Fact]
    public void 一格一格各算各的_打穿露出地面_從中間走得過去()
    {
        var g = Site(seed: Enumerable.Range(1, 200).First(s => RocksIn(Site(seed: s).Zone).Count == 9));
        Assert.Equal(9, RocksIn(g.Zone).Count);
        for (var i = 0; i < 300 && g.Player.X < 44; i++) g.PlayerStep(1, 0);
        Assert.Equal((44, 12), (g.Player.X, g.Player.Y));
        var left = RocksIn(g.Zone);
        Assert.Equal(6, left.Count);
        Assert.All(left, r => Assert.True(r.Parent.Y != 12 && r.Parent.GetStat(Stats.Hitpoints)!.Penalty == 0));
        for (var x = 41; x <= 43; x++) Assert.True(Assert.Single(g.Zone.ObjectsAt(x, 12)).HasTag("Floor"));
    }

    [Fact]
    public void 挖到指定的格子也會敲_太重就停()
    {
        var g = Site();
        Assert.True(g.StartDigTo(46, 12));
        while (g.TickAuto()) { }
        Assert.Equal((46, 12), (g.Player.X, g.Player.Y));
        Assert.True(Have(g, "CopperOre") >= 1);

        var full = Site();
        FillUp(full);
        Assert.True(full.StartDigTo(46, 12));
        for (var i = 0; i < 500 && full.TickAuto(); i++) { }
        Assert.False(full.AutoRunning);
        Assert.Contains("你停下挖掘，因為你帶的東西太重。", full.Log);
        Assert.Contains(TooHeavy, full.Log);
    }

    [Fact]
    public void 敲到一半存檔再讀_接著敲_總數不變()
    {
        var halfway = 0;
        for (var seed = 1; seed <= 12; seed++)
        {
            var g = Site(seed: seed);
            var rock = Face(g);
            var due = rock.Yield;
            for (var i = 0; i < 3 && !rock.Parent.IsDead; i++) g.PlayerStep(1, 0);
            if (rock.Parent.IsDead) continue;
            var (hp, had) = (rock.Parent.Stat(Stats.Hitpoints), Have(g, "CopperOre"));
            if (had > 0 && had < due) halfway++;
            var back = ConditionTests.Reload(g);
            var again = Middle(back);
            Assert.Equal((hp, had, rock.First, rock.Second), (again.Parent.Stat(Stats.Hitpoints), Have(back, "CopperOre"), again.First, again.Second));
            Break(back, again);
            Assert.Equal(due, Have(back, "CopperOre"));
        }
        Assert.True(halfway > 0);
    }

    [Fact]
    public void 用別的東西打掉的那一段_該掉的礦就沒了()
    {
        // 整塊都用別的武器打掉
        var g = Site(armed: false);
        g.Equip(g.Bag.Add(GameObjectFactory.Create("BronzeBattleAxe")), Body.Slots.Single(s => s.Id == "RightHand"));
        var rock = Face(g);
        rock.Parent.GetStat(Stats.AV)!.BaseValue = 0;
        for (var i = 0; i < 500 && !rock.Parent.IsDead; i++) g.AttackObject(rock.Parent);
        Assert.True(rock.Parent.IsDead);
        Assert.Equal(0, Have(g, "CopperOre"));

        // 先打掉一段再用鎬：只剩還沒到的
        foreach (var seed in Enumerable.Range(1, 20))
        {
            var half = Site(seed: seed);
            var some = Face(half);
            Damage.Deal(some.Parent, 100, half.Player);
            var due = new[] { some.First, some.Second }.Count(at => at >= 0 && at < 100);
            Break(half, some);
            Assert.Equal(due, Have(half, "CopperOre"));
        }
    }

    [Fact]
    public void 沒有鎬就只是被擋住_不花時間()
    {
        var g = Site(armed: false);
        Face(g);
        var seg = g.Actions.Segments;
        g.PlayerStep(1, 0);
        Assert.Equal(seg, g.Actions.Segments);
        Assert.Contains("被銅礦岩擋住了。", g.Log);
        Assert.DoesNotContain(g.UsableNearby, o => o.HasPart<OreRock>());
    }

    [Fact]
    public void 帶得再多照樣挖得到()
    {
        var g = Site("SilverOre");
        g.Player.Tags[TestTags.NoWeight] = "1";
        var pile = GameObjectFactory.Create("SilverOre");
        pile.GetPart<Stacker>()!.Count = 1000;
        g.Bag.Add(pile);
        var rock = Face(g);
        var due = rock.Yield;
        Break(g, rock);
        Assert.Equal(1000 + due, Have(g, "SilverOre"));
    }

    private static void FillUp(GameState g)
    {
        var heavy = GameObjectFactory.Create("OakWood");
        heavy.GetPart<Physics>()!.Weight = (int)(g.Player.MaxCarriedWeight - g.Player.CarriedWeight);
        g.Bag.Add(heavy);
        Assert.False(g.Player.IsOverburdened);
    }

    [Fact]
    public void 挖礦與切肉後太重會提醒_不重的不提()
    {
        foreach (var full in new[] { false, true })
        {
            var g = Site("FrostCrystal");
            if (full) FillUp(g);
            var rock = Face(g);
            for (var i = 0; i < 200 && Have(g, "FrostCrystal") == 0; i++) g.PlayerStep(1, 0);
            Assert.Equal(1, Have(g, "FrostCrystal"));
            Assert.Equal(full ? 1 : 0, g.Log.Count(l => l == TooHeavy));

            var at = ConditionTests.Field();
            if (full) FillUp(at);
            var corpse = GameObjectFactory.Create("Corpse");
            corpse.AddPart(new Butcherable { Meat = "WolfMeat", Amount = 2 });
            at.Zone.Add(corpse, 40, 12);
            at.Perform(corpse, Butcherable.Butcher);
            Assert.Equal(full ? 1 : 0, at.Log.Count(l => l == TooHeavy));
        }
    }

    [Theory]
    [InlineData("CopperOre", "銅礦岩", "£")]
    [InlineData("TinOre", "錫礦岩", "£")]
    [InlineData("IronOre", "鐵礦岩", "£")]
    [InlineData("SilverOre", "銀礦岩", "£")]
    [InlineData("Coal", "煤礦岩", "☼")]
    [InlineData("FrostCrystal", "冰晶礦岩", "☼")]
    [InlineData("Stone", "碎石岩", "•")]
    public void 名稱與字照說好的_跟岩石分得開_顏色照那種礦_硬度照所在的岩石(string ore, string name, string glyph)
    {
        foreach (var rock in CaveShapes.Rocks)
        {
            var g = Site(ore, rock);
            var (o, host) = (Middle(g).Parent, GameObjectFactory.Create(rock));
            Assert.Equal(name, o.Name);
            Assert.Equal(glyph, o.GetPart<Render>()!.RenderString);
            Assert.NotEqual(host.GetPart<Render>()!.RenderString, o.GetPart<Render>()!.RenderString);
            Assert.Equal(GameObjectFactory.Create(ore).GetPart<Render>()!.Color, o.GetPart<Render>()!.Color);
            Assert.Equal((host.Stat(Stats.Hitpoints), host.Stat(Stats.AV)), (o.Stat(Stats.Hitpoints), o.Stat(Stats.AV)));
            Assert.True(g.Zone.BlocksSight(42, 12));
            if (ore == "FrostCrystal") Assert.Equal(1, Assert.Single(RocksIn(g.Zone)).Yield);
        }
    }

    // ---- 放在哪 ----

    private static IEnumerable<(int x, int y)> ZonesOf(ZoneManager zm, string land) => from x in Enumerable.Range(0, ZoneManager.WorldWidth)
        from y in Enumerable.Range(0, ZoneManager.WorldHeight) where zm.TerrainAt(x, y) == land && zm.SettlementAt(x, y) == null select (x, y);

    [Fact]
    [Trait("Speed", "Slow")]
    public void 地表_一小叢在三乘三格內_外圍走得過去_不把區切斷()
    {
        var zm = new ZoneManager(11);
        var (rolled, looked, found, sizes) = (0, 0, 0, new List<int>());
        foreach (var land in new[] { "WorldHills", "WorldCanyon", "WorldMountains", "WorldCraters", "WorldCrystalLand" })
        {
            var all = ZonesOf(zm, land).Where(p => zm.Ruins.At(p.x, p.y) == null).ToList();
            looked += all.Count;
            var hits = all.Where(p => OreBuilder.SurfaceKind(zm, p.x, p.y) != null).ToList();
            rolled += hits.Count;
            foreach (var p in hits.Take(12))
            {
                var z = zm.GetZone(p.x, p.y, Zone.SurfaceZ);
                var rocks = RocksIn(z);
                if (rocks.Count == 0) continue;
                found++;
                var ore = Assert.Single(rocks.Select(r => r.Ore).Distinct());
                Assert.Equal(OreBuilder.SurfaceKind(zm, p.x, p.y), ore);
                Assert.True(OreBuilder.OnSurface(land).ContainsKey(ore));
                if (ore == "FrostCrystal") Assert.Single(rocks); else sizes.Add(rocks.Count);
                int x0 = rocks.Min(r => r.Parent.X), x1 = rocks.Max(r => r.Parent.X), y0 = rocks.Min(r => r.Parent.Y), y1 = rocks.Max(r => r.Parent.Y);
                Assert.True(x1 - x0 < 3 && y1 - y0 < 3 && x0 >= 2 && y0 >= 2 && x1 <= Zone.Width - 3 && y1 <= Zone.Height - 3);
                var host = GameObjectFactory.Create(Terrains.Tag(land, "Rock", "Shale"));
                Assert.All(rocks, r => Assert.Equal(host.Stat(Stats.Hitpoints), r.Parent.Stat(Stats.Hitpoints)));
                // 拿掉礦岩前後，走得到的格子只差它們自己
                var (sx, sy) = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height)
                    where z.ObjectsAt(x, y).All(o => o.GetPart<Physics>()?.Solid != true) select (x, y)).First();
                var with = ZoneBuilder.Reachable(z, sx, sy);
                foreach (var r in rocks) z.Remove(r.Parent);
                var without = ZoneBuilder.Reachable(z, sx, sy);
                foreach (var r in rocks) without[r.Parent.X, r.Parent.Y] = with[r.Parent.X, r.Parent.Y];
                for (var x = 0; x < Zone.Width; x++)
                    for (var y = 0; y < Zone.Height; y++) Assert.Equal(without[x, y], with[x, y]);
            }
        }
        Assert.InRange(rolled / (double)looked, 0.19, 0.25);
        Assert.True(found > 30, $"{found}");
        Assert.InRange(sizes.Average(), 4, 6);
        Assert.Equal((1, 9), (sizes.Min(), sizes.Max()));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 沒有礦的地形_地表不放_地底放煤與碎石()
    {
        var zm = new ZoneManager(11);
        foreach (var land in new[] { "WorldGrassland", "WorldDesert", "WorldJungle" })
            foreach (var p in ZonesOf(zm, land).Where((_, i) => i % 97 == 0).Take(8))
            {
                Assert.Empty(RocksIn(zm.GetZone(p.x, p.y, Zone.SurfaceZ)));
                if (zm.RuinLevel(p.x, p.y, Zone.SurfaceZ + 1) != null) continue;
                var below = RocksIn(zm.GetZone(p.x, p.y, Zone.SurfaceZ + 1));
                Assert.NotEmpty(below);
                Assert.Subset(new HashSet<string> { "Stone", "Coal" }, below.Select(r => r.Ore).ToHashSet());
            }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 地底_一條礦脈一小叢_出入口都通_冰晶礦最多一塊_遺跡裡沒有()
    {
        var zm = new ZoneManager(11);
        var (sizes, crystals) = (new List<int>(), 0);
        foreach (var land in new[] { "WorldCanyon", "WorldHills", "WorldMountains", "WorldCrystalLand", "WorldTaiga", "WorldGrassland" })
            foreach (var p in ZonesOf(zm, land).Where((_, i) => i % 41 == 0).Take(12))
            {
                const int z = Zone.SurfaceZ + 1;
                if (zm.RuinLevel(p.x, p.y, z) != null) continue;
                var zone = zm.GetZone(p.x, p.y, z);
                var kinds = RocksIn(zone).GroupBy(r => r.Ore).ToDictionary(g => g.Key, g => g.Count());
                Assert.Subset(OreBuilder.KindsBelow(zm, p.x, p.y, z).ToHashSet(), kinds.Keys.ToHashSet());
                Assert.Subset(OreBuilder.Below(land).Keys.ToHashSet(), kinds.Keys.ToHashSet());
                if (kinds.Remove("FrostCrystal", out var single)) { Assert.Equal(1, single); crystals++; }
                Assert.InRange(kinds.Count, 1, 2);
                sizes.Add(kinds.Values.Max());
                // 每個出入口不用挖就走得到
                var openings = zm.CaveOpenings(p.x, p.y, z);
                var reach = ZoneBuilder.Reachable(zone, openings[0].x, openings[0].y);
                Assert.All(openings, o => Assert.True(reach[o.x, o.y]));
                // 一格只有一塊，岩石換掉了
                Assert.All(RocksIn(zone), r => Assert.Single(zone.ObjectsAt(r.Parent.X, r.Parent.Y), o => o.HasTag("Wall")));
            }
        Assert.True(crystals > 3, $"{crystals}");
        Assert.InRange(sizes.Average(), 36, 54);
        foreach (var ruin in zm.Ruins.All.Take(6)) Assert.Empty(RocksIn(zm.GetZone(ruin.WX, ruin.WY, Zone.SurfaceZ + 1)));
    }

    [Fact]
    public void 據點的洞穴照放_同一個種子一樣()
    {
        string Map(Zone z) => string.Join(' ', RocksIn(z).Select(r => $"{r.Parent.X},{r.Parent.Y},{r.Ore},{r.First},{r.Second}").Order());
        var (a, b) = (new ZoneManager(11), new ZoneManager(11));
        var lair = a.Lairs.All.First();
        var (one, two) = (a.GetZone(lair.WX, lair.WY, Zone.SurfaceZ + 1), b.GetZone(lair.WX, lair.WY, Zone.SurfaceZ + 1));
        Assert.NotEmpty(RocksIn(one));
        Assert.Equal(Map(one), Map(two));
    }
}
