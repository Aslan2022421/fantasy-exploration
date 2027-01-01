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
            Assert.Contains(g.Log.Skip(from), l => l is "銅礦岩被打壞了。" or "頁岩被打壞了。");
            // 掉出來的那一下閃銅礦的字，在那一格
            var finds = g.TakeFinds();
            Assert.NotEmpty(finds);
            Assert.All(finds, f => Assert.Equal(new OreFind(42, 12, "*", DfColor.Brown), f));
            Assert.Empty(g.TakeFinds());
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
        Assert.Contains("被頁岩擋住了。", g.Log);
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
    [InlineData("CopperOre", "銅礦岩")]
    [InlineData("TinOre", "錫礦岩")]
    [InlineData("IronOre", "鐵礦岩")]
    [InlineData("SilverOre", "銀礦岩")]
    [InlineData("Coal", "煤礦岩")]
    [InlineData("FrostCrystal", "冰晶礦岩")]
    public void 沒敲出來前跟岩石一樣_只有冰晶礦看得到顏色_敲出礦才叫礦岩(string ore, string name)
    {
        foreach (var rock in CaveShapes.Rocks)
        {
            var g = Site(ore, rock);
            var (o, host) = (Middle(g).Parent, GameObjectFactory.Create(rock));
            Assert.Equal((host.Blueprint, host.Name, host.Description), (o.Blueprint, o.Name, o.Description));
            var color = ore == "FrostCrystal" ? OreBuilder.ColorOf(ore) : host.GetPart<Render>()!.ShownColor;
            Assert.Equal((host.GetPart<Render>()!.RenderString, color), (o.GetPart<Render>()!.RenderString, o.GetPart<Render>()!.ShownColor));
            if (ore == "FrostCrystal") Assert.NotEqual(host.GetPart<Render>()!.ShownColor, color);
            Assert.Equal(color, Middle(ConditionTests.Reload(g)).Parent.GetPart<Render>()!.ShownColor);
            Assert.Equal((host.Stat(Stats.Hitpoints), host.Stat(Stats.AV)), (o.Stat(Stats.Hitpoints), o.Stat(Stats.AV)));
            Assert.True(g.Zone.BlocksSight(42, 12));
            if (ore == "FrostCrystal") Assert.Equal(1, Assert.Single(RocksIn(g.Zone)).Yield);
            var face = Face(g);
            for (var i = 0; i < 200 && Have(g, ore) == 0; i++)
            {
                Assert.Equal(host.Name, face.Parent.Name);
                g.PlayerStep(1, 0);
            }
            Assert.Equal(name, face.Parent.Name);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 一區的岩石同一個顏色_照產的礦_存讀檔還在()
    {
        var g = new GameState(11);
        var (tinted, plain) = (0, 0);
        foreach (var land in new[] { "WorldCraters", "WorldCanyon", "WorldGrassland" })
            foreach (var p in ZonesOf(g.World, land).Where((_, i) => i % 37 == 0).Take(8))
            {
                const int z = Zone.SurfaceZ + 1;
                if (g.World.RuinLevel(p.x, p.y, z) != null) continue;
                var zone = g.World.GetZone(p.x, p.y, z);
                var rocks = zone.AllObjects().Where(o => o.HasTag(Render.RockTag)).Select(o => o.GetPart<Render>()!.ShownColor).Distinct().ToList();
                if (zone.RockColor is not { } color) { plain++; Assert.All(RocksIn(zone), r => Assert.Equal("FrostCrystal", r.Ore)); continue; }
                tinted++;
                Assert.Equal(color, Assert.Single(rocks));
                Assert.Equal(OreBuilder.ColorOf(Assert.Single(RocksIn(zone).Select(r => r.Ore).Distinct())), color);
            }
        Assert.True(tinted > 5 && plain > 0, $"{tinted}、{plain}");
        var back = ConditionTests.Reload(g);
        Assert.All(g.World.Zones, k => Assert.Equal(k.Value.RockColor, back.World.Zones[k.Key].RockColor));
    }

    [Fact]
    public void 沒有礦的敲穿_偶爾寶石_有時石塊掉在地上_不然留下碎石()
    {
        var g = Site(rock: "Sandstone");
        Face(g);
        var (gems, stones, rubble) = (0, 0, 0);
        const int runs = 1200;
        for (var i = 0; i < runs; i++)
        {
            g.Bag.Objects.Clear();
            foreach (var o in g.Zone.ObjectsAt(42, 12).ToList()) g.Zone.Remove(o);
            g.Zone.TryMove(g.Player, 41, 12);
            g.Zone.Add(GameObjectFactory.Create("CaveFloor"), 42, 12);
            var rock = GameObjectFactory.Create("Sandstone");
            rock.GetStat(Stats.Hitpoints)!.BaseValue = 1;
            g.Zone.Add(rock, 42, 12);
            while (!rock.IsDead) g.PlayerStep(1, 0);
            var left = g.Zone.ObjectsAt(42, 12).Select(o => o.Blueprint).ToList();
            var finds = g.TakeFinds();
            if (finds.Count > 0) { gems++; Assert.Equal("°", Assert.Single(finds).Glyph); Assert.Single(g.Bag.Objects); }
            else if (left.Contains("Stone")) { stones++; Assert.Empty(g.Bag.Objects); }
            else { rubble++; Assert.Equal(new[] { "Rubble" }, left); }
        }
        Assert.InRange(gems, 1, 16);
        Assert.InRange(stones / (double)runs, 0.20, 0.30);
        Assert.Equal(runs, gems + stones + rubble);
    }

    // ---- 放在哪 ----

    private static IEnumerable<(int x, int y)> ZonesOf(ZoneManager zm, string land) => from x in Enumerable.Range(0, ZoneManager.WorldWidth)
        from y in Enumerable.Range(0, ZoneManager.WorldHeight) where zm.TerrainAt(x, y) == land && zm.SettlementAt(x, y) == null select (x, y);

    [Fact]
    [Trait("Speed", "Slow")]
    public void 地表_抽到的區只有一種礦_整片同色_岩石照機會有礦()
    {
        var zm = new ZoneManager(11);
        var (rolled, looked, found, sizes) = (0, 0, 0, new List<double>());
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
                if (ore == "FrostCrystal") Assert.Single(rocks);
                Assert.Equal(ore == "FrostCrystal" ? null : OreBuilder.ColorOf(ore), z.RockColor);
                var host = GameObjectFactory.Create(Terrains.Tag(land, "Rock", "Shale"));
                Assert.All(rocks, r => Assert.Equal(host.Stat(Stats.Hitpoints), r.Parent.Stat(Stats.Hitpoints)));
                // 拿掉礦岩前後，走得到的格子只差它們自己
                var (sx, sy) = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height)
                    where z.ObjectsAt(x, y).All(o => o.GetPart<Physics>()?.Solid != true) select (x, y)).First();
                var with = ZoneBuilder.Reachable(z, sx, sy);
                // 路與水都沒有讓岩石壓到，樓梯走得到
                Assert.All(rocks, r => Assert.DoesNotContain(z.ObjectsAt(r.Parent.X, r.Parent.Y), o => o.HasTag("Road") || o.HasTag("Stairs")));
                Assert.Contains(with.Cast<bool>(), b => b);
                if (land == "WorldCrystalLand") continue;
                var share = rocks.Count / (double)z.AllObjects().Count(o => o.HasTag(Render.RockTag));
                sizes.Add(share * OreBuilder.OneIn(ore));
            }
        }
        // 22% 的區，再扣掉抽到沒有礦的
        Assert.InRange(rolled / (double)looked, 0.08, 0.18);
        Assert.True(found > 30, $"{found}");
        Assert.InRange(sizes.Average(), 0.9, 2);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 沒有礦的地形_地表不放_地底多半沒有_有的是煤()
    {
        var zm = new ZoneManager(11);
        var (veins, looked) = (0, 0);
        foreach (var land in new[] { "WorldGrassland", "WorldDesert", "WorldJungle" })
            foreach (var p in ZonesOf(zm, land).Where((_, i) => i % 53 == 0).Take(20))
            {
                if (looked < 8) Assert.Empty(RocksIn(zm.GetZone(p.x, p.y, Zone.SurfaceZ)));
                if (zm.RuinLevel(p.x, p.y, Zone.SurfaceZ + 1) != null) continue;
                var below = RocksIn(zm.GetZone(p.x, p.y, Zone.SurfaceZ + 1));
                Assert.All(below, r => Assert.Equal("Coal", r.Ore));
                looked++;
                if (zm.GetZone(p.x, p.y, Zone.SurfaceZ + 1).RockColor != null) veins++;
            }
        Assert.InRange(veins / (double)looked, 0.05, 0.4);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 地底_一區一種_機會照礦種_出入口都通_冰晶礦只有一塊_遺跡裡沒有()
    {
        var zm = new ZoneManager(11);
        var (rates, crystals) = (new Dictionary<string, List<double>>(), 0);
        foreach (var land in new[] { "WorldCanyon", "WorldHills", "WorldMountains", "WorldCrystalLand", "WorldTaiga", "WorldGrassland" })
            foreach (var p in ZonesOf(zm, land).Where((_, i) => i % 41 == 0).Take(12))
            {
                const int z = Zone.SurfaceZ + 1;
                if (zm.RuinLevel(p.x, p.y, z) != null) continue;
                var zone = zm.GetZone(p.x, p.y, z);
                var kinds = RocksIn(zone).GroupBy(r => r.Ore).ToDictionary(g => g.Key, g => g.Count());
                Assert.Equal(OreBuilder.KindBelow(zm, p.x, p.y, z), kinds.Keys.SingleOrDefault());
                Assert.Subset(OreBuilder.Below(land).Keys.ToHashSet(), kinds.Keys.ToHashSet());
                if (kinds.Remove("FrostCrystal", out var single))
                {
                    // 只有那一塊有顏色，而且貼著空地，看得到；別的岩石維持原色
                    Assert.Equal(1, single);
                    crystals++;
                    var gem = RocksIn(zone).Single().Parent;
                    Assert.Null(zone.RockColor);
                    Assert.Contains(GameState.Neighbors(gem.X, gem.Y), n => !zone.ObjectsAt(n.x, n.y).Any(o => o.HasTag("Wall")));
                    Assert.Equal(gem, Assert.Single(zone.AllObjects(), o => o.HasTag(Render.RockTag) && o.GetPart<Render>()!.ShownColor == OreBuilder.ColorOf("FrostCrystal")));
                }
                foreach (var (ore, count) in kinds)
                {
                    if (!rates.TryGetValue(ore, out var seen)) rates[ore] = seen = new();
                    seen.Add(count / (double)zone.AllObjects().Count(o => o.HasTag(Render.RockTag)));
                }
                // 每個出入口不用挖就走得到
                var openings = zm.CaveOpenings(p.x, p.y, z);
                var reach = ZoneBuilder.Reachable(zone, openings[0].x, openings[0].y);
                Assert.All(openings, o => Assert.True(reach[o.x, o.y]));
                // 一格只有一塊，岩石換掉了
                Assert.All(RocksIn(zone), r => Assert.Single(zone.ObjectsAt(r.Parent.X, r.Parent.Y), o => o.HasTag("Wall")));
            }
        Assert.True(crystals > 3, $"{crystals}");
        foreach (var ore in new[] { "CopperOre", "IronOre", "Coal" }) Assert.InRange(rates[ore].Average(), 0.30, 0.37);
        Assert.InRange(rates["SilverOre"].Average(), 0.08, 0.12);
        foreach (var ruin in zm.Ruins.All.Take(6)) Assert.Empty(RocksIn(zm.GetZone(ruin.WX, ruin.WY, Zone.SurfaceZ + 1)));
    }

    [Fact]
    public void 據點的洞穴照放_同一個種子一樣()
    {
        string Map(Zone z) => string.Join(' ', RocksIn(z).Select(r => $"{r.Parent.X},{r.Parent.Y},{r.Ore},{r.First},{r.Second}").Order());
        var (a, b) = (new ZoneManager(11), new ZoneManager(11));
        var lair = a.Lairs.All.First(l => OreBuilder.KindBelow(a, l.WX, l.WY, Zone.SurfaceZ + 1) is not null);
        var (one, two) = (a.GetZone(lair.WX, lair.WY, Zone.SurfaceZ + 1), b.GetZone(lair.WX, lair.WY, Zone.SurfaceZ + 1));
        Assert.NotEmpty(RocksIn(one));
        Assert.Equal(Map(one), Map(two));
    }
}
