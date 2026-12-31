using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 遺跡裡面（RuinLayouts、RuinDamage、RuinPlan、RuinBuilder）：六種格局、四種破壞、每層的怪、最底層的房間
public class RuinLevelTests
{
    public RuinLevelTests() => TestData.Load();

    private static IEnumerable<(int x, int y)> Around(int x, int y) => from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 }
        where (dx, dy) != (0, 0) && Zone.Inside(x + dx, y + dy) select (x + dx, y + dy);

    private static List<List<(int x, int y)>> Walkable(RuinPlan p)
    {
        var left = RuinPlan.All.Where(c => p.IsOpen(c.x, c.y)).ToHashSet();
        var areas = new List<List<(int x, int y)>>();
        while (left.Count > 0)
        {
            var queue = new Queue<(int x, int y)>(new[] { left.First() });
            var area = new List<(int x, int y)>();
            left.Remove(queue.Peek());
            while (queue.TryDequeue(out var at))
            {
                area.Add(at);
                foreach (var n in Around(at.x, at.y)) if (left.Remove(n)) queue.Enqueue(n);
            }
            areas.Add(area);
        }
        return areas;
    }

    public static IEnumerable<object[]> EveryRuin => from kind in Enum.GetValues<RuinKind>() from fate in Enum.GetValues<RuinFate>() select new object[] { kind, fate };

    [Theory]
    [MemberData(nameof(EveryRuin))]
    public void 每種格局配每種毀法_整張連得通_最底層一定有只有一個出口的房間_樓梯不在裡面(RuinKind kind, RuinFate fate)
    {
        for (var seed = 0; seed < 6; seed++)
        {
            var rng = new Random(seed);
            var plan = RuinLayouts.Draw(kind, RuinLayouts.Whole, rng);
            Assert.Single(Walkable(plan));
            var (up, down) = ((x: 10, y: 6), (x: 66, y: 18));
            RuinDamage.Apply(plan, fate, up, down, surface: false);
            var ways = new List<(int x, int y)> { up, down, (30, 0), (79, 12) };
            foreach (var at in ways) plan.Reach(at);
            plan.Join();
            plan.ChooseVault(up, ways);
            Assert.Single(Walkable(plan));
            Assert.All(ways, w => Assert.True(plan.IsOpen(w.x, w.y)));
            Assert.InRange(plan.Vault.Count, 6, 90);
            Assert.Equal(new[] { plan.VaultDoor }, plan.DoorsOf(plan.Vault));
            Assert.All(plan.Vault.SelectMany(p => Around(p.x, p.y)).Distinct().Where(p => !plan.Vault.Contains(p) && p != plan.VaultDoor), p => Assert.False(plan.IsOpen(p.x, p.y)));
            Assert.DoesNotContain(ways, plan.Vault.Contains);
        }
    }

    [Fact]
    public void 神殿上下兩側對稱()
    {
        for (var seed = 0; seed < 10; seed++)
        {
            var plan = RuinLayouts.Draw(RuinKind.Temple, RuinLayouts.Whole, new Random(seed));
            var different = RuinPlan.All.Where(p => p.y is >= 2 and <= 12).Count(p => plan[p.x, p.y] != plan[p.x, 24 - p.y]);
            // 只有額外多開的門會不一樣
            Assert.InRange(different, 0, 6);
        }
    }

    [Fact]
    public void 城鎮的房子分開_礦坑沒有砌的牆_高塔的外牆是圓的()
    {
        var mine = RuinLayouts.Draw(RuinKind.Mine, RuinLayouts.Whole, new Random(3));
        Assert.DoesNotContain(RuinPlan.All, p => mine[p.x, p.y] == RuinCell.Wall);
        var town = RuinLayouts.Draw(RuinKind.Town, RuinLayouts.Whole, new Random(3));
        Assert.InRange(town.Rooms().Count(r => r.Count >= 12), 6, 30);
        var tower = RuinLayouts.Draw(RuinKind.Tower, RuinLayouts.Whole, new Random(3));
        foreach (var (x, y) in RuinPlan.All.Where(p => p.x is > 22 and < 58))
            if (tower[x, y] == RuinCell.Wall) Assert.InRange(Math.Sqrt(Math.Pow((x - 39.5) / 1.5, 2) + Math.Pow(y - 12, 2)), 0, 10.4);
    }

    [Fact]
    public void 四種毀法留下的樣子不一樣()
    {
        (int Walls, int Rubble, int Grown, int Rock) Count(RuinFate fate)
        {
            var (walls, rubble, grown, rock) = (0, 0, 0, 0);
            for (var seed = 0; seed < 8; seed++)
            {
                var plan = RuinLayouts.Draw(RuinKind.Castle, RuinLayouts.Whole, new Random(seed));
                RuinDamage.Apply(plan, fate, (10, 6), (66, 18), surface: false);
                walls += RuinPlan.All.Count(p => plan[p.x, p.y] == RuinCell.Wall);
                rubble += RuinPlan.All.Count(p => plan[p.x, p.y] == RuinCell.Rubble);
                rock += RuinPlan.All.Count(p => plan[p.x, p.y] == RuinCell.Rock && p.x is > 3 and < 76 && p.y is > 3 and < 21);
                grown += RuinPlan.All.Count(p => plan.Overgrown[p.x, p.y]);
            }
            return (walls, rubble, grown, rock);
        }
        var (taken, beast, risen, left) = (Count(RuinFate.Taken), Count(RuinFate.Beast), Count(RuinFate.Risen), Count(RuinFate.Abandoned));
        Assert.Equal(0, risen.Rubble);
        Assert.True(risen.Walls > taken.Walls && risen.Walls > beast.Walls && taken.Walls > left.Walls);
        Assert.True(taken.Rubble > 0 && beast.Rubble > taken.Rubble);
        Assert.True(left.Grown > 0 && taken.Grown + beast.Grown + risen.Grown == 0);
        Assert.True(left.Rock > taken.Rock + beast.Rock + risen.Rock);
    }

    // ---- 放成物件之後 ----

    [Fact]
    [Trait("Speed", "Slow")]
    public void 一路走到最底層_每層不太擠_都是佔著的那一種與洞穴生物_遺物有一隻守著()
    {
        foreach (var seed in new[] { 1, 6 })
        {
            var zm = new ZoneManager(seed);
            foreach (var ruin in zm.Ruins.All)
            {
                for (var z = Zone.SurfaceZ + 1; z <= ruin.Bottom; z++)
                {
                    var level = zm.GetZone(ruin.WX, ruin.WY, z);
                    var up = zm.StairsDownPosition(ruin.WX, ruin.WY, z - 1);
                    var open = ZoneBuilder.Reachable(level, up.x, up.y);
                    Assert.Contains(level.ObjectsAt(up.x, up.y), o => o.HasPart<StairsUp>());
                    var mine = level.Creatures.Where(o => o.HasTag(RuinBuilder.Tag)).ToList();
                    Assert.All(mine, o => Assert.Equal((ruin.Enemy, true), (o.Blueprint, open[o.X, o.Y])));
                    var planned = ruin.Below[z - Zone.SurfaceZ - 1].Sum() + (z == ruin.Bottom ? 1 : 0);
                    Assert.InRange(mine.Count, planned - 1, planned);
                    // 吸血鬼在算完上限之後才另外放一隻（記在 tree.md）
                    Assert.InRange(level.Creatures.Count(o => o.Blueprint != "Vampire" || o.HasTag(RuinBuilder.Tag)), 5, Ruins.MostCreatures);
                    var chests = level.AllObjects().Where(o => o.HasTag("Chest")).ToList();
                    if (z < ruin.Bottom)
                    {
                        var down = zm.StairsDownPosition(ruin.WX, ruin.WY, z);
                        Assert.True(open[down.x, down.y]);
                        Assert.InRange(Math.Abs(down.x - up.x), 25, 80);
                        Assert.Empty(level.AllObjects().Where(o => o.Blueprint == "RelicChest"));
                        continue;
                    }
                    var chest = Assert.Single(chests, o => o.Blueprint == "RelicChest");
                    Assert.True(open[chest.X, chest.Y]);
                    Assert.Single(chest.GetPart<Inventory>()!.Objects, o => o.HasPart<Relic>());
                    var guard = Assert.Single(level.Creatures, o => o.HasTag(RuinBuilder.GuardTag));
                    Assert.Equal((ruin.Enemy, true), (guard.Blueprint, open[guard.X, guard.Y]));
                }
            }
        }
    }

    [Fact]
    public void 地表看得到建築_走得到四邊_中間有往下的樓梯()
    {
        var zm = new ZoneManager(1);
        foreach (var ruin in zm.Ruins.All)
        {
            var zone = zm.GetZone(ruin.WX, ruin.WY, Zone.SurfaceZ);
            Assert.InRange(zone.AllObjects().Count(o => o.Blueprint == RuinBuilder.Wall), 25, 600);
            var stairs = Assert.Single(zone.AllObjects(), o => o.HasPart<StairsDown>());
            Assert.True(stairs.X is >= 36 and <= 44 && stairs.Y is >= 10 and <= 14);
            var reach = ZoneBuilder.Reachable(zone, stairs.X, stairs.Y);
            Assert.True(Enumerable.Range(0, 80).Any(x => reach[x, 0]) && Enumerable.Range(0, 80).Any(x => reach[x, 24]) && Enumerable.Range(0, 25).Any(y => reach[0, y]) && Enumerable.Range(0, 25).Any(y => reach[79, y]));
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 礦坑的牆邊有礦_最底層值錢的比較多()
    {
        double shallow = 0, deep = 0;
        for (var seed = 0; seed < 14; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var ruin in zm.Ruins.All.Where(r => r.Kind == RuinKind.Mine && r.Tier < 7))
                foreach (var z in new[] { Zone.SurfaceZ + 1, ruin.Bottom })
                {
                    var ore = zm.GetZone(ruin.WX, ruin.WY, z).AllObjects().Where(o => o.Category == "礦石").ToList();
                    Assert.InRange(ore.Count, 6, 10);
                    // 最便宜的那一種當 1
                    var worth = ore.Count(o => o.ValueEach > ore.Min(m => m.ValueEach)) / (double)ore.Count;
                    if (z == ruin.Bottom) deep += worth; else shallow += worth;
                }
        }
        Assert.True(deep > shallow);
    }
}
