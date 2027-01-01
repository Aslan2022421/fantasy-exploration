using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 遺跡房間裡的東西（RuinFurnisher、Monument、WallTrap）：史事、鎖與鑰匙、坑洞、棺材、機關、家具
public class RuinThingsTests
{
    public RuinThingsTests() => TestData.Load();

    private static IEnumerable<(int x, int y)> Around(int x, int y) => from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 }
        where (dx, dy) != (0, 0) && Zone.Inside(x + dx, y + dy) select (x + dx, y + dy);

    // 不開鎖、不掉坑走得到的格子
    private static HashSet<(int x, int y)> Free(Zone zone, (int x, int y) from)
    {
        var seen = new HashSet<(int x, int y)> { from };
        var queue = new Queue<(int x, int y)>(seen);
        while (queue.TryDequeue(out var at))
            foreach (var n in Around(at.x, at.y))
                if (zone.ObjectsAt(n.x, n.y).All(o => o.GetPart<Physics>()?.Solid != true && o.GetPart<Door>() is not { Locked: true } && !o.HasPart<Pit>()) && seen.Add(n)) queue.Enqueue(n);
        return seen;
    }

    private static IEnumerable<(Ruin Ruin, Zone Level)> Levels(ZoneManager zm) =>
        zm.Ruins.All.SelectMany(r => Enumerable.Range(Zone.SurfaceZ, r.Below.Count + 1).Select(z => (r, zm.GetZone(r.WX, r.WY, z))));

    // 地底一層裡有什麼；只記數字，不留著整層，免得佔記憶體
    private sealed record Seen(Ruin Ruin, Dictionary<string, int> Counts, int FullCoffins, List<(bool Flame, string Spawn, bool Open)> Traps, int Z, int Seed)
    {
        public int Count(string blueprint) => Counts.GetValueOrDefault(blueprint);
    }

    // 棺材、家具、機關三個測試看同一批，只生成一次：種子 0～3 每一層，4～7 只有陵墓
    private static readonly Lazy<List<Seen>> Looked = new(() => (from seed in Enumerable.Range(0, 8)
        let zm = new ZoneManager(seed)
        from ruin in zm.Ruins.All
        where seed < 4 || ruin.Kind == RuinKind.Tomb
        from z in Enumerable.Range(Zone.SurfaceZ, ruin.Below.Count + 1)
        select Look(seed, ruin, zm.GetZone(ruin.WX, ruin.WY, z))).ToList());

    private static Seen Look(int seed, Ruin ruin, Zone level)
    {
        var all = level.AllObjects().ToList();
        return new(ruin, all.GroupBy(o => o.Blueprint).ToDictionary(g => g.Key, g => g.Count()),
            all.Count(o => o.Blueprint == RuinFurnisher.Coffin && o.GetPart<Inventory>()!.Objects.Count > 0),
            all.Where(o => o.HasPart<WallTrap>()).Select(o => (o.GetPart<WallTrap>()!.Flame, o.GetPart<WallTrap>()!.Spawn,
                RuinPlan.Sides.Any(s => level.ObjectsAt(o.X + s.dx, o.Y + s.dy).All(n => n.GetPart<Physics>()?.Solid != true)))).ToList(),
            level.Z, seed);
    }

    // 空的一局，冒險者站在正中間，周圍 10 格是空地，沒有別的東西
    private static GameState Arena(int seed = 3)
    {
        var g = new GameState(seed, openField: true) { UseLight = false };
        g.Actions.VaryEnergy = false;
        TestData.NeverTired(g);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList()) g.Zone.Remove(o);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsWater).ToList()) g.Zone.Remove(o);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100000;
        return g;
    }

    // ---- 史事 ----

    [Fact]
    public void 七段史事分散在各層_都看得到_看了記進日誌()
    {
        var g = new GameState(6);
        foreach (var ruin in g.World.Ruins.All.Take(4))
        {
            var found = new Dictionary<string, int>();
            for (var z = Zone.SurfaceZ; z <= ruin.Bottom; z++)
            {
                var level = g.World.GetZone(ruin.WX, ruin.WY, z);
                var free = Free(level, g.World.StairsDownPosition(ruin.WX, ruin.WY, Math.Max(Zone.SurfaceZ, z - 1)));
                foreach (var o in level.AllObjects().Where(o => o.HasPart<Monument>()).ToList())
                {
                    Assert.Contains(Around(o.X, o.Y), free.Contains);
                    var fact = ruin.AllFacts.Single(f => f.Id == o.GetPart<Monument>()!.FactId);
                    Assert.Contains(fact.Text, o.Description);
                    Assert.True(g.IsUnread(o));
                    g.Read(o);
                    Assert.False(g.IsUnread(o));
                    found[fact.Id] = z;
                }
            }
            Assert.Equal(ruin.AllFacts.Select(f => f.Id).Order(), found.Keys.Order());
            Assert.True(found.Values.Distinct().Count() >= Math.Min(ruin.Below.Count, 6) + 1);
            var pages = g.KnownHistory.ToDictionary(p => p.Group, p => p.Facts.Count);
            Assert.Equal((4, 3), (pages[ruin.Name], pages[ruin.Kingdom.Name]));
        }
    }

    [Fact]
    public void 自動探索會走去看墓碑_看過的不再看()
    {
        var g = Arena();
        var ruin = g.World.Ruins.All.First();
        var stone = GameObjectFactory.Create("Gravestone");
        stone.GetPart<Monument>()!.FactId = ruin.Facts[2].Id;
        g.Zone.Add(stone, g.Player.X + 6, g.Player.Y);
        // 其他地方都看過了
        for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) g.Zone.Seen[x, y] = true;
        Assert.True(g.StartExplore());
        for (var i = 0; i < 40 && g.AutoRunning; i++) g.TickAuto();
        Assert.Contains(ruin.Facts[2].Id, g.KnownFacts);
        Assert.Contains(ruin.Facts[2].Text, g.Log);
        Assert.False(g.AutoRunning);
        Assert.Contains("這裡沒有可以探索的地方了。", g.Log);
    }

    [Fact]
    public void 旁邊按使用就看()
    {
        var g = Arena();
        var fact = g.World.Ruins.All.First().Facts[0];
        var statue = GameObjectFactory.Create("RuinStatue");
        statue.GetPart<Monument>()!.FactId = fact.Id;
        g.Zone.Add(statue, g.Player.X + 1, g.Player.Y);
        Assert.Contains(statue, g.UsableNearby);
        g.Perform(statue, g.UseOf(statue)!.Command);
        Assert.Contains(fact.Id, g.KnownFacts);
        Assert.Equal(0, g.Actions.Segments);
    }

    // ---- 鎖與鑰匙、坑洞、棺材、家具 ----

    [Fact]
    public void 上鎖的層鑰匙在外面走得到的怪身上_往下的路不用鑰匙_最底層一定鎖著()
    {
        var zm = new ZoneManager(1);
        var locks = 0;
        foreach (var (ruin, level) in Levels(zm).Where(l => l.Level.Z > Zone.SurfaceZ))
        {
            var free = Free(level, zm.StairsDownPosition(ruin.WX, ruin.WY, level.Z - 1));
            if (level.Z < ruin.Bottom) Assert.Contains(zm.StairsDownPosition(ruin.WX, ruin.WY, level.Z), free);
            var doors = level.AllObjects().Where(o => o.GetPart<Door>() is { Locked: true }).ToList();
            if (level.Z == ruin.Bottom) Assert.Single(doors);
            foreach (var door in doors)
            {
                locks++;
                Assert.Equal(level.Id, door.GetPart<Door>()!.Key);
                var holder = Assert.Single(level.Creatures, o => o.GetPart<Inventory>()?.Objects.Any(i => i.Blueprint == RuinFurnisher.Key) == true);
                Assert.Contains((holder.X, holder.Y), free);
            }
            if (doors.Count == 0) Assert.DoesNotContain(level.Creatures, o => o.GetPart<Inventory>()?.Objects.Any(i => i.Blueprint == RuinFurnisher.Key) == true);
        }
        Assert.True(locks > 8);
    }

    [Fact]
    public void 打倒帶鑰匙的怪_撿起來就開得了那一層的門_別層的開不了_存檔也記得()
    {
        var g = Arena();
        var door = GameObjectFactory.Create(RuinFurnisher.LockedDoor);
        door.GetPart<Door>()!.Key = "1.2.13";
        g.Zone.Add(door, g.Player.X + 1, g.Player.Y);
        GameObject KeyTo(string id)
        {
            var key = GameObjectFactory.Create(RuinFurnisher.Key);
            key.Tags["Key"] = id;
            return key;
        }
        g.Bag.Add(KeyTo("1.2.14"));
        g.UseDoor(door);
        Assert.True(door.GetPart<Door>()!.Locked);
        // 沒有背包的怪也帶得了，死了掉在原地
        var spider = GameObjectFactory.Create("CaveSpider");
        Assert.Null(spider.GetPart<Inventory>());
        spider.AddPart(new Inventory()).Add(KeyTo("1.2.13"));
        g.Zone.Add(spider, g.Player.X - 1, g.Player.Y);
        Damage.Deal(spider, 9999, g.Player);
        var dropped = Assert.Single(g.Zone.ObjectsAt(g.Player.X - 1, g.Player.Y), o => o.Blueprint == RuinFurnisher.Key);
        Assert.True(g.WouldAutoPick(dropped));
        g.PickUp(dropped);
        Assert.Equal(2, g.Bag.Objects.Count(o => o.Blueprint == RuinFurnisher.Key));

        var path = Path.Combine(Path.GetTempPath(), "fe-ruin-key.json");
        SaveGame.Save(g, path);
        var back = SaveGame.Load(path)!;
        var again = back.Zone.ObjectsAt(back.Player.X + 1, back.Player.Y).Single(o => o.HasPart<Door>());
        back.UseDoor(again);
        Assert.False(again.GetPart<Door>()!.Locked);
        Assert.Contains("你用生鏽的鑰匙打開了鎖。", back.Log);
    }

    [Fact]
    public void 有鑰匙時自動走路會開鎖走進去_沒有就當成走不過去()
    {
        var g = Arena();
        for (var y = 0; y < Zone.Height; y++) if (y != g.Player.Y) g.Zone.Add(GameObjectFactory.Create("Wall"), g.Player.X + 2, y);
        var door = GameObjectFactory.Create(RuinFurnisher.LockedDoor);
        door.GetPart<Door>()!.Key = "1.2.13";
        g.Zone.Add(door, g.Player.X + 2, g.Player.Y);
        for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) g.Zone.Seen[x, y] = true;
        var goal = (x: g.Player.X + 4, y: g.Player.Y);
        Assert.Null(Pathfinder.FirstStep(g.Zone, g.Player, goal.x, goal.y));
        var key = GameObjectFactory.Create(RuinFurnisher.Key);
        key.Tags["Key"] = "1.2.13";
        g.Bag.Add(key);
        for (var i = 0; i < 10; i++) g.WalkToward(goal.x, goal.y);
        Assert.Equal(goal, (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 鎖著的門打得壞()
    {
        var g = Arena();
        var door = GameObjectFactory.Create(RuinFurnisher.LockedDoor);
        g.Zone.Add(door, g.Player.X + 1, g.Player.Y);
        g.Player.GetStat(Stats.Strength)!.BaseValue = 40;
        for (var i = 0; i < 3000 && door.Zone != null; i++) g.AttackObject(door);
        Assert.Null(door.Zone);
        Assert.True(g.Zone.CanEnter(g.Player, g.Player.X + 1, g.Player.Y));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 坑洞掉到下一層_落在走得出來的地方_周圍繞得過去()
    {
        var found = 0;
        for (var seed = 0; seed < 4; seed++)
        {
            var g = new GameState(seed);
            foreach (var ruin in g.World.Ruins.All)
                for (var z = Zone.SurfaceZ + 1; z < ruin.Bottom; z++)
                {
                    if (RuinFurnisher.PitOn(g.World, ruin, z) is not { } at) continue;
                    found++;
                    var level = g.World.GetZone(ruin.WX, ruin.WY, z);
                    Assert.NotNull(level.PitAt(at.x, at.y));
                    Assert.All(Around(at.x, at.y), n => Assert.DoesNotContain(level.ObjectsAt(n.x, n.y), o => o.GetPart<Physics>()?.Solid == true && !o.HasPart<Monument>()));
                    var (to, levels) = g.FallFrom(level, at.x, at.y)!.Value;
                    Assert.Equal((z + 1, 1), (to.Z, levels));
                    Assert.True(ZoneBuilder.Reachable(to, at.x, at.y)[g.World.StairsDownPosition(ruin.WX, ruin.WY, z).x, g.World.StairsDownPosition(ruin.WX, ruin.WY, z).y]);
                }
        }
        Assert.InRange(found, 20, 80);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 陵墓有棺材_死者爬起來的都推開了_其他的一半有陪葬品_打開不會跑出怪()
    {
        int full = 0, all = 0;
        foreach (var level in Looked.Value.Where(l => l.Ruin.Kind == RuinKind.Tomb && l.Z > Zone.SurfaceZ))
        {
            var (closed, open) = (level.Count(RuinFurnisher.Coffin), level.Count("OpenCoffin"));
            if (level.Ruin.Fate == RuinFate.Risen) { Assert.Equal(0, closed); Assert.True(open > 0); continue; }
            Assert.Equal(0, open);
            all += closed;
            full += level.FullCoffins;
        }
        Assert.True(all > 100);
        Assert.InRange((double)full / all, 0.35, 0.65);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 家具看得出以前是做什麼的_神殿每層一座祭壇()
    {
        foreach (var group in Looked.Value.Where(l => l.Seed < 4 && l.Z > Zone.SurfaceZ).GroupBy(l => (l.Seed, l.Ruin.WX, l.Ruin.WY)))
        {
            int Count(string blueprint) => group.Sum(l => l.Count(blueprint));
            var kind = group.First().Ruin.Kind;
            if (kind == RuinKind.Temple) Assert.Equal(group.Count(), Count("Altar"));
            else Assert.Equal(0, Count("Altar"));
            if (kind is RuinKind.Castle or RuinKind.Town or RuinKind.Tower) Assert.True(Count("Bed") + Count("Table") > group.Count());
        }
    }

    // ---- 牆上的機關 ----

    private static GameObject TrapAt(GameState g, int dx, string spawn = "GiantBeetle")
    {
        var trap = GameObjectFactory.Create(RuinFurnisher.Trap);
        trap.GetPart<WallTrap>()!.Spawn = spawn;
        g.Zone.Add(trap, g.Player.X + dx, g.Player.Y);
        return trap;
    }

    private static DfColor ColorOf(GameObject o) => o.GetPart<Render>()!.Color;

    [Fact]
    public void 看到之後每三回合放出一隻_前一回合變色()
    {
        var g = Arena();
        var trap = TrapAt(g, 5);
        int Beetles() => g.Zone.Creatures.Count(o => o.Blueprint == "GiantBeetle");
        // 視野是動作之後才更新的，先讓牠看得到
        g.SetTarget(null);
        for (var round = 1; round <= 4; round++)
        {
            g.Wait();
            if (!trap.GetPart<WallTrap>()!.Seen) { round--; continue; }
            // 第一次看到的那一回合就算第 1 回合
            var turn = trap.GetPart<WallTrap>()!.Turn;
            Assert.Equal(turn == 2 ? DfColor.Yellow : DfColor.Red, ColorOf(trap));
        }
        Assert.Equal(1, Beetles());
        var beetle = g.Zone.Creatures.Single(o => o.Blueprint == "GiantBeetle");
        Assert.Equal(29, trap.GetPart<WallTrap>()!.Left);
        g.Zone.Remove(beetle);
        for (var i = 0; i < 3; i++) g.Wait();
        Assert.Equal(1, Beetles());
    }

    [Fact]
    public void 沒看到就不開始_總共三十隻_之後不再動()
    {
        var g = Arena();
        var trap = TrapAt(g, 5);
        var blind = trap.GetPart<WallTrap>()!;
        // 用牆把它跟冒險者隔開
        for (var y = 0; y < Zone.Height; y++) g.Zone.Add(GameObjectFactory.Create("Wall"), g.Player.X + 3, y);
        for (var i = 0; i < 12; i++) g.Wait();
        Assert.False(blind.Seen);
        Assert.Equal(30, blind.Left);
        foreach (var wall in g.Zone.AllObjects().Where(o => o.Blueprint == "Wall").ToList()) g.Zone.Remove(wall);
        var born = 0;
        for (var i = 0; i < 130; i++)
        {
            g.Wait();
            foreach (var o in g.Zone.Creatures.Where(o => o.Blueprint == "GiantBeetle").ToList()) { born++; g.Zone.Remove(o); }
        }
        Assert.Equal((30, 0, DfColor.DarkGray), (born, blind.Left, ColorOf(trap)));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 機關放的是合那一階的蟲()
    {
        var count = 0;
        foreach (var level in Looked.Value.Where(l => l.Seed < 4))
            foreach (var trap in level.Traps)
            {
                count++;
                if (trap.Flame) Assert.True(level.Ruin.Tier >= 4);
                else Assert.Equal(level.Ruin.Tier <= 2 ? "GiantCentipede" : "GiantBeetle", trap.Spawn);
                Assert.True(trap.Open);
            }
        Assert.InRange(count, 20, 90);
    }
}
