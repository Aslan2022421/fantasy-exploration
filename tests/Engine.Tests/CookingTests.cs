using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 在營火選材料煮（Cooking、Ingredient、IngredientMealEffect）
public class CookingTests
{
    public CookingTests() => TestData.Load();

    private static (GameState g, GameObject fire, Stomach s) ByFire()
    {
        var g = ConditionTests.Field();
        g.Bag.Objects.RemoveAll(o => o.HasPart<Food>());
        var fire = GameObjectFactory.Create("Campfire");
        g.Zone.Add(fire, g.Player.X, g.Player.Y);
        var s = g.Player.GetPart<Stomach>() ?? g.Player.AddPart(new Stomach());
        s.Food = 100;
        return (g, fire, s);
    }

    private static GameObject Give(GameState g, string blueprint, int count = 3)
    {
        var o = GameObjectFactory.Create(blueprint);
        o.GetPart<Stacker>()!.Count = count;
        g.Bag.Add(o);
        return o;
    }

    private static IngredientMealEffect Meal(GameState g) => g.Player.GetEffect<IngredientMealEffect>()!;

    // 先把好吃的那一成拿掉，數字才對得準
    private static void NoTasty(GameState g) => g.Player.RemoveEffects(e => e is MealEffect);

    [Fact]
    public void 身上有材料時營火先問放什麼_沒有就直接煮()
    {
        var (g, fire, _) = ByFire();
        Assert.Equal(Campfire.Cook, g.UseOf(fire)!.Command);
        Give(g, "BoarMeat");
        Assert.Equal(Campfire.Cook, g.UseOf(fire)!.Command);
        Give(g, "BoarJerky");
        Assert.Equal(Campfire.CookWith, g.UseOf(fire)!.Command);
        Assert.Contains(g.ActionsFor(fire), a => a.Command == Campfire.Cook);
    }

    [Theory]
    [InlineData("BoarJerky")]
    [InlineData("GoatJerky")]
    [InlineData("PickledFish")]
    public void 肉乾與醃魚加生命上限十到十五趴_變餓退回(string blueprint)
    {
        var seen = new HashSet<int>();
        var (g, _, s) = ByFire();
        var before = g.Player.GetStat(Stats.Hitpoints)!.BaseValue;
        var turn = g.TurnsSurvived;
        for (var i = 0; i < 60; i++)
        {
            g.Bag.Objects.RemoveAll(o => o.HasPart<Ingredient>());
            var jerky = Give(g, blueprint);
            g.Log.Clear();
            Cooking.Cook(g, new[] { jerky });
            NoTasty(g);
            Assert.Equal(2, jerky.Count);
            Assert.Equal((Stomach.Max, turn), (s.Food, g.TurnsSurvived));
            var meal = Meal(g);
            seen.Add(meal.HitpointsPercent);
            Assert.InRange(meal.HitpointsPercent, 10, 15);
            if (g.Log[^1].Contains("特別好吃")) { s.AddFood(-30000); continue; }
            Assert.Equal(before + meal.Hitpoints, g.Player.GetStat(Stats.Hitpoints)!.BaseValue);
            Assert.Equal((int)Math.Ceiling(before * meal.HitpointsPercent / 100.0), meal.Hitpoints);
            Assert.Contains($"生命上限 +{meal.HitpointsPercent}%", string.Join("", g.Log));
            s.AddFood(-30000);
            Assert.False(g.Player.HasEffect<IngredientMealEffect>());
            Assert.Equal(before, g.Player.GetStat(Stats.Hitpoints)!.BaseValue);
        }
        Assert.True(seen.Count >= 4);
    }

    [Fact]
    public void 漿果醬給回血或抵抗流血其中一種_真的有作用()
    {
        var (healing, bleeding) = (0, 0);
        var (g, _, s) = ByFire();
        var jam = Give(g, "ColdBerryJam", 100);
        for (var i = 0; i < 60; i++)
        {
            s.CookCount = 0;
            Cooking.Cook(g, new[] { jam });
            NoTasty(g);
            var meal = Meal(g);
            Assert.True(meal.Healing > 0 != meal.BleedingSave > 0);
            if (meal.Healing > 0) { healing++; Assert.InRange(meal.Healing, 10, 15); }
            else { bleeding++; Assert.InRange(meal.BleedingSave, 8, 12); }
        }
        Assert.True(healing > 10 && bleeding > 10, $"{healing} {bleeding}");

        var me = g.Player;
        me.RemoveEffects(e => e is CookedEffect);
        int Regen()
        {
            var part = me.GetPart<NaturalHealing>()!;
            (part.HitCounter, part.RegenCounter) = (0, 0);
            var e = BeginTakeActionEvent.FromPool();
            part.HandleEvent(e);
            e.Return();
            return part.RegenCounter;
        }
        int Saves()
        {
            var rng = new Random(4);
            return Enumerable.Range(0, 400).Count(_ => SavingThrow.Make(me, Stats.Toughness, 20, rng, vs: "Bleeding"));
        }
        var (plain, saves) = (Regen(), Saves());
        me.ApplyEffect(new IngredientMealEffect { Healing = 15, BleedingSave = 10, Duration = Effect.Indefinite });
        Assert.Equal((plain * 115 + 99) / 100, Regen());
        Assert.True(Saves() > saves + 100);
    }

    [Fact]
    public void 蘆葦根束讓口渴減半_飽食照扣()
    {
        var (g, _, s) = ByFire();
        Cooking.Cook(g, new[] { Give(g, "ReedRootSheaf") });
        NoTasty(g);
        g.Options.AutoDrink = false;
        (s.Water, s.Food) = (30000, 50000);
        g.Wait();
        Assert.Equal((30000 - 10, 50000 - 20), (s.Water, s.Food));
        g.Player.RemoveEffects(e => e is CookedEffect);
        g.Wait();
        Assert.Equal(30000 - 30, s.Water);
    }

    [Fact]
    public void 兩種材料兩種效果都有_最多兩種_同一種效果只算一次()
    {
        var (g, _, _) = ByFire();
        var (jerky, sheaf, jam, fish) = (Give(g, "BoarJerky"), Give(g, "ReedRootSheaf"), Give(g, "ColdBerryJam"), Give(g, "PickledFish"));
        Cooking.Cook(g, new[] { jerky, sheaf, jam });
        Assert.True(Meal(g).HitpointsPercent > 0 && Meal(g).LessThirst);
        Assert.Equal((0, 0), (Meal(g).Healing, Meal(g).BleedingSave));
        Assert.Equal((2, 2, 3), (jerky.Count, sheaf.Count, jam.Count));
        // 下一餐換掉，不疊
        var before = g.Player.GetStat(Stats.Hitpoints)!.BaseValue - Meal(g).Hitpoints;
        g.Player.GetPart<Stomach>()!.CookCount = 0;
        Cooking.Cook(g, new[] { jerky, fish });
        NoTasty(g);
        Assert.False(Meal(g).LessThirst);
        Assert.InRange(Meal(g).HitpointsPercent, 10, 15);
        Assert.InRange(g.Player.GetStat(Stats.Hitpoints)!.BaseValue, before - 1, before * 1.3);
        Assert.Single(g.Player.Effects.OfType<IngredientMealEffect>());
        Assert.Equal((1, 2), (jerky.Count, fish.Count));
    }

    [Fact]
    public void 不能煮的時候材料不會用掉_香蕉乾沒有效果()
    {
        var (g, _, s) = ByFire();
        var jerky = Give(g, "BoarJerky");
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 3, g.Player.Y);
        Cooking.Cook(g, new[] { jerky });
        Assert.Contains("附近有敵人，不能煮東西。", g.Log);
        g.Zone.Remove(wolf);
        (s.Food, s.CookCount) = (40000, Cooking.MealsWhileSated);
        Cooking.Cook(g, new[] { jerky });
        Assert.Contains("你不餓，只是烤火休息。", g.Log);
        Assert.Equal(3, jerky.Count);
        Assert.False(g.Player.HasEffect<IngredientMealEffect>());
        s.CookCount = 0;
        var banana = Give(g, "DriedBanana");
        Assert.Equal("沒有效果", banana.GetPart<Ingredient>()!.Promise);
        Cooking.Cook(g, new[] { banana });
        Assert.Equal((2, Stomach.Max), (banana.Count, s.Food));
        Assert.False(g.Player.HasEffect<IngredientMealEffect>());
        jerky.Tags["Important"] = "1";
        Assert.DoesNotContain(jerky, Cooking.IngredientsOf(g));
    }

    [Fact]
    public void 效果存檔讀回來還在_變餓退得乾淨()
    {
        var (g, _, _) = ByFire();
        var before = g.Player.GetStat(Stats.Hitpoints)!.BaseValue;
        Cooking.Cook(g, new[] { Give(g, "BoarJerky"), Give(g, "ReedRootSheaf") });
        var path = Path.Combine(Path.GetTempPath(), $"fe-cook-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal(Meal(g).Details, Meal(back).Details);
            back.Player.GetPart<Stomach>()!.AddFood(-30000);
            Assert.Equal(before, back.Player.GetStat(Stats.Hitpoints)!.BaseValue);
        }
        finally { File.Delete(path); }
    }
}
