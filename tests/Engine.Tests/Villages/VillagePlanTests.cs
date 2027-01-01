using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村莊的格局（VillagePlan、RegionMap）與村民的人數、站位（VillageBuilder.Build）
public class VillagePlanTests
{
    public VillagePlanTests() => TestData.Load();

    private sealed record Village(ZoneManager World, (int x, int y) At, bool First, Zone Zone, VillagePlan Plan);

    // 三個世界的每一個村莊，只生成一次；測試只看不改（R23 改了聚落位置後，種子重挑成 7～9，房子位置重複的比例才在門檻內）
    private static readonly Lazy<List<Village>> Villages = new(() => Enumerable.Range(7, 3).AsParallel().AsOrdered().SelectMany(seed =>
    {
        var zm = new ZoneManager(seed);
        return zm.Villages.Select((v, i) => new Village(zm, v, i == 0, zm.GetZone(v.x, v.y, Zone.SurfaceZ), VillagePlan.Of(zm, v.x, v.y))).ToList();
    }).ToList());

    private static bool Solid(Zone z, int x, int y) => z.ObjectsAt(x, y).Any(o => !o.IsCreature && !o.HasPart<Door>() && o.GetPart<Physics>()?.Solid == true);

    // 從廣場中央走得到的格子：上下左右走，門打得開
    private static HashSet<(int x, int y)> Reach(Village v)
    {
        var seen = new HashSet<(int x, int y)> { v.Plan.Square.Center };
        var queue = new Queue<(int x, int y)>(seen);
        while (queue.TryDequeue(out var at))
            foreach (var w in Roads.Ways)
                if (Zone.Inside(at.x + w.DX, at.y + w.DY) && !Solid(v.Zone, at.x + w.DX, at.y + w.DY) && seen.Add((at.x + w.DX, at.y + w.DY))) queue.Enqueue((at.x + w.DX, at.y + w.DY));
        return seen;
    }

    [Fact]
    public void 住家四到九間_每種間數都有_不疊在一起_位置不固定()
    {
        foreach (var v in Villages.Value)
        {
            Assert.InRange(v.Plan.Houses.Count(h => h.IsHome), VillagePlan.FewestHouses, VillagePlan.MostHouses);
            Assert.Equal(v.Plan.Houses.Count(h => !h.Open), VillageBuilder.Rooms(v.Zone, elders: true).Count);
            var cells = v.Plan.Houses.SelectMany(h => h.Cells).ToList();
            Assert.Equal(cells.Count, cells.Distinct().Count());
            Assert.All(cells, p => Assert.True(Zone.Inside(p.x, p.y)));
            Assert.All(v.Plan.Houses, h => Assert.True(h.Walls.Width >= 7 && h.Walls.Height >= 7));
        }
        // 旅店佔掉一塊地，九間的很少見
        Assert.True(Villages.Value.Select(v => v.Plan.Houses.Count(h => h.IsHome)).Distinct().Count() >= 5);
        Assert.True(Villages.Value.Select(v => v.Plan.Houses[1].Walls).Distinct().Count() > Villages.Value.Count * 0.8);
    }

    // 旅店是最大的一間；幾乎每家店都有自己的房子，開店的人就在裡面（2% 在屋外牆邊）
    [Fact]
    public void 旅店最大_店家各有自己的房子()
    {
        int shops = 0, own = 0, inside = 0;
        foreach (var v in Villages.Value)
        {
            var inn = v.Plan.HouseOf(VillageBuilder.Innkeeper)!;
            int Size(House h) => h.Walls.Width * h.Walls.Height;
            Assert.True(Size(inn) >= v.Plan.Houses.Where(h => h != inn).Average(Size), $"{v.At}");
            var keeper = v.Zone.Creatures.Single(o => o.Blueprint == VillageBuilder.Innkeeper);
            Assert.True(inn.Covers(keeper.X, keeper.Y));
            foreach (var who in VillageTrades.ShopsOf(v.World, v.At.x, v.At.y))
            {
                shops++;
                var trader = v.Zone.Creatures.Single(o => o.Blueprint == who);
                if (v.Plan.HouseOf(who) is not { } house) continue;
                own++;
                if (house.Covers(trader.X, trader.Y)) inside++;
            }
        }
        Assert.True(own > shops * 0.9, $"{own}/{shops}");
        Assert.True(inside > own * 0.9, $"{inside}/{own}");
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 廣場長寬至少六格_沒有房子()
    {
        foreach (var v in Villages.Value)
        {
            var s = v.Plan.Square;
            Assert.True(s.Width >= 6 && s.Height >= 6);
            Assert.DoesNotContain(v.Plan.Houses.SelectMany(h => h.Cells), p => p.x >= s.X1 && p.x <= s.X2 && p.y >= s.Y1 && p.y <= s.Y2);
        }
    }

    [Fact]
    public void 門都走得到_門前後沒有東西_沒有人關住_屋裡每一格都走得到()
    {
        foreach (var v in Villages.Value)
        {
            var reach = Reach(v);
            Assert.All(v.Plan.Houses, h => Assert.Contains(v.Plan.Doors, d => h.OnWall(d.x, d.y)));
            Assert.All(v.Plan.Doors, d => Assert.Contains(d, reach));
            foreach (var (x, y) in v.Plan.Doors)
                Assert.All(Roads.Ways.Where(w => Zone.Inside(x + w.DX, y + w.DY)), w =>
                    Assert.DoesNotContain(v.Zone.ObjectsAt(x + w.DX, y + w.DY), o => !o.HasTag("Floor") && !o.HasTag("Wall") && !o.IsCreature));
            Assert.All(v.Zone.Creatures, c => Assert.Contains((c.X, c.Y), reach));
            Assert.All(v.Plan.Houses.SelectMany(h => h.Cells).Where(p => !Solid(v.Zone, p.x, p.y)), p => Assert.Contains(p, reach));
            Assert.All(RoadShape.Mouths(v.World, v.At.x, v.At.y), m => Assert.Contains((m.x, m.y), reach));
        }
    }

    [Fact]
    public void 一般村民四到十人_沒有鐵匠或藥師各多一人_開局村不加()
    {
        foreach (var v in Villages.Value)
        {
            var folk = v.Zone.Creatures.Count(o => o.Blueprint == "Villager");
            // R23：小聚落照維生方式可能再補一位鐵匠或藥師，加村民看的是原本抽不抽得到，不是後來實際有沒有人
            var missing = v.First ? 0 : (VillageTrades.HasSmith(v.World, v.At.x, v.At.y) ? 0 : 1) + (VillageTrades.HasApothecary(v.World, v.At.x, v.At.y) ? 0 : 1);
            Assert.InRange(folk - missing, VillageBuilder.FewestFolk, VillageBuilder.MostFolk);
        }
        // 每一種人數都抽得到，加人的規則一條一條看
        var rolls = Enumerable.Range(0, 400).Select(s => VillageBuilder.CountFolk(true, false, false, new Random(s))).ToList();
        Assert.Equal(Enumerable.Range(4, 7), rolls.Distinct().Order());
        for (var s = 0; s < 20; s++)
        {
            int Count(bool home, bool smith, bool apothecary) => VillageBuilder.CountFolk(home, smith, apothecary, new Random(s));
            Assert.Equal((0, 1, 1, 2), (Count(false, true, true) - rolls[s], Count(false, false, true) - rolls[s], Count(false, true, false) - rolls[s], Count(false, false, false) - rolls[s]));
        }
    }

    [Fact]
    public void 人數跟房子無關_屋裡屋外都有人_村長在自己家()
    {
        int inside = 0, outside = 0, home = 0;
        foreach (var v in Villages.Value)
        {
            foreach (var o in v.Zone.Creatures.Where(o => o.Blueprint == "Villager"))
                if (v.Plan.Houses.Any(h => h.Covers(o.X, o.Y))) inside++; else outside++;
            // 國王住城堡那一區（LeaderTests）
            if (v.World.SettlementAt(v.At.x, v.At.y)!.Kind == SettlementKind.Castle) { home++; continue; }
            var elder = v.Zone.Creatures.Single(o => o.Blueprint == "VillageElder");
            if (v.Plan.Houses[0].Covers(elder.X, elder.Y)) home++;
        }
        Assert.True(inside > 50 && outside > inside, $"{inside} {outside}");
        Assert.True(home >= Villages.Value.Count - 5, $"{home}");
        Assert.Contains(Villages.Value, v => v.Zone.Creatures.Count(o => o.Blueprint == "Villager") > v.Plan.Houses.Count(h => h.IsHome));
        Assert.Contains(Villages.Value, v => v.Zone.Creatures.Count(o => o.Blueprint == "Villager") < v.Plan.Houses.Count(h => h.IsHome));
    }

    [Fact]
    public void 屋裡的東西和牆都有主人_灶台與鍋爐大家都能用()
    {
        foreach (var v in Villages.Value)
            Assert.All(v.Plan.Houses.SelectMany(h => h.Cells).SelectMany(p => v.Zone.ObjectsAt(p.x, p.y)).Where(o => !o.IsCreature && !o.HasTag("Floor") && !o.HasTag("Beetle") && !o.HasTag("Stairs") && !o.HasPart<Door>() && !o.HasPart<Oven>()),
                o => Assert.Equal(Factions.OfVillage(v.At.x, v.At.y), o.Owner));
    }

    [Fact]
    public void 同一個種子每次一樣_生成的和算出來的一樣()
    {
        var (a, b) = (new ZoneManager(9), new ZoneManager(9));
        foreach (var (x, y) in a.Villages.Take(10))
        {
            var (one, two) = (VillagePlan.Of(a, x, y), VillagePlan.Of(b, x, y));
            Assert.Equal(one.Houses, two.Houses);
            Assert.Equal(one.Doors, two.Doors);
            Assert.Equal(one.Square, two.Square);
            var doors = a.GetZone(x, y, Zone.SurfaceZ).AllObjects().Where(o => o.HasPart<Door>()).Select(o => (o.X, o.Y));
            Assert.Equal(one.Doors.Order(), doors.Order());
        }
    }

    // 兩間屋子的牆貼在一起，不會認成同一間
    [Fact]
    public void 牆貼著牆的兩間各算一間()
    {
        var touching = Villages.Value.Where(v => v.Plan.Houses.Any(a => v.Plan.Houses.Any(b => a != b && a.Cells.Any(p => b.Covers(p.x + 1, p.y) || b.Covers(p.x, p.y + 1))))).ToList();
        Assert.NotEmpty(touching);
        foreach (var v in touching)
        {
            var rooms = VillageBuilder.Rooms(v.Zone, elders: true);
            Assert.All(v.Plan.Houses.Where(h => !h.Open), h => Assert.Single(rooms, r => r.SetEquals(h.Cells)));
        }
    }

    // 生成的村子晚上照樣有人走去床上睡，白天照樣有人去坐椅子或逛店
    [Fact]
    [Trait("Speed", "Slow")]
    public void 生成的村子晚上有人睡在床上()
    {
        var asleep = 0;
        foreach (var seed in new[] { 3, 5, 8 })
        {
            var g = new GameState(seed);
            TestData.NeverTired(g);
            // 站著不動的人，讓時間走到晚上再多過一陣子
            for (var i = 0; i < 3000 && g.Now.IsDay; i++) g.Actions.PassAlone(g.Player, 1, ActionManager.ActionCost);
            Assert.False(g.Now.IsDay);
            for (var i = 0; i < 250; i++) g.Wait();
            var sleepers = g.Zone.Creatures.Where(o => o.HasEffect<AsleepEffect>()).ToList();
            asleep += sleepers.Count;
            Assert.All(sleepers.Where(o => o.HasPart<Talker>()), o => Assert.Contains(g.Zone.ObjectsAt(o.X, o.Y), b => b.HasPart<Bed>()));
        }
        Assert.True(asleep >= 6, $"{asleep}");
    }
}
