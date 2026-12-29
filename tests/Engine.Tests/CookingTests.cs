using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 在營火煮了長休、在灶台煮了收進背包（Cooking、CookedMeal、Ingredient、IngredientMealEffect）；短休與長休本身在 CampRestTests
public class CookingTests
{
    public CookingTests() => TestData.Load();

    private static (GameState g, GameObject fire, Fatigue f) ByFire()
    {
        var g = ConditionTests.Field();
        g.Bag.Objects.RemoveAll(o => o.HasPart<Food>());
        var fire = GameObjectFactory.Create("Campfire");
        g.Zone.Add(fire, g.Player.X + 1, g.Player.Y);
        return (g, fire, g.Player.AddPart(new Fatigue()));
    }

    private static GameObject Give(GameState g, string blueprint, int count = 3)
    {
        var o = GameObjectFactory.Create(blueprint);
        o.GetPart<Stacker>()!.Count = count;
        g.Bag.Add(o);
        return o;
    }

    private static IngredientMealEffect Meal(GameState g) => g.Player.GetEffect<IngredientMealEffect>()!;

    // 在營火選材料煮，吃完馬上醒來
    private static void CookHere(GameState g, GameObject fire, params GameObject[] with)
    {
        Assert.True(Cooking.Cook(g, fire, with));
        g.InterruptAuto("你按了鍵");
    }

    // 先把好吃的那一成拿掉，數字才對得準
    private static void NoTasty(GameState g) => g.Player.RemoveEffects(e => e is MealEffect);

    [Fact]
    public void 營火只有短休與長休_身上有材料時先亮著長休_按鍵不重複()
    {
        var (g, fire, _) = ByFire();
        Assert.Equal(Campfire.ShortRest, g.UseOf(fire)!.Command);
        Give(g, "BoarMeat");
        Assert.Equal(Campfire.ShortRest, g.UseOf(fire)!.Command);
        Give(g, "BoarJerky");
        Assert.Equal(Campfire.LongRest, g.UseOf(fire)!.Command);
        Assert.Equal(new[] { ('C', "長休"), ('L', "查看"), ('R', "烤肉"), ('S', "短休"), ('W', "看狀態") }, g.ActionsFor(fire).Select(a => (a.Key, a.Text)));
    }

    [Theory]
    [InlineData("BoarJerky")]
    [InlineData("GoatJerky")]
    [InlineData("PickledFish")]
    public void 肉乾與醃魚加生命上限十到十五趴_明顯疲勞退回(string blueprint)
    {
        var seen = new HashSet<int>();
        var (g, fire, f) = ByFire();
        var before = g.Player.GetStat(Stats.Hitpoints)!.BaseValue;
        for (var i = 0; i < 60; i++)
        {
            g.Bag.Objects.RemoveAll(o => o.HasPart<Ingredient>());
            var jerky = Give(g, blueprint);
            g.Log.Clear();
            CookHere(g, fire, jerky);
            NoTasty(g);
            Assert.Equal(2, jerky.Count);
            var meal = Meal(g);
            seen.Add(meal.HitpointsPercent);
            Assert.InRange(meal.HitpointsPercent, 10, 15);
            if (!g.Log.Any(l => l.Contains("特別好吃")))
            {
                Assert.Equal(before + meal.Hitpoints, g.Player.GetStat(Stats.Hitpoints)!.BaseValue);
                Assert.Equal((int)Math.Ceiling(before * meal.HitpointsPercent / 100.0), meal.Hitpoints);
                Assert.Contains($"生命上限 +{meal.HitpointsPercent}%", string.Concat(g.Log));
            }
            f.Recover(1 - Fatigue.ObviousAt);
            Assert.True(g.Player.HasEffect<IngredientMealEffect>());
            f.Recover(-1);
            Assert.False(g.Player.HasEffect<IngredientMealEffect>());
            Assert.Equal(before, g.Player.GetStat(Stats.Hitpoints)!.BaseValue);
            f.Recover(Fatigue.Max);
        }
        Assert.True(seen.Count >= 4);
    }

    [Fact]
    public void 漿果醬給回血或抵抗流血其中一種_真的有作用()
    {
        var (healing, bleeding) = (0, 0);
        var (g, fire, _) = ByFire();
        var jam = Give(g, "ColdBerryJam", 100);
        for (var i = 0; i < 60; i++)
        {
            CookHere(g, fire, jam);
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
            return Enumerable.Range(0, 400).Count(_ => SavingThrow.Make(me, Stats.Constitution, 20, rng, vs: "Bleeding"));
        }
        var (plain, saves) = (Regen(), Saves());
        me.ApplyEffect(new IngredientMealEffect { Healing = 15, BleedingSave = 10, Duration = Effect.Indefinite });
        Assert.Equal((plain * 115 + 99) / 100, Regen());
        Assert.True(Saves() > saves + 100);
    }

    [Fact]
    public void 蘆葦根束讓疲勞增加慢一半()
    {
        var (g, fire, f) = ByFire();
        CookHere(g, fire, Give(g, "ReedRootSheaf"));
        NoTasty(g);
        Assert.Equal("疲勞增加慢一半，到明顯疲勞為止。", Meal(g).Details);
        var before = f.Value;
        g.Wait();
        Assert.Equal(before + 10, f.Value);
        g.Player.RemoveEffects(e => e is CookedEffect);
        g.Wait();
        Assert.Equal(before + 30, f.Value);
    }

    [Fact]
    public void 兩種材料兩種效果都有_最多兩種_同一種效果只算一次()
    {
        var (g, fire, _) = ByFire();
        var (jerky, sheaf, jam, fish) = (Give(g, "BoarJerky"), Give(g, "ReedRootSheaf"), Give(g, "ColdBerryJam"), Give(g, "PickledFish"));
        CookHere(g, fire, jerky, sheaf, jam);
        Assert.True(Meal(g).HitpointsPercent > 0 && Meal(g).LessFatigue);
        Assert.Equal((0, 0), (Meal(g).Healing, Meal(g).BleedingSave));
        Assert.Equal((2, 2, 3), (jerky.Count, sheaf.Count, jam.Count));
        // 下一餐換掉，不疊
        var before = g.Player.GetStat(Stats.Hitpoints)!.BaseValue - Meal(g).Hitpoints;
        CookHere(g, fire, jerky, fish);
        NoTasty(g);
        Assert.False(Meal(g).LessFatigue);
        Assert.InRange(Meal(g).HitpointsPercent, 10, 15);
        Assert.InRange(g.Player.GetStat(Stats.Hitpoints)!.BaseValue, before - 1, before * 1.3);
        Assert.Single(g.Player.Effects.OfType<IngredientMealEffect>());
        Assert.Equal((1, 2), (jerky.Count, fish.Count));
    }

    [Fact]
    public void 不能煮的時候材料不會用掉_香蕉乾沒有效果_上一餐的留著()
    {
        var (g, fire, _) = ByFire();
        var jerky = Give(g, "BoarJerky");
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 3, g.Player.Y);
        Assert.False(Cooking.Cook(g, fire, new[] { jerky }));
        Assert.Contains("附近有敵人，不能煮東西。", g.Log);
        g.Zone.Remove(wolf);
        Assert.False(Cooking.Cook(g, fire, Array.Empty<GameObject>()));
        Assert.Equal(3, jerky.Count);
        Assert.False(g.AutoRunning);
        Assert.False(g.Player.HasEffect<IngredientMealEffect>());
        CookHere(g, fire, jerky);
        var banana = Give(g, "DriedBanana");
        Assert.Equal("沒有效果", banana.GetPart<Ingredient>()!.Promise);
        var meal = CookedMeal.Create("香蕉", []);
        g.Bag.Add(meal);
        g.Perform(meal, Food.Eat);
        Assert.True(g.Player.HasEffect<IngredientMealEffect>());
        jerky.Tags["Important"] = "1";
        Assert.DoesNotContain(jerky, Cooking.IngredientsOf(g));
    }

    [Fact]
    public void 效果存檔讀回來還在_明顯疲勞退得乾淨()
    {
        var (g, fire, _) = ByFire();
        var before = g.Player.GetStat(Stats.Hitpoints)!.BaseValue;
        CookHere(g, fire, Give(g, "BoarJerky"), Give(g, "ReedRootSheaf"));
        var path = Path.Combine(Path.GetTempPath(), $"fe-cook-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal(Meal(g).Details, Meal(back).Details);
            back.Player.GetPart<Fatigue>()!.Recover(-Fatigue.ObviousAt);
            Assert.Equal(before, back.Player.GetStat(Stats.Hitpoints)!.BaseValue);
        }
        finally { File.Delete(path); }
    }

    // R18：食譜書的菜由一種或兩種現有材料組成，效果用材料的種類；R35：菜名寫在資料檔，效果寫最高值
    [Fact]
    public void 食譜書的菜由一種或兩種現有材料組成_效果用材料的()
    {
        var all = CookbookRecipes.All;
        Assert.NotEmpty(all);
        foreach (var d in all)
        {
            Assert.InRange(d.Ingredients.Count, 1, 2);
            Assert.All(d.Ingredients, bp => Assert.True(GameObjectFactory.Create(bp, new Random(0), mods: false).HasPart<Ingredient>(), bp));
            Assert.NotEmpty(d.Kinds);
            Assert.All(d.Kinds, k => Assert.NotEqual("沒有效果", Ingredient.PromiseOf(k)));
            Assert.EndsWith("燉菜", d.Name);
            Assert.DoesNotContain("～", d.EffectText);
        }
        Assert.Equal(new[] { "野豬肉燉菜", "寒地漿果燉菜", "蘆葦根燉菜", "野豬肉漿果燉菜", "野豬肉蘆葦根燉菜", "漿果蘆葦根燉菜", "魚肉燉菜", "山羊肉燉菜" }, all.Select(d => d.Name));
    }

    // R18：食譜書 2～4 道，翻到哪一頁學會哪一道，學會只寫一句，學過不再寫，書留著
    [Fact]
    public void 食譜書二到四道_翻到哪頁學會哪道_只寫一次_書留著()
    {
        var g = ConditionTests.Field();
        g.Bag.Objects.Clear();
        var book = GameObjectFactory.Create("Cookbook");
        Assert.InRange(book.GetPart<Cookbook>()!.Pages.Count, 2, 4);
        Assert.Equal("食譜書", book.BaseName);
        Assert.Equal(50, book.GetPart<Commerce>()!.Value);
        g.Bag.Add(book);
        var pages = book.GetPart<Cookbook>()!.Pages;
        Assert.Empty(g.KnownDishes);
        g.Log.Clear();
        var p = g.ReadCookPage(book, 0)!;
        Assert.Equal((0, pages.Count, true), (p.Page, p.Pages, p.New));
        Assert.Same(CookbookRecipes.Find(pages[0]), p.Dish);
        Assert.True(g.KnowsDish(p.Dish));
        Assert.Equal($"你學會了做{p.Dish.Name}。", Assert.Single(g.Log));
        g.Log.Clear();
        Assert.False(g.ReadCookPage(book, 0)!.New);
        Assert.Empty(g.Log);
        for (var i = 0; i < pages.Count; i++) g.ReadCookPage(book, i);
        Assert.Equal(pages.Count, g.KnownDishes.Count);
        Assert.Contains(book, g.Bag.Objects);
        Assert.Equal(1, book.Count);
    }

    // R18：照食譜煮要學會、用掉材料各一份，給那道菜的材料效果；營火煮了接著長休
    [Fact]
    public void 照食譜煮_要學會_用掉材料各一份_給那道菜的效果()
    {
        var (g, fire, f) = ByFire();
        var dish = CookbookRecipes.Find("BoarJerky_ColdBerryJam")!;
        Assert.Contains("還沒學會", g.WhyNotDish(dish, fire));
        Assert.False(g.CookFromDish(dish, fire));
        g.LearnDish(dish);
        Assert.Contains("材料不夠", g.WhyNotDish(dish, fire));
        Give(g, "BoarJerky", 2);
        Give(g, "ColdBerryJam", 2);
        Give(g, "GoatJerky", 1);
        Assert.Empty(g.WhyNotDish(dish, fire));
        g.Log.Clear();
        Assert.True(g.CookFromDish(dish, fire));
        Assert.Equal(AutoKind.Sleep, g.AutoKind);
        Assert.Equal(1, g.Bag.Objects.Single(o => o.Blueprint == "BoarJerky").Count);
        Assert.Equal(1, g.Bag.Objects.Single(o => o.Blueprint == "ColdBerryJam").Count);
        Assert.Equal(1, g.Bag.Objects.Single(o => o.Blueprint == "GoatJerky").Count);
        var meal = Meal(g);
        // R35：固定拿最高值，寒地漿果二選一
        Assert.Equal(15, meal.HitpointsPercent);
        Assert.Contains((meal.Healing, meal.BleedingSave), new[] { (15, 0), (0, 12) });
        var both = Enumerable.Range(0, 40).Select(i => IngredientMealEffect.From(dish.Kinds, new Random(i), best: true)).Select(m => (m.HitpointsPercent, m.Healing, m.BleedingSave)).Distinct().Order();
        Assert.Equal(new[] { (15, 0, 12), (15, 15, 0) }, both);
        Assert.Contains(g.Log, l => l.Contains($"你煮好{dish.Name}吃了"));
        Assert.Contains(g.Log, l => l.Contains("生命上限"));
        f.Recover(-Fatigue.ObviousAt);
        Assert.False(g.Player.HasEffect<IngredientMealEffect>());
    }

    // R18：學會的菜與食譜書的菜都存讀檔；第 50 版的舊存檔讀得進來
    [Fact]
    public void 食譜書與學會的菜存讀檔_舊版讀得進來()
    {
        var g = ConditionTests.Field();
        g.Bag.Objects.Clear();
        var book = GameObjectFactory.Create("Cookbook");
        g.Bag.Add(book);
        var pages = book.GetPart<Cookbook>()!.Pages.ToList();
        g.ReadCookPage(book, 0);
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"fe-cook-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal(g.KnownDishes.OrderBy(x => x), back.KnownDishes.OrderBy(x => x));
            var backBook = back.Bag.Objects.Single(o => o.Blueprint == "Cookbook");
            Assert.Equal(pages, backBook.GetPart<Cookbook>()!.Pages);
            // 第 50 版沒有 KnownDishes
            var root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 50;
            root.Remove("KnownDishes");
            File.WriteAllText(path, root.ToJsonString());
            var old = SaveGame.Load(path)!;
            Assert.Empty(old.KnownDishes);
            Assert.Equal(pages, old.Bag.Objects.Single(o => o.Blueprint == "Cookbook").GetPart<Cookbook>()!.Pages);
        }
        finally { File.Delete(path); }
    }
}
