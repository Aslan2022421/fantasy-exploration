using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 維生方式與特色決定的房子（WorkHouses），以及村民白天去工作（GameState.Working）
public class WorkHouseTests
{
    public WorkHouseTests() => TestData.Load();

    private static readonly Lazy<List<(ZoneManager World, (int x, int y) At, Zone Zone, VillagePlan Plan)>> Villages = new(() =>
        Enumerable.Range(7, 2).AsParallel().AsOrdered().SelectMany(seed =>
        {
            var zm = new ZoneManager(seed);
            return zm.Villages.Select(v => (zm, v, zm.GetZone(v.x, v.y, Zone.SurfaceZ), VillagePlan.Of(zm, v.x, v.y))).ToList();
        }).ToList());

    [Fact]
    public void 維生方式與特色決定蓋哪些_大多蓋得成_裡面有地方工作()
    {
        int wanted = 0, built = 0;
        var seen = new HashSet<string>();
        foreach (var (zm, at, zone, plan) in Villages.Value)
        {
            var uses = WorkHouses.For(zm, at.x, at.y);
            Assert.Contains("Granary", uses);
            Assert.Equal(uses.Count, uses.Distinct().Count());
            if (VillageTrades.LivelihoodOf(zm, at.x, at.y) == "捕魚") Assert.Contains("FishHouse", uses);
            Assert.True(uses.Any(u => plan.HouseOf(u) != null) || plan.HouseOf("Hall") != null, $"{at}");
            foreach (var use in uses)
            {
                wanted++;
                if (plan.HouseOf(use) is not { } house) continue;
                built++;
                seen.Add(use);
                Assert.Equal(house.Open, !zone.ObjectsAt(house.Walls.Center.x, house.Walls.Center.y).Any(o => o.Blueprint == "WoodFloor"));
                // 焦屋沒有人用
                if (use != "BurntHouse") Assert.True(house.Cells.SelectMany(p => zone.ObjectsAt(p.x, p.y)).Any(o => o.HasPart<Workplace>()), $"{at} {use}");
            }
        }
        Assert.True(built > wanted * 0.85, $"{built}/{wanted}");
        Assert.True(seen.Count >= 8, string.Join("、", seen));
    }

    [Fact]
    public void 豬圈養豬_馬廄養馬_都是村子的()
    {
        foreach (var (_, at, zone, plan) in Villages.Value)
            foreach (var (use, animal) in new[] { ("Pigsty", "Pig"), ("Stable", "Horse") })
                if (plan.HouseOf(use) is { } house)
                {
                    var kept = zone.Creatures.Where(o => o.Blueprint == animal && house.Covers(o.X, o.Y)).ToList();
                    Assert.InRange(kept.Count, 2, 6);
                    Assert.All(kept, o => Assert.Equal(Factions.OfVillage(at.x, at.y), o.Owner));
                }
    }

    [Fact]
    public void 越大的聚落越多_兵營有衛兵()
    {
        int wanted = 0, built = 0;
        foreach (var zm in new[] { new ZoneManager(7), new ZoneManager(8) })
            foreach (var s in zm.Villages.Select(v => zm.SettlementAt(v.x, v.y)!))
            {
                var zones = s.Zones.Where(z => !s.Markets.Contains(z)).ToList();
                var uses = zones.SelectMany(z => WorkHouses.Civic(zm, z.x, z.y)).ToList();
                Assert.Equal(s.Size == SettlementSize.Small ? 0 : 1, uses.Count(u => u == "Hall"));
                Assert.Equal(s.Size == SettlementSize.Large ? 1 : 0, uses.Count(u => u == WorkHouses.Castle));
                Assert.Equal(s.Size switch { SettlementSize.Small => 0, SettlementSize.Medium => 1, _ => zones.Count > 2 ? 2 : 1 }, uses.Count(u => u == WorkHouses.Barracks));
                if (s.Size == SettlementSize.Small) continue;
                foreach (var z in zones)
                {
                    var (zone, plan) = (zm.GetZone(z.x, z.y, Zone.SurfaceZ), VillagePlan.Of(zm, z.x, z.y));
                    wanted += WorkHouses.Civic(zm, z.x, z.y).Count;
                    built += WorkHouses.Civic(zm, z.x, z.y).Count(u => plan.HouseOf(u) != null);
                    var guards = zone.Creatures.Where(o => o.Blueprint == WorkHouses.Guard).ToList();
                    Assert.Equal(plan.HouseOf(WorkHouses.Barracks) == null ? 0 : WorkHouses.Guards, guards.Count);
                    Assert.All(guards, o =>
                    {
                        Assert.Equal(Factions.OfVillage(s.Home.x, s.Home.y), o.GetPart<Brain>()!.Faction);
                        Assert.Equal("BronzeLongSword", o.GetPart<Body>()!.In("RightHand")!.Blueprint);
                        Assert.NotNull(o.GetPart<Body>()!.ReadyShield);
                    });
                    if (plan.HouseOf(WorkHouses.Castle) is not { } castle) continue;
                    Assert.True(Math.Max(castle.Walls.Width, castle.Walls.Height) >= 13 && Math.Min(castle.Walls.Width, castle.Walls.Height) >= 8);
                    if (guards.Count > 0) Assert.Contains(guards, o => castle.Covers(o.X, o.Y));
                }
            }
        Assert.True(built > wanted * 0.85, $"{built}/{wanted}");
    }

    [Fact]
    public void 養的牲口不跑出去()
    {
        // 第一個蓋了馬廄的開局村
        var g = new GameState(Enumerable.Range(1, 40).First(seed => new ZoneManager(seed) is var zm && VillagePlan.Of(zm, zm.Villages[0].x, zm.Villages[0].y).HouseOf("Stable") != null));
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var stable = VillagePlan.Of(g.World, g.Zone.WX, g.Zone.WY).HouseOf("Stable")!;
        var horses = g.Zone.Creatures.Where(o => o.Blueprint == "Horse").ToList();
        Assert.NotEmpty(horses);
        for (var i = 0; i < 400; i++) g.Wait();
        Assert.All(horses.Where(o => !o.IsDead), o => Assert.True(stable.Covers(o.X, o.Y)));
    }

    // 衛兵睡兵營的床，村民不去睡
    [Theory]
    [InlineData("Guard", "GuardBed", true)]
    [InlineData("Guard", "Bed", false)]
    [InlineData("Villager", "GuardBed", false)]
    public void 兵營的床只給衛兵(string who, string bed, bool sleeps)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        g.Actions.PassAlone(g.Player, 700, ActionManager.ActionCost);
        var o = ConditionTests.Put(g, who, 8, 0, hostile: false);
        g.Zone.Add(GameObjectFactory.Create(bed), g.Player.X + 12, g.Player.Y);
        for (var i = 0; i < 150 && !o.HasEffect<AsleepEffect>(); i++) g.Wait();
        Assert.Equal(sleeps, o.HasEffect<AsleepEffect>());
    }

    // 空地上一個村民、一個工作的地方
    private static (GameState g, GameObject who, GameObject place) Yard(string thing, bool night = false, string owner = "Village:1.1")
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        if (night) g.Actions.PassAlone(g.Player, 700, ActionManager.ActionCost);
        var who = ConditionTests.Put(g, "Villager", 8, 0, hostile: false);
        who.GetPart<Brain>()!.Faction = "Village:1.1";
        who.GetPart<Brain>()!.Wanders = true;
        var place = GameObjectFactory.Create(thing);
        place.GetPart<Physics>()!.Owner = owner;
        g.Zone.Add(place, g.Player.X + 14, g.Player.Y);
        return (g, who, place);
    }

    [Fact]
    public void 白天去工作_看得出在做什麼_做好的歸自己_走開就停()
    {
        var (g, who, place) = Yard("SawBench");
        place.GetPart<Workplace>()!.Makes = "SpruceWood";
        for (var i = 0; i < 600 && !who.HasEffect<WorkingEffect>(); i++) g.Wait();
        Assert.Equal("鋸木頭", who.GetEffect<WorkingEffect>()!.Name);
        Assert.Equal(1, Math.Max(Math.Abs(who.X - place.X), Math.Abs(who.Y - place.Y)));
        Assert.Contains(who.GetPart<Inventory>()!.Objects, o => o.Blueprint == "SpruceWood");
        // 正在工作時存檔，讀回來還在
        var again = ConditionTests.Reload(g).Zone.Creatures.Single(o => o.Blueprint == "Villager");
        Assert.Equal("鋸木頭", again.GetEffect<WorkingEffect>()!.Name);
        for (var i = 0; i < 1000 && who.HasEffect<WorkingEffect>(); i++) g.Wait();
        Assert.False(who.HasEffect<WorkingEffect>());
        Assert.InRange(who.GetPart<Inventory>()!.Objects.Where(o => o.Blueprint == "SpruceWood").Sum(o => o.Count), 1, GameState.MostCarried);
    }

    [Theory]
    [InlineData(true, "Village:1.1")]
    [InlineData(false, "Village:9.9")]
    public void 晚上不做_別村的不碰(bool night, string owner)
    {
        var (g, who, _) = Yard("SawBench", night, owner);
        for (var i = 0; i < 300; i++)
        {
            g.Wait();
            Assert.False(who.HasEffect<WorkingEffect>());
        }
    }

    [Fact]
    public void 騎走村子的馬算偷_只算一次()
    {
        var (g, who, _) = Yard("SawBench");
        var horse = ConditionTests.Put(g, "Horse", 1, 0, hostile: false);
        horse.GetPart<Physics>()!.Owner = "Village:1.1";
        var before = who.GetPart<Brain>()!.Opinions.Length;
        Assert.True(g.Mount(horse));
        Assert.Equal("", horse.Owner);
        Assert.True(who.GetPart<Brain>()!.Opinions.Length > before);
    }
}
