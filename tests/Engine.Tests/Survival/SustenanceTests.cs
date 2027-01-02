using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 喝水、吃東西、營火、井與水池（疲勞本身在 FatigueTests）
public class SustenanceTests
{
    public SustenanceTests() => TestData.Load();

    private static (GameState g, Fatigue f) Quiet()
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.Creatures.Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return (g, g.Player.GetPart<Fatigue>()!);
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
    public void 開局精力飽滿_帶一個半滿的水袋()
    {
        var (g, f) = Quiet();
        Assert.Equal(FatigueStage.Fresh, f.Stage);
        Assert.Equal(new[] { 32 }, Skins(g).Select(v => v.Volume).Order());
        // 沒有自動喝水
        f.Recover(-Fatigue.SevereAt);
        Turns(g, 1);
        Assert.Equal(new[] { 32 }, Skins(g).Select(v => v.Volume));
    }

    [Theory]
    [InlineData("Banana", false)]
    [InlineData("ColdBerry", false)]
    [InlineData("ReedRoot", false)]
    [InlineData("ColdBerryJam", false)]
    [InlineData("RoastFishMeat", false)]
    [InlineData("FishMeat", true)]
    public void 每種食物吃一份都恢復一千_生的會生病(string blueprint, bool ill)
    {
        var (g, f) = Quiet();
        f.Recover(-10000);
        var food = GameObjectFactory.Create(blueprint);
        food.GetPart<Stacker>()!.Count = 3;
        food = g.Bag.Add(food);
        g.Perform(food, Food.Eat);
        Assert.Equal((2, 9020), (food.Count, f.Value));
        Assert.Equal(ill, g.Player.HasEffect<IllEffect>());
        Assert.Contains("你現在精力充足。", string.Concat(g.Log));
    }

    [Fact]
    public void 屍體不能吃_照舊可以切肉()
    {
        foreach (var name in GameObjectFactory.Names)
        {
            var o = GameObjectFactory.Create(name);
            if (o.HasTag("Corpse")) Assert.False(o.HasPart<Food>(), name);
        }
    }

    [Fact]
    public void 打倒動物切肉_烤熟吃了不生病_哥布林切不到()
    {
        var (g, f) = Quiet();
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
        var raw = g.Bag.Objects.Single(o => o.Blueprint == "GameMeat");
        Assert.Equal(("野味", 2, 2L), (raw.BaseName, raw.Count, g.TurnsSurvived)); // R25：成年野獸一份
        var fire = GameObjectFactory.Create("Campfire");
        g.Zone.Add(fire, g.Player.X, g.Player.Y);
        g.Perform(fire, Campfire.Roast);
        var cooked = g.Bag.Objects.Single(o => o.HasPart<Food>());
        Assert.Equal(("烤野味", 2, 3L), (cooked.BaseName, cooked.Count, g.TurnsSurvived));
        g.Perform(cooked, Food.Eat);
        Assert.False(g.Player.HasEffect<IllEffect>());
        Assert.DoesNotContain(g.ActionsFor(fire), a => a.Command == Campfire.Roast);
    }

    [Fact]
    public void 每種肉都有熟的_熟的不會再烤()
    {
        foreach (var name in GameObjectFactory.Names.Where(n => GameObjectFactory.Create(n).GetPart<Food>() is { Roasted.Length: > 0 }).ToList())
        {
            var cooked = GameObjectFactory.Create(GameObjectFactory.Create(name).GetPart<Food>()!.Roasted).GetPart<Food>()!;
            Assert.Equal((false, ""), (cooked.IllOnEat, cooked.Roasted));
        }
        foreach (var name in GameObjectFactory.Names)
            if (GameObjectFactory.Create(name).GetPart<Corpse>() is { Meat: { Length: > 0 } meat }) Assert.True(GameObjectFactory.Has(meat), meat);
    }

    [Fact]
    public void 好吃的一餐七種都有作用_明顯疲勞就退回()
    {
        var (g, f) = Quiet();
        var me = g.Player;
        int[] All() => new[] { Stats.Hitpoints, Stats.Perception, Stats.MoveSpeed, Stats.Speed, Stats.Strength }.Select(x => me.Stat(x)).Append(me.ToHitFromEffects).ToArray();
        var plain = All();
        foreach (var which in Enum.GetValues<MealBonus>())
        {
            f.Recover(Fatigue.Max);
            me.ApplyEffect(new MealEffect { Which = which, Duration = Effect.Indefinite });
            if (which != MealBonus.Healing) Assert.NotEqual(plain, All());
            f.Recover(-Fatigue.ObviousAt);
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
        var (g, f) = Quiet();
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
        f.Recover(Fatigue.Max);
        f.Recover(-10000);
        g.Perform(well, LiquidVolume.Drink);
        Assert.Equal(9020, f.Value);
    }

    [Theory]
    [InlineData("ShallowWater")]
    [InlineData("WaterWeed")]
    [InlineData("Water")]
    public void 河湖的水裝得滿_喝得到_用不完(string blueprint)
    {
        var (g, f) = Quiet();
        var water = GameObjectFactory.Create(blueprint);
        g.Zone.Add(water, g.Player.X, g.Player.Y + 1);
        Assert.True(g.Zone.CanEnter(g.Player, water.X, water.Y));
        f.Recover(-10000);
        g.Perform(water, LiquidVolume.Drink);
        Assert.Equal(9020, f.Value);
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

}
