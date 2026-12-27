using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 飢渴、喝水、吃東西、營火、井與水池
public class SustenanceTests
{
    public SustenanceTests() => TestData.Load();

    private static (GameState g, Stomach s) Quiet()
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.Creatures.Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return (g, g.Player.GetPart<Stomach>()!);
    }

    [Fact]
    public void 身邊空地可以直接生營火_不能重疊或隔空放()
    {
        var (g, _) = Quiet();
        int x = g.Player.X, y = g.Player.Y;
        Assert.False(g.MakeCamp(x + 2, y));
        Assert.False(g.MakeCamp(x, y));
        var at = (from dx in Enumerable.Range(-1, 3)
                  from dy in Enumerable.Range(-1, 3)
                  where g.CanCampAt(x + dx, y + dy)
                  select (X: x + dx, Y: y + dy)).First();
        Assert.True(g.MakeCamp(at.X, at.Y));
        Assert.False(g.MakeCamp(at.X, at.Y));
        Assert.Single(g.Zone.ObjectsAt(at.X, at.Y), o => o.HasPart<Campfire>());
    }

    private static void Turns(GameState g, int n) { for (var i = 0; i < n; i++) g.Wait(); }

    private static GameObject Give(GameState g, string blueprint) => g.Bag.Add(GameObjectFactory.Create(blueprint));

    private static List<LiquidVolume> Skins(GameState g) => g.Bag.Objects.Select(o => o.GetPart<LiquidVolume>()).OfType<LiquidVolume>().ToList();

    [Fact]
    public void 開局全滿_每回合各扣二十_帶一個半滿的水袋()
    {
        var (g, s) = Quiet();
        Assert.Equal((50000, 50000), (s.Food, s.Water));
        Assert.Equal(new[] { 32 }, Skins(g).Select(v => v.Volume).Order());
        Turns(g, 1);
        Assert.Equal((49980, 49980), (s.Food, s.Water));
        g.Player.GetStat(Stats.Speed)!.Bonus = -10;
        Turns(g, 1);
        Assert.Equal(49962, s.Food);
    }

    [Theory]
    [InlineData(25001, FoodStage.Sated)]
    [InlineData(25000, FoodStage.Hungry)]
    [InlineData(1, FoodStage.Hungry)]
    [InlineData(0, FoodStage.Famished)]
    public void 飽食的分階(int food, FoodStage stage) => Assert.Equal(stage, new Stomach { Food = food }.FoodStage);

    [Theory]
    [InlineData(0, WaterStage.Dehydrated)]
    [InlineData(10000, WaterStage.Parched)]
    [InlineData(20000, WaterStage.Thirsty)]
    [InlineData(30000, WaterStage.Quenched)]
    [InlineData(30001, WaterStage.Tumescent)]
    public void 水分的分階(int water, WaterStage stage) => Assert.Equal(stage, new Stomach { Water = water }.WaterStage);

    [Fact]
    public void 極餓變慢_停下等待_不能去世界地圖_吃飽就好()
    {
        var (g, s) = Quiet();
        s.Food = 40;
        Assert.True(g.StartWait(50));
        for (var i = 0; i < 10 && g.TickAuto(); i++) { }
        Assert.False(g.AutoRunning);
        Assert.Equal(90, g.Player.Stat(Stats.Speed));
        Assert.Equal("極餓", g.Warnings.Dequeue().Title);
        Assert.False(g.EnterWorldMap());
        s.AddFood(Stomach.Max);
        Assert.Equal(100, g.Player.Stat(Stats.Speed));
        Assert.True(g.EnterWorldMap());
    }

    [Fact]
    public void 渴了自動喝剩最少的那袋_不花時間_封口的和關掉選項就不喝()
    {
        var (g, s) = Quiet();
        Give(g, "HalfFullWaterskin");
        var skins = Skins(g).Where(v => v.Volume > 0).ToList();
        (skins[0].Volume, skins[1].Volume, skins[1].Sealed) = (10, 5, true);
        s.Water = 20010;
        Turns(g, 1);
        Assert.Equal(29990, s.Water);
        Assert.Equal((9, 5), (skins[0].Volume, skins[1].Volume));
        g.Options.AutoDrink = false;
        s.Water = 100;
        Turns(g, 1);
        Assert.Equal(80, s.Water);
    }

    [Fact]
    public void 沒水會脫水_不回血_不能休息_最後渴死()
    {
        var (g, s) = Quiet();
        g.Bag.Objects.RemoveAll(o => o.HasPart<LiquidVolume>());
        s.Water = 20;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 3;
        Turns(g, 1);
        Assert.Equal("脫水", g.Warnings.Dequeue().Title);
        Assert.False(g.StartRest());
        for (var i = 0; i < 2000 && !g.PlayerDead; i++) g.Wait();
        Assert.True(g.PlayerDead);
        Assert.Equal("渴死", g.DeathCause);
    }

    [Fact]
    public void 趕路不扣飽食_扣水分_下來最多剩一半()
    {
        var (g, s) = Quiet();
        g.CanGetLost = false;
        Assert.True(g.EnterWorldMap());
        var (food, water) = (s.Food, s.Water);
        g.PlayerStep(1, 0);
        Assert.Equal(food, s.Food);
        Assert.InRange(water - s.Water, 5900, 6100);
        g.LeaveWorldMap();
        Assert.Equal(25000, s.Food);
        // 上去沒走動就下來，不受影響
        var (h, t) = Quiet();
        h.EnterWorldMap();
        h.LeaveWorldMap();
        Assert.True(t.Food > 49000);
    }

    [Fact]
    public void 吃東西_點心正餐_生的會生病_屍體極餓才肯吃()
    {
        var (g, s) = Quiet();
        g.Options.AutoDrink = false;
        (s.Food, s.Water) = (1000, 1000);
        var bananas = GameObjectFactory.Create("Banana");
        bananas.GetPart<Stacker>()!.Count = 3;
        bananas = g.Bag.Add(bananas);
        g.Perform(bananas, Food.Eat);
        Assert.Equal(2, bananas.Count);
        Assert.Equal((1180, 1230), (s.Food, s.Water));
        var fish = Give(g, "FishMeat");
        g.Perform(fish, Food.Eat);
        Assert.DoesNotContain(fish, g.Bag.Objects);
        Assert.Equal(FoodStage.Sated, s.FoodStage);
        Assert.InRange(g.Player.GetEffect<IllEffect>()!.Duration, 99, 100);
        var corpse = Give(g, "Corpse");
        g.Perform(corpse, Food.Eat);
        Assert.Contains(corpse, g.Bag.Objects);
        s.AddFood(-Stomach.Max);
        g.Perform(corpse, Food.Eat);
        Assert.DoesNotContain(corpse, g.Bag.Objects);
        Assert.Equal(FoodStage.Sated, s.FoodStage);
    }

    [Fact]
    public void 打倒動物切肉_烤熟吃了不生病_哥布林切不到()
    {
        var (g, s) = Quiet();
        GameObject Kill(string blueprint)
        {
            var foe = GameObjectFactory.Create(blueprint);
            foe.GetPart<Corpse>()!.Chance = 100;
            g.Zone.Add(foe, g.Player.X, g.Player.Y + 1);
            Damage.Deal(foe, 1000);
            return g.Zone.ObjectsAt(g.Player.X, g.Player.Y + 1).Single(o => o.HasTag("Corpse"));
        }
        var goblin = Kill("Goblin");
        Assert.DoesNotContain(g.ActionsFor(goblin), a => a.Command == Butcherable.Butcher);
        g.Zone.Remove(goblin);
        for (var i = 0; i < 2; i++)
        {
            var wolf = Kill("Wolf");
            g.Perform(wolf, Butcherable.Butcher);
            Assert.Null(wolf.Zone);
        }
        var raw = g.Bag.Objects.Single(o => o.Blueprint == "WolfMeat");
        Assert.Equal(("狼肉", 2, 2L), (raw.BaseName, raw.Count, g.TurnsSurvived)); // R25：成年野獸一份
        var fire = GameObjectFactory.Create("Campfire");
        g.Zone.Add(fire, g.Player.X, g.Player.Y);
        g.Perform(fire, Campfire.Roast);
        var cooked = g.Bag.Objects.Single(o => o.HasPart<Food>());
        Assert.Equal(("烤狼肉", 2, 3L), (cooked.BaseName, cooked.Count, g.TurnsSurvived));
        s.Food = 100;
        g.Perform(cooked, Food.Eat);
        Assert.False(g.Player.HasEffect<IllEffect>());
        Assert.Equal(FoodStage.Sated, s.FoodStage);
        Assert.DoesNotContain(g.ActionsFor(fire), a => a.Command == Campfire.Roast);
    }

    [Fact]
    public void 每種肉都有熟的_熟的不會再烤()
    {
        foreach (var name in GameObjectFactory.Names.Where(n => GameObjectFactory.Create(n).GetPart<Food>() is { Roasted.Length: > 0 }).ToList())
        {
            var cooked = GameObjectFactory.Create(GameObjectFactory.Create(name).GetPart<Food>()!.Roasted).GetPart<Food>()!;
            Assert.Equal((false, "", "Meal"), (cooked.IllOnEat, cooked.Roasted, cooked.Satiation));
        }
        foreach (var name in GameObjectFactory.Names)
            if (GameObjectFactory.Create(name).GetPart<Corpse>() is { Meat: { Length: > 0 } meat }) Assert.True(GameObjectFactory.Has(meat), meat);
    }

    [Fact]
    public void 營火煮飯不花時間_飽了最多三次_有敵人不行()
    {
        var (g, s) = Quiet();
        var fire = GameObjectFactory.Create("Campfire");
        g.Zone.Add(fire, g.Player.X, g.Player.Y);
        s.Food = 10;
        g.Perform(fire, Campfire.Cook);
        Assert.True(s.Food == Stomach.Max && g.TurnsSurvived == 0);
        s.CookCount = 3;
        s.Food = 30000;
        g.Perform(fire, Campfire.Cook);
        Assert.Equal(30000, s.Food);
        s.AddFood(-10000);
        Assert.Equal(0, s.CookCount);
        g.Zone.Add(GameObjectFactory.Create("Wolf"), g.Player.X + 3, g.Player.Y);
        g.Perform(fire, Campfire.Cook);
        Assert.Equal(20000, s.Food);
    }

    [Fact]
    public void 好吃的一餐七種都有作用_變餓就退回()
    {
        var (g, s) = Quiet();
        var me = g.Player;
        int[] All() => new[] { Stats.Hitpoints, Stats.Perception, Stats.MoveSpeed, Stats.Speed, Stats.Strength }.Select(x => me.Stat(x)).Append(me.ToHitFromEffects).ToArray();
        var plain = All();
        foreach (var which in Enum.GetValues<MealBonus>())
        {
            s.Food = Stomach.Max;
            me.ApplyEffect(new MealEffect { Which = which, Duration = Effect.Indefinite });
            if (which != MealBonus.Healing) Assert.NotEqual(plain, All());
            s.AddFood(-30000);
            Assert.False(me.HasEffect<MealEffect>());
            Assert.Equal(plain, All());
        }
        // 重傷時生命加成消失也不會死
        me.ApplyEffect(new MealEffect { Which = MealBonus.Hitpoints, Duration = Effect.Indefinite });
        var hp = me.GetStat(Stats.Hitpoints)!;
        hp.Penalty = hp.BaseValue - 1;
        me.RemoveEffect(me.GetEffect<MealEffect>()!);
        Assert.Equal(1, hp.Value);
    }

    [Fact]
    public void 住宅區沒有井和營火_井裝得滿_用不完()
    {
        var (g, s) = Quiet();
        Assert.DoesNotContain(g.Zone.AllObjects(), o => o.Blueprint == "Campfire");
        Assert.DoesNotContain(g.Zone.AllObjects(), o => o.Blueprint == "Well");
        var well = GameObjectFactory.Create("Well");
        g.Zone.Add(well, g.Player.X + 1, g.Player.Y);
        var beside = new[] { (x: well.X + 1, y: well.Y), (x: well.X - 1, y: well.Y), (x: well.X, y: well.Y + 1), (x: well.X, y: well.Y - 1) }.First(p => g.Zone.CanEnter(g.Player, p.x, p.y));
        g.Zone.TryMove(g.Player, beside.x, beside.y);
        g.Perform(well, LiquidVolume.Collect);
        Assert.All(Skins(g), v => Assert.Equal(64, v.Volume));
        Assert.All(Skins(g), v => Assert.True(v.IsPure("Water")));
        g.PourLiquid(Skins(g)[0], well.GetPart<LiquidVolume>()!, 10);
        Assert.Equal((64, 1000, "井"), (Skins(g)[0].Volume, well.GetPart<LiquidVolume>()!.Volume, well.BaseName));
        g.Options.AutoDrink = false;
        s.Water = 0;
        g.Perform(well, LiquidVolume.Drink);
        Assert.Equal(9980, s.Water);
    }

    [Theory]
    [InlineData("ShallowWater")]
    [InlineData("WaterWeed")]
    [InlineData("Water")]
    public void 河湖的水裝得滿_喝得到_用不完(string blueprint)
    {
        var (g, s) = Quiet();
        var water = GameObjectFactory.Create(blueprint);
        g.Zone.Add(water, g.Player.X, g.Player.Y + 1);
        Assert.True(g.Zone.CanEnter(g.Player, water.X, water.Y));
        g.Options.AutoDrink = false;
        s.Water = 1000;
        g.Perform(water, LiquidVolume.Drink);
        Assert.Equal(10980, s.Water);
        g.Perform(water, LiquidVolume.Collect);
        Assert.All(Skins(g), v => Assert.Equal(64, v.Volume));
        Assert.Same(g.Zone, water.Zone);
    }

    [Fact]
    public void 沼澤一定有水池_放著不會乾()
    {
        var world = new ZoneManager(11);
        var (x, y) = (from a in Enumerable.Range(0, ZoneManager.WorldWidth) from b in Enumerable.Range(0, ZoneManager.WorldHeight)
            where world.TerrainAt(a, b) == "WorldMarsh" && !world.IsVillage(a, b) select (a, b)).First();
        var pools = world.GetZone(x, y, Zone.SurfaceZ).AllObjects().Where(o => o.Blueprint == "WaterPool500").ToList();
        Assert.InRange(pools.Count, 1, 3);
        var e = EndTurnEvent.FromPool();
        e.Rng = new Random(1);
        for (var i = 0; i < 200; i++) pools[0].FireEvent(e);
        e.Return();
        Assert.Equal(500, pools[0].GetPart<LiquidVolume>()!.Volume);
    }

    [Fact]
    public void 飢渴與水袋跟著存檔()
    {
        var (g, s) = Quiet();
        (s.Food, s.Water, s.CookCount) = (12345, 23456, 2);
        Skins(g).First(v => v.Volume == 32).Volume = 7;
        var back = ConditionTests.Reload(g);
        var t = back.Player.GetPart<Stomach>()!;
        Assert.Equal((12345, 23456, 2), (t.Food, t.Water, t.CookCount));
        Assert.Equal(new[] { 7 }, Skins(back).Select(v => v.Volume).Order());
    }
}
