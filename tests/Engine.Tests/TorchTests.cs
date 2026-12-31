using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W6 火把與火把架：拿在手上點著、燃料、併疊、自動點熄、燒完，村莊的燈
public class TorchTests
{
    public TorchTests() => TestData.Load();

    private static BodySlot Hand(string id) => Body.Slots.Single(s => s.Id == id);

    private static (GameState g, GameObject pile) WithTorches(int count, int turn = 1100)
    {
        var g = ConditionTests.Field();
        DaylightTests.SetTurnOfDay(g, turn);
        var torch = GameObjectFactory.Create("Torch");
        torch.GetPart<Stacker>()!.Count = count;
        return (g, g.Bag.Add(torch));
    }

    private static Torch Held(GameState g) => g.Body.In("LeftHand")!.GetPart<Torch>()!;

    [Fact]
    public void 拿在手上點著_照四格_收起來就熄()
    {
        var (g, pile) = WithTorches(2);
        Assert.False(pile.GetPart<Torch>()!.Lit);
        Assert.False(g.Visible[44, 12]);
        Assert.True(g.Equip(pile, Hand("LeftHand")));
        Assert.True(Held(g).Lit);
        Assert.True(g.Visible[44, 12]);
        Assert.False(g.Visible[45, 12]);
        g.Unequip(Hand("LeftHand"));
        Assert.All(g.Bag.Objects.Where(o => o.HasPart<Torch>()), o => Assert.False(o.GetPart<Torch>()!.Lit));
        // 投擲武器格不算拿在手上
        g.Equip(pile, Hand(Body.ThrownSlot));
        Assert.False(g.Body.In(Body.ThrownSlot)!.GetPart<Torch>()!.Lit);
    }

    [Fact]
    public void 點著每回合燒一份_燃料不同的不併疊()
    {
        var (g, pile) = WithTorches(3);
        g.Equip(pile, Hand("LeftHand"));
        var fuel = Held(g).Fuel;
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.Equal(fuel - 10, Held(g).Fuel);
        g.Unequip(Hand("LeftHand"));
        Assert.Equal(new[] { 1, 2 }, g.Bag.Objects.Where(o => o.HasPart<Torch>()).Select(o => o.Count).Order());
        // 沒點過的收回去照樣併成一疊
        DaylightTests.SetTurnOfDay(g, 600);
        g.Bag.Add(GameObjectFactory.Create("Torch"));
        Assert.Equal(new[] { 1, 3 }, g.Bag.Objects.Where(o => o.HasPart<Torch>()).Select(o => o.Count).Order());
    }

    [Fact]
    public void 地表白天自動熄_晚上自動點_關掉選項就不動()
    {
        var (g, pile) = WithTorches(1, 600);
        g.Equip(pile, Hand("LeftHand"));
        g.Wait();
        Assert.False(Held(g).Lit);
        DaylightTests.SetTurnOfDay(g, 1100);
        Assert.True(Held(g).Lit);
        g.Options.AutoTorch = false;
        DaylightTests.SetTurnOfDay(g, 600);
        g.Wait();
        Assert.True(Held(g).Lit);
    }

    [Fact]
    public void 手動點熄各花一個動作()
    {
        var (g, pile) = WithTorches(1);
        g.Options.AutoTorch = false;
        g.Equip(pile, Hand("LeftHand"));
        var torch = g.Body.In("LeftHand")!;
        var turns = g.TurnsSurvived;
        g.Perform(torch, Torch.PutOut);
        Assert.False(Held(g).Lit);
        Assert.Equal(turns + 1, g.TurnsSurvived);
        g.Perform(torch, Torch.LightIt);
        Assert.True(Held(g).Lit);
        Assert.Equal(turns + 2, g.TurnsSurvived);
        // 背包裡的沒有這兩件事
        Assert.DoesNotContain(g.ActionsFor(g.Bag.Add(GameObjectFactory.Create("Torch"))), a => a.Command is Torch.LightIt or Torch.PutOut);
    }

    [Fact]
    public void 燒完就消失_寫一句_打斷自動動作()
    {
        var (g, pile) = WithTorches(1);
        g.Equip(pile, Hand("LeftHand"));
        Held(g).Fuel = 5;
        Assert.True(g.StartWait(50));
        while (g.TickAuto()) { }
        Assert.Null(g.Body.In("LeftHand"));
        Assert.Contains("你的火把燒完了。", g.Log);
        Assert.Contains("你停下等待，因為火把燒完了。", g.Log);
        Assert.False(g.Visible[43, 12]);
    }

    [Fact]
    public void 世界地圖上不燒()
    {
        var (g, pile) = WithTorches(1);
        g.CanGetLost = false;
        g.Equip(pile, Hand("LeftHand"));
        var fuel = Held(g).Fuel;
        Assert.True(g.EnterWorldMap());
        g.PlayerStep(1, 0);
        Assert.Equal(fuel, Held(g).Fuel);
    }

    [Theory]
    [InlineData(5000, "全新", "熾烈")]
    [InlineData(3500, "燒過一半", "明亮")]
    [InlineData(2000, "快燒完", "昏暗")]
    [InlineData(500, "只剩一點", "將熄")]
    public void 名字寫剩多少(int fuel, string unlit, string lit)
    {
        var torch = GameObjectFactory.Create("Torch");
        torch.GetPart<Torch>()!.Fuel = fuel;
        Assert.Equal($"火把（{unlit}）", torch.Name);
        torch.GetPart<Torch>()!.Set(true);
        Assert.Equal($"火把（{lit}）", torch.Name);
    }

    [Fact]
    public void 廣場四角與公用房子的門旁有火把架_不在路上與門前_晚上照得亮()
    {
        var zm = new ZoneManager(7);
        var corners = new List<int>();
        int doors = 0, near = 0;
        string[] lit = { "Innkeeper", "Hall", WorkHouses.Barracks, WorkHouses.Castle, "Watchtower" };
        foreach (var z in zm.Villages.Select(v => zm.SettlementAt(v.x, v.y)!).SelectMany(s => s.Zones.Where(z => !s.Markets.Contains(z))))
        {
            var (zone, plan) = (zm.GetZone(z.x, z.y, Zone.SurfaceZ), VillagePlan.Of(zm, z.x, z.y));
            var lamps = zone.AllObjects().Where(o => o.Blueprint == "TorchSconce" && !zone.ObjectsAt(o.X, o.Y).Any(f => f.Blueprint == "WoodFloor")).ToList();
            var houses = plan.Houses.Where(h => lit.Contains(h.Use)).ToList();
            Assert.InRange(lamps.Count, 2 + houses.Count, 4 + houses.Count);
            Assert.Equal(lamps.Count, lamps.Select(o => (o.X, o.Y)).Distinct().Count());
            // 一般住家與露天的房子裡沒有
            Assert.All(lamps, o => Assert.Null(plan.HouseAt(o.X, o.Y)));
            corners.Add(lamps.Count - houses.Count);
            Assert.All(lamps, o => Assert.False(ZoneBuilder.IsRoad(zone, o.X, o.Y)));
            Assert.All(lamps, o => Assert.DoesNotContain(plan.Doors, d => Math.Abs(d.x - o.X) + Math.Abs(d.y - o.Y) <= 1));
            Assert.All(lamps, o => Assert.Equal(Factions.OfVillage(zm.HomeOf(z.x, z.y)!.Value.x, zm.HomeOf(z.x, z.y)!.Value.y), o.Owner));
            foreach (var h in houses)
            {
                var door = plan.Doors.First(d => h.OnWall(d.x, d.y));
                doors++;
                if (lamps.Any(o => Math.Max(Math.Abs(o.X - door.x), Math.Abs(o.Y - door.y)) <= 3)) near++;
            }
        }
        Assert.True(corners.Average() > 3.5, $"{corners.Average()}");
        Assert.True(near >= doors * 0.95, $"{near}/{doors}");
    }

    [Fact]
    public void 屋裡放一到兩盞_不擋路()
    {
        foreach (var seed in new[] { 3, 4, 5 })
        {
            var g = new GameState(seed);
            var lamps = g.Zone.AllObjects().Where(o => o.Blueprint == "TorchSconce").ToList();
            var houses = VillageBuilder.Rooms(g.Zone, elders: true).Count;
            Assert.All(lamps, l => Assert.False(l.GetPart<Physics>()!.Solid || l.GetPart<Physics>()!.Takeable));
            var indoors = lamps.Count(l => g.Zone.ObjectsAt(l.X, l.Y).Any(o => o.Blueprint == "WoodFloor"));
            Assert.InRange(indoors, houses, houses * 2);
        }
    }

    [Fact]
    public void 商人固定有四支火把()
    {
        var g = new GameState(3);
        var merchant = g.Zone.Creatures.Single(o => o.Blueprint == "Merchant");
        Assert.True(merchant.GetPart<Inventory>()!.Objects.Where(o => o.Blueprint == "Torch").Sum(o => o.Count) >= 4);
    }

    // 使用者定：白天自己點著的不自動熄，打人才點得著；熄掉、過了一夜就照平常
    [Fact]
    public void 白天自己點著的火把不會自動熄_熄掉或過了一夜照平常()
    {
        var g = new GameState(1, openField: true);
        Assert.True(g.Options.AutoTorch && g.Now.IsDay && g.Zone.Z == Zone.SurfaceZ);
        var torch = GameObjectFactory.Create("Torch");
        g.Bag.Add(torch);
        Assert.True(g.Equip(torch, Body.Slots.Single(s => s.Id == "LeftHand")));
        g.Wait();
        var part = torch.GetPart<Torch>()!;
        Assert.False(part.Lit);
        g.Perform(torch, Torch.LightIt);
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.True(part.Lit);
        // 存讀檔還是點著
        var back = ConditionTests.Reload(g);
        back.Wait();
        Assert.True(back.Body.In("LeftHand")!.GetPart<Torch>()!.Lit);
        g.Perform(torch, Torch.PutOut);
        g.Wait();
        Assert.False(part.Lit);

        g.Perform(torch, Torch.LightIt);
        void To(bool day)
        {
            while (g.Now.IsDay != day) g.Actions.Segments += 10 * ActionManager.SegmentsPerTurn;
        }
        To(day: false);
        g.Wait();
        Assert.True(part.Lit);
        To(day: true);
        g.Wait();
        g.Wait();
        Assert.False(part.Lit);
    }
}
