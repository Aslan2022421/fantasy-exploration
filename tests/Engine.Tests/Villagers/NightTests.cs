using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 晚上的作息（GameState.Nights）、每人一張床（VillageBuilder.AssignBeds）、旅店二樓（InnUpstairs）
public class NightTests
{
    public NightTests() => TestData.Load();

    private static int Turns(GameState g, int hour) => (hour * Calendar.TurnsPerHour - g.Now.TurnOfDay + Calendar.TurnsPerDay) % Calendar.TurnsPerDay;

    // 等到幾點：時間照跑，冒險者站著不動
    private static void Until(GameState g, int hour)
    {
        for (var i = Turns(g, hour); i > 0; i--) g.Wait();
    }

    private static GameState Home(int seed)
    {
        var g = new GameState(seed);
        TestData.NeverTired(g);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        return g;
    }

    private static List<GameObject> Folk(GameState g) => g.World.Zones.Values.Where(z => (z.WX, z.WY) == (g.Zone.WX, g.Zone.WY))
        .SelectMany(z => z.Creatures).Where(o => o.HasPart<Talker>() && !o.IsDead).ToList();

    [Fact]
    public void 每個人都有自己的床_店家睡店裡_老闆與夜班的睡二樓()
    {
        foreach (var seed in new[] { 7, 8 })
        {
            var zm = new ZoneManager(seed);
            foreach (var v in zm.Villages.Take(12))
            {
                var (zone, plan) = (zm.GetZone(v.x, v.y, Zone.SurfaceZ), VillagePlan.Of(zm, v.x, v.y));
                var folk = zone.Creatures.Where(o => o.HasPart<Talker>()).ToList();
                var beds = folk.Select(o => o.GetPart<Brain>()!).Select(b => (b.BedX, b.BedY, b.BedUp)).ToList();
                Assert.All(beds, b => Assert.True(b.BedX >= 0));
                Assert.Equal(beds.Count, beds.Distinct().Count());
                foreach (var o in folk)
                {
                    var b = o.GetPart<Brain>()!;
                    var level = b.BedUp ? zm.GetZone(v.x, v.y, InnUpstairs.Z) : zone;
                    Assert.Contains(level.ObjectsAt(b.BedX, b.BedY), t => t.HasPart<Bed>() && t.HasTag(VillageBuilder.TakenBed));
                    Assert.Equal(VillageBuilder.IsInnStaff(o), b.BedUp);
                    if (o.IsTrader && plan.HouseOf(o.Blueprint) is { } shop) Assert.True(shop.Covers(b.BedX, b.BedY));
                    if (o.Blueprint == "VillageElder") Assert.True(plan.LeaderHouse.Covers(b.BedX, b.BedY));
                }
            }
        }
    }

    [Fact]
    public void 晚上十點睡自己的床_五點起來_老闆上樓又下樓()
    {
        var g = Home(1);
        Until(g, 21);
        Assert.DoesNotContain(Folk(g), o => o.HasEffect<AsleepEffect>());
        Until(g, 0);
        Assert.All(Folk(g).Where(o => o.Blueprint != "InnClerk"), o =>
        {
            var b = o.GetPart<Brain>()!;
            Assert.True(o.HasEffect<AsleepEffect>(), o.Name);
            Assert.Equal((b.BedX, b.BedY, b.BedUp), (o.X, o.Y, o.Zone!.Z == InnUpstairs.Z));
        });
        // 睡到一半存檔，照樣睡、照樣起床
        g = ConditionTests.Reload(g);
        Until(g, 4);
        Assert.All(Folk(g), o => Assert.Equal(o.Blueprint != "InnClerk", o.HasEffect<AsleepEffect>()));
        Until(g, 7);
        Assert.All(Folk(g), o => Assert.Equal(o.Blueprint == "InnClerk", o.HasEffect<AsleepEffect>()));
        Assert.Equal(Zone.SurfaceZ, Folk(g).Single(o => o.Blueprint == "Innkeeper").Zone!.Z);
    }

    [Fact]
    public void 半夜才走進聚落_大家已經在床上_衛兵守夜的醒著()
    {
        var g = Home(1);
        Until(g, 1);
        var s = g.World.Villages.Select(v => g.World.SettlementAt(v.x, v.y)!).First(s => s.Size == SettlementSize.Large);
        var at = s.Zones.First(z => WorkHouses.Civic(g.World, z.x, z.y).Contains(WorkHouses.Castle));
        g.GoTo(at.x, at.y);
        Assert.All(Folk(g), o => Assert.Equal(!o.GetPart<Brain>()!.NightWatch, o.HasEffect<AsleepEffect>()));
        Assert.Equal(WorkHouses.NightGuards, Folk(g).Count(o => o.GetPart<Brain>()!.NightWatch));
        // 早上換班
        Until(g, 9);
        Assert.All(Folk(g).Where(o => o.Blueprint == WorkHouses.Guard), o => Assert.Equal(o.GetPart<Brain>()!.NightWatch, o.HasEffect<AsleepEffect>()));
        Until(g, 15);
        Assert.DoesNotContain(Folk(g), o => o.HasEffect<AsleepEffect>());
    }

    // 樓上的客床與樓下的樓梯；冒險者走上去、睡客床、走下來，樓上屋外走不出去
    [Fact]
    public void 冒險者上二樓睡客房()
    {
        var g = Home(1);
        var stairs = g.Zone.AllObjects().Single(o => o.HasPart<StairsUp>());
        g.Zone.TryMove(g.Player, stairs.X, stairs.Y);
        Assert.True(g.Climb(down: false));
        Assert.Equal((InnUpstairs.Z, stairs.X, stairs.Y), (g.Zone.Z, g.Player.X, g.Player.Y));
        Assert.Equal("旅店，二樓", g.Zone.Location);
        // 白天亮著
        Assert.True(g.Visible.Cast<bool>().Count(v => v) > 5);
        Assert.False(g.Climb(down: false));
        var beds = g.Zone.AllObjects().Where(o => o.Blueprint == "InnBed").ToList();
        Assert.Equal(3, beds.Count);
        var reach = ZoneBuilder.Reachable(g.Zone, g.Player.X, g.Player.Y);
        Assert.False(reach[0, 0]);
        g.Zone.TryMove(g.Player, beds[0].X, beds[0].Y);
        Assert.True(g.Sleep(beds[0], 150));
        while (g.AutoRunning) g.TickAuto();
        g.Zone.TryMove(g.Player, stairs.X, stairs.Y);
        Assert.True(g.Climb(down: true));
        Assert.Equal(Zone.SurfaceZ, g.Zone.Z);
    }

    // ---- 租床 ----

    private static Conversation Ask(GameState g, string id, string who = "Innkeeper")
    {
        var c = new Conversation(g, Folk(g).Single(o => o.Blueprint == who));
        return Pick(c, id);
    }

    // 說的是哪一句，{when} 換成什麼都算
    private static bool Said(string id, string text) => Speech.Raw(id).Any(t => text.StartsWith(t.Split('{')[0]) && text.EndsWith(t.Split('}')[^1]));

    private static void Tire(Fatigue fatigue, int to) => fatigue.Recover(fatigue.Value - to);

    private static void SleepThrough(GameState g, GameObject bed, int turns)
    {
        Assert.True(g.Sleep(bed, turns));
        while (g.AutoRunning) g.TickAuto();
    }

    private static Conversation Pick(Conversation c, string id)
    {
        c.Options.Single(o => o.Label == Speech.Say(id, null)).Do();
        return c;
    }

    private static GameObject GuestBed(GameState g)
    {
        var stairs = g.Zone.AllObjects().Single(o => o.HasPart<StairsUp>());
        g.Zone.TryMove(g.Player, stairs.X, stairs.Y);
        Assert.True(g.Climb(down: false));
        var bed = g.Zone.AllObjects().First(o => o.Blueprint == "InnBed");
        g.Zone.TryMove(g.Player, bed.X, bed.Y);
        return bed;
    }

    [Fact]
    public void 付錢租一天_睡幾次都是長休_存讀檔還在_到期可以再租()
    {
        var g = new GameState(1);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var purse = GameObjectFactory.Create("Coin");
        purse.GetPart<Stacker>()!.Count = 20;
        g.Bag.Add(purse);
        var keeper = Folk(g).Single(o => o.Blueprint == "Innkeeper");
        var (mine, his) = (g.Coins, GameState.CoinsOf(keeper));
        Pick(Ask(g, "you.lodge"), "you.lodge.no");
        Assert.Equal(mine, g.Coins);
        Pick(Ask(g, "you.lodge"), "you.lodge.yes");
        Assert.Equal((mine - GameState.InnPrice, his + GameState.InnPrice), (g.Coins, GameState.CoinsOf(keeper)));
        // 付過了不會再收，說得出租到什麼時候
        var paid = Ask(g, "you.lodge").Text;
        Assert.True(Said("lodge.paid", paid), paid);
        Assert.Contains("明天早上六點半", paid);
        Assert.Equal(mine - GameState.InnPrice, g.Coins);
        var end = g.TurnsSurvived + GameState.InnTurns;

        g = ConditionTests.Reload(g);
        var bed = GuestBed(g);
        var fatigue = g.Player.GetPart<Fatigue>()!;
        for (var time = 0; time < 2; time++)
        {
            Assert.True(g.IsRented(bed));
            Assert.Contains("你租到", g.LodgingTextOf(bed));
            Tire(fatigue, 30000);
            var from = g.TurnsSurvived;
            SleepThrough(g, bed, 1);
            Assert.Equal(GameState.LongRestTurns, g.TurnsSurvived - from);
            Assert.True(fatigue.Value < 30000, $"{fatigue.Value}");
        }
        // 沒有另外的效果
        Assert.DoesNotContain(g.Player.Effects, e => e is CookedEffect);

        // 快到期才躺下也睡得完
        while (g.TurnsSurvived < end - 10) g.Wait();
        Tire(fatigue, 30000);
        SleepThrough(g, bed, 1);
        Assert.True(fatigue.Value < 30000);

        // 到期了，沒付錢的照舊：疲勞不恢復
        Assert.False(g.IsRented(bed));
        Assert.Contains("先跟老闆租", g.LodgingTextOf(bed));
        Tire(fatigue, 30000);
        SleepThrough(g, bed, 150);
        Assert.Equal(30000, fatigue.Value);
        // 可以再租
        Assert.True(Said("lodge.done", Pick(Ask(g, "you.lodge"), "you.lodge.yes").Text));
        Assert.True(g.IsRented(bed));
    }

    // 老闆去睡了，夜班的在櫃台：租得到床、買得到酒；早上換回來，貨不會變兩份
    [Fact]
    public void 整晚都有人在櫃台()
    {
        var g = Home(1);
        var purse = GameObjectFactory.Create("Coin");
        purse.GetPart<Stacker>()!.Count = 20;
        g.Bag.Add(purse);
        GameObject Staff(string who) => Folk(g).Single(o => o.Blueprint == who);
        int Mugs(string who) => Staff(who).GetPart<Inventory>()!.Objects.Where(o => o.HasPart<Mug>()).Sum(o => o.Count);
        var all = Mugs("Innkeeper");
        Assert.InRange(all, 8, 12);
        for (var i = 0; i < Calendar.TurnsPerDay; i++)
        {
            g.Wait();
            Assert.True(Folk(g).Any(o => VillageBuilder.IsInnStaff(o) && o.Zone!.Z == Zone.SurfaceZ && !o.HasEffect<AsleepEffect>()), g.Now.TimeText);
            Assert.Equal(all, Mugs("Innkeeper") + Mugs("InnClerk"));
            if (g.Now.TurnOfDay != 0) continue;
            Assert.Equal((0, all), (Mugs("Innkeeper"), Mugs("InnClerk")));
            var clerk = Staff("InnClerk");
            var (x, y) = GameState.Neighbors(clerk.X, clerk.Y).First(p => g.Zone.CanEnter(g.Player, p.x, p.y));
            g.Zone.TryMove(g.Player, x, y);
            Assert.True(g.CanTrade(clerk, out _));
            Assert.True(Said("lodge.done", Pick(Ask(g, "you.lodge", "InnClerk"), "you.lodge.yes").Text));
        }
        Until(g, 8);
        Assert.Equal((all, 0), (Mugs("Innkeeper"), Mugs("InnClerk")));
    }

    // 二樓做出來之前就生成的旅店：沒有樓梯，不收錢
    [Fact]
    public void 沒有樓梯的旅店不租床()
    {
        var g = Home(1);
        Assert.True(g.RentsBeds(Folk(g).Single(o => o.Blueprint == "Innkeeper")));
        g.Zone.Remove(g.Zone.AllObjects().Single(o => o.HasPart<StairsUp>()));
        Assert.All(Folk(g), o => Assert.False(g.RentsBeds(o)));
    }

    [Fact]
    public void 租的床不算別人的_錢不夠租不到_只有旅店的人租()
    {
        var g = Home(1);
        foreach (var coin in g.Bag.Objects.Where(o => o.HasTag("Currency")).ToList()) g.Bag.Objects.Remove(coin);
        Assert.Equal(Speech.Say("lodge.poor", null), Pick(Ask(g, "you.lodge"), "you.lodge.yes").Text);
        Assert.All(Folk(g), o => Assert.Equal(VillageBuilder.IsInnStaff(o), g.RentsBeds(o)));
        var coins = GameObjectFactory.Create("Coin");
        coins.GetPart<Stacker>()!.Count = GameState.InnPrice;
        g.Bag.Add(coins);
        Pick(Ask(g, "you.lodge"), "you.lodge.yes");
        Assert.Equal(0, g.Coins);
        var bed = GuestBed(g);
        // 別人家的床與老闆的床不在內
        Assert.All(g.Zone.AllObjects().Where(o => o.HasPart<Bed>()), o => Assert.Equal(o.Blueprint == "InnBed", g.IsRented(o)));
        Assert.NotEqual("", bed.Owner);
    }

    // 冒險者在樓上待到半夜：樓下停著，老闆照樣上樓睡
    [Fact]
    public void 人在樓上時老闆也會上來睡()
    {
        var g = Home(1);
        Until(g, 20);
        var stairs = g.Zone.AllObjects().Single(o => o.HasPart<StairsUp>());
        g.Zone.TryMove(g.Player, stairs.X, stairs.Y);
        Assert.True(g.Climb(down: false));
        var bed = g.Zone.AllObjects().First(o => o.Blueprint == "InnBed");
        g.Zone.TryMove(g.Player, bed.X, bed.Y);
        Until(g, 0);
        var keeper = Folk(g).Single(o => o.Blueprint == "Innkeeper");
        Assert.Equal(g.Zone, keeper.Zone);
        Assert.True(keeper.HasEffect<AsleepEffect>());
        Until(g, 7);
        Assert.Equal(Zone.SurfaceZ, Folk(g).Single(o => o.Blueprint == "Innkeeper").Zone!.Z);
    }

    // 傍晚在屋外的村民拿著火把，進屋就收；半夜只剩守夜的衛兵；天亮沒有人拿
    [Fact]
    public void 天黑後在屋外的人拿著火把()
    {
        var g = Home(1);
        bool Outside(GameObject o) => o.Zone!.Z == Zone.SurfaceZ && !o.Zone.ObjectsAt(o.X, o.Y).Any(f => f.Blueprint == "WoodFloor");
        bool Holds(GameObject o) => o.HasEffect<TorchInHandEffect>();
        Assert.DoesNotContain(Folk(g), Holds);
        // 天一黑，大家從工作的地方走去旅店或回家
        while (g.Now.IsDay) g.Wait();
        g.Wait();
        var seen = 0;
        for (var i = 0; i < 100; i++)
        {
            g.Wait();
            seen += Folk(g).Count(Holds);
            // 這一回合之內剛進出門口的可以差一次
            Assert.True(Folk(g).Count(o => Holds(o) != Outside(o)) <= 2);
        }
        Assert.True(seen > 50, $"{seen}");
        var who = Folk(g).FirstOrDefault(Holds);
        if (who != null) Assert.True(Lighting.Compute(g.Zone, null)[who.X, who.Y] >= LightLevel.Light);
        Until(g, 1);
        Assert.DoesNotContain(Folk(g), Holds);
        var s = g.World.Villages.Select(v => g.World.SettlementAt(v.x, v.y)!).First(s => s.Size == SettlementSize.Large);
        var at = s.Zones.First(z => WorkHouses.Civic(g.World, z.x, z.y).Contains(WorkHouses.Castle));
        g.GoTo(at.x, at.y);
        Assert.All(Folk(g), o => Assert.Equal(o.GetPart<Brain>()!.NightWatch, Holds(o)));
        Until(g, 8);
        Assert.DoesNotContain(Folk(g), Holds);
    }

    // 叫醒後醒著 1 小時，存讀檔也一樣，之後回去睡
    [Theory]
    [InlineData("VillageElder")]
    [InlineData("Villager")]
    public void 半夜叫醒的人醒著一小時再回去睡(string blueprint)
    {
        var g = Home(1);
        Until(g, 23);
        var who = Folk(g).First(o => o.Blueprint == blueprint);
        Assert.True(who.HasEffect<AsleepEffect>());
        var (x, y) = GameState.Neighbors(who.X, who.Y).First(p => g.Zone.CanEnter(g.Player, p.x, p.y));
        g.Zone.TryMove(g.Player, x, y);
        g.Perform(who, AsleepEffect.Wake);
        for (var i = 0; i < 20; i++) g.Wait();
        Assert.True(g.CanTalk(who, out _));
        var id = who.Id;
        g = ConditionTests.Reload(g);
        who = Folk(g).First(o => o.Blueprint == blueprint && o.Id == id);
        for (var i = 0; i < GameState.AwakeTurns - 25; i++) g.Wait();
        Assert.False(who.HasEffect<AsleepEffect>());
        for (var i = 0; i < 30; i++) g.Wait();
        Assert.True(who.HasEffect<AsleepEffect>());
    }

    // 自己的床讓人佔了：不去睡，也不會卡住
    [Fact]
    public void 冒險者佔了村民的床()
    {
        var g = Home(2);
        Until(g, 21);
        var who = Folk(g).First(o => o.Blueprint == "Villager");
        var b = who.GetPart<Brain>()!;
        g.Zone.TryMove(g.Player, b.BedX, b.BedY);
        Until(g, 0);
        Assert.False(who.HasEffect<AsleepEffect>());
        // 醒著的只有旅店夜班的與床被佔了的（也可能是羊），在床邊等，不在外面走來走去
        foreach (var o in Folk(g).Where(o => !o.HasEffect<AsleepEffect>() && o.Blueprint != "InnClerk"))
        {
            var bed = o.GetPart<Brain>()!;
            Assert.Contains(g.Zone.ObjectsAt(bed.BedX, bed.BedY), t => t.IsCreature && t != o);
            Assert.True(Math.Max(Math.Abs(o.X - bed.BedX), Math.Abs(o.Y - bed.BedY)) <= 3, $"{o.X},{o.Y}");
        }
    }
}
