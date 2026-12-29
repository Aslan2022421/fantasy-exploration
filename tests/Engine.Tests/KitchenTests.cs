using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 住家裡的廚房與在灶台、鍋爐醃食物（VillageBuilder.Kitchen、Oven、Preservable）
public class KitchenTests
{
    public KitchenTests() => TestData.Load();

    private static readonly Lazy<List<Zone>> Built = new(() => Enumerable.Range(1, 3).AsParallel().AsOrdered().SelectMany(seed =>
    {
        var zm = new ZoneManager(seed);
        return zm.Villages.SelectMany(v => zm.SettlementAt(v.x, v.y)!.Zones).Where(p => zm.HasHouses(p.x, p.y)).Select(p => zm.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();
    }).ToList());

    private static GameObject OvenIn(Zone z) => z.AllObjects().Single(o => o.HasPart<Oven>());

    // 空地上一個灶台（或鍋爐），冒險者站在旁邊，背包裡沒有食物
    private static (GameState g, GameObject oven) ByOven(string kind = VillageBuilder.Oven)
    {
        var g = ConditionTests.Field();
        g.Bag.Objects.RemoveAll(o => o.HasPart<Food>());
        var oven = GameObjectFactory.Create(kind);
        g.Zone.Add(oven, g.Player.X + 1, g.Player.Y);
        return (g, oven);
    }

    private static void Give(GameState g, string blueprint, int count)
    {
        var o = GameObjectFactory.Create(blueprint);
        o.GetPart<Stacker>()!.Count = count;
        g.Bag.Add(o);
    }

    private static int Have(GameState g, string blueprint) => g.Bag.Objects.Where(o => o.Blueprint == blueprint).Sum(o => o.Count);

    [Fact]
    public void 有房子的每一區剛好一個灶台或鍋爐_在有床有桌子的屋裡_沒有主人()
    {
        Assert.NotEmpty(Built.Value);
        // R36：每一區抽一種，兩種都出現過
        Assert.Equal(new[] { "灶台", "鍋爐" }, Built.Value.Select(z => OvenIn(z).Name).Distinct().Order(StringComparer.Ordinal));
        foreach (var z in Built.Value)
        {
            var oven = OvenIn(z);
            Assert.Equal("", oven.Owner);
            var room = VillageBuilder.Rooms(z, elders: true).Single(r => r.Contains((oven.X, oven.Y)));
            var things = room.SelectMany(p => z.ObjectsAt(p.x, p.y)).ToList();
            Assert.Contains(things, o => o.Blueprint == "Bed");
            Assert.Contains(things, o => o.Blueprint == "Table");
            Assert.All(z.ObjectsAt(oven.X, oven.Y), o => Assert.True(o == oven || o.HasTag("Floor")));
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 放了廚房_屋裡每個人與每樣東西從門口照樣走得到()
    {
        foreach (var z in Built.Value)
        {
            var oven = OvenIn(z);
            var room = VillageBuilder.Rooms(z, elders: true).Single(r => r.Contains((oven.X, oven.Y)));
            bool Open((int x, int y) p) => room.Contains(p) && z.ObjectsAt(p.x, p.y).All(o => o.IsCreature || o.HasPart<Door>() || o.GetPart<Physics>()?.Solid != true);
            var door = room.First(p => z.ObjectsAt(p.x, p.y).Any(o => o.HasPart<Door>()));
            var seen = new HashSet<(int x, int y)> { door };
            var queue = new Queue<(int x, int y)>(seen);
            while (queue.TryDequeue(out var at))
                foreach (var w in Roads.Ways)
                    if (Open((at.x + w.DX, at.y + w.DY)) && seen.Add((at.x + w.DX, at.y + w.DY))) queue.Enqueue((at.x + w.DX, at.y + w.DY));
            Assert.All(room.Where(Open), p => Assert.Contains(p, seen));
            Assert.All(room.SelectMany(p => z.ObjectsAt(p.x, p.y)).Where(o => o.IsCreature || o.HasPart<Bed>() || o.HasPart<Container>() || o.HasPart<Door>()), o => Assert.Contains((o.X, o.Y), seen));
            // 旁邊站得到人
            Assert.Contains(Roads.Ways, w => seen.Contains((oven.X + w.DX, oven.Y + w.DY)));
        }
    }

    [Fact]
    public void 灶台照Qud_擋路_重一千_生命一千二()
    {
        var oven = GameObjectFactory.Create(VillageBuilder.Oven);
        Assert.Equal(("Ω", true, 1000, 1200), (oven.GetPart<Render>()!.RenderString, oven.GetPart<Physics>()!.Solid, (int)oven.GetPart<Physics>()!.Weight, oven.Stat(Stats.Hitpoints)));
        Assert.False(oven.HasPart<LightSource>());
    }

    // R36：灶台與鍋爐做的事一樣，只有樣子不同；空白鍵開選單，不直接醃東西
    [Fact]
    public void 灶台與鍋爐做的事一樣_空白鍵是開選單()
    {
        var (g, stove) = ByOven();
        var (h, boiler) = ByOven(VillageBuilder.Boiler);
        foreach (var o in new[] { g, h }) if (o.Player.GetPart<Fatigue>() is null) o.Player.AddPart(new Fatigue());
        Assert.Equal(("灶台", "鍋爐"), (stove.Name, boiler.Name));
        Assert.NotEqual(stove.GetPart<Render>()!.RenderString, boiler.GetPart<Render>()!.RenderString);
        Assert.Equal(g.ActionsFor(stove).Select(a => (a.Command, a.Key, a.Text)), h.ActionsFor(boiler).Select(a => (a.Command, a.Key, a.Text)));
        Assert.True(boiler.GetPart<Physics>()!.Solid);
        Assert.True(GameState.OpensMenu(stove) && GameState.OpensMenu(boiler));
        Assert.Equal("使用", h.UseText(boiler));
        var fire = GameObjectFactory.Create("Campfire");
        // 營火也先開選單，才不會一按就短休
        Assert.True(GameState.OpensMenu(fire));
        Assert.Equal("使用", g.UseText(fire));
    }

    [Theory]
    [InlineData("BoarMeat", 3, "野豬肉乾", 1)]
    [InlineData("GoatMeat", 3, "山羊肉乾", 1)]
    [InlineData("FishMeat", 3, "醃魚", 1)]
    [InlineData("BrownBearMeat", 5, "棕熊肉乾", 1)]
    [InlineData("GiantFrogMeat", 3, "巨蛙肉乾", 1)]
    [InlineData("GiantScorpionMeat", 3, "巨蠍肉乾", 1)]
    [InlineData("CrocMeat", 3, "鱷魚肉乾", 1)]
    [InlineData("EarthwormMeat", 3, "巨蚯蚓肉乾", 1)]
    [InlineData("ColdBerry", 5, "寒地漿果醬", 2)]
    [InlineData("ReedRoot", 3, "蘆葦根束", 0.01)]
    [InlineData("Banana", 1, "香蕉乾", 8)]
    public void 醃一份變幾份_重量零_價錢照Qud(string raw, int number, string name, double value)
    {
        var (g, oven) = ByOven();
        Give(g, raw, 2);
        var turn = g.TurnsSurvived;
        g.Perform(oven, Oven.Preserve);
        Assert.Equal(0, Have(g, raw));
        var made = g.Bag.Objects.Single(o => o.HasPart<Food>());
        Assert.Equal((name, 2 * number, value), (made.BaseName, made.Count, made.GetPart<Commerce>()!.Value));
        Assert.Equal(0, made.GetPart<Physics>()!.Weight);
        Assert.False(made.GetPart<Food>()!.IllOnEat);
        Assert.Equal(turn, g.TurnsSurvived);
        // 醃過的不能再醃
        Assert.False(made.HasPart<Preservable>());
    }

    [Fact]
    public void 一次全部醃_先問過_重要的與不能醃的留著_有敵人不行()
    {
        var (g, oven) = ByOven();
        Assert.Equal("", g.UseOf(oven)!.Warning);
        g.Perform(oven, Oven.Preserve);
        Assert.Contains("你身上沒有可以醃的食物。", g.Log);
        Give(g, "BoarMeat", 2);
        Give(g, "ReedRoot", 1);
        Give(g, "WolfMeat", 1);
        Give(g, "RoastFishMeat", 1);
        Give(g, "GoatMeat", 1);
        g.Bag.Objects.Single(o => o.Blueprint == "GoatMeat").Tags["Important"] = "1";
        var use = g.UseOf(oven)!;
        Assert.Equal(Oven.Preserve, use.Command);
        Assert.Contains("醃成 6 份野豬肉乾", use.Warning);
        Assert.DoesNotContain("山羊", use.Warning);
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 3, g.Player.Y);
        g.Perform(oven, Oven.Preserve);
        Assert.Equal(2, Have(g, "BoarMeat"));
        g.Zone.Remove(wolf);
        g.Perform(oven, Oven.Preserve);
        Assert.Equal((0, 6, 3, 1, 1, 1), (Have(g, "BoarMeat"), Have(g, "BoarJerky"), Have(g, "ReedRootSheaf"), Have(g, "WolfMeat"), Have(g, "RoastFishMeat"), Have(g, "GoatMeat")));
        // R17：灶台也能煮（隨便煮、選材料煮、照食譜煮），但沒有烤肉（要會吃東西的人才列煮食）
        if (g.Player.GetPart<Fatigue>() is null) g.Player.AddPart(new Fatigue());
        var commands = g.ActionsFor(oven).Select(a => a.Command).ToList();
        Assert.Contains(Campfire.Cook, commands);
        Assert.Contains(Campfire.CookWith, commands);
        Assert.Contains(Campfire.CookRecipe, commands);
        Assert.DoesNotContain(Campfire.Roast, commands);
    }

    [Fact]
    public void 舊存檔的村莊補一個灶台或鍋爐_原本的魚肉也能醃()
    {
        var g = new GameState(3);
        g.Zone.Remove(OvenIn(g.Zone));
        Give(g, "FishMeat", 1);
        var path = Path.Combine(Path.GetTempPath(), $"fe-kitchen-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 49;
            File.WriteAllText(path, root.ToJsonString().Replace("{\"Type\":\"Preservable\"}", "{\"Type\":\"ProneOnHit\"}"));
            var back = SaveGame.Load(path)!;
            for (var again = 0; again < 2; again++)
            {
                Assert.Equal("", OvenIn(back.Zone).Owner);
                Assert.Equal("PickledFish", back.Bag.Objects.Single(o => o.Blueprint == "FishMeat").GetPart<Preservable>()!.Result);
                SaveGame.Save(back, path);
                back = SaveGame.Load(path)!;
            }
        }
        finally { File.Delete(path); }
    }

    // R17：灶台的三種煮法都收進背包，之後再吃；還沒學會食譜就說不會；選單一開始亮著醃製
    [Fact]
    public void 灶台煮好收進背包_不花時間_吃了恢復一千與加成_不會睡覺()
    {
        var (g, oven) = ByOven();
        var f = g.Player.AddPart(new Fatigue());
        f.Recover(-10000);
        Assert.Equal(Oven.Preserve, g.UseOf(oven)!.Command);
        var start = g.TurnsSurvived;
        g.Perform(oven, Campfire.Cook);
        g.Perform(oven, Campfire.Cook);
        var plain = g.Bag.Objects.Single(o => o.HasPart<CookedMeal>());
        Assert.Equal(("隨便煮的一餐", 2, start, 10000), (plain.BaseName, plain.Count, g.TurnsSurvived, f.Value));
        Assert.False(g.AutoRunning);
        g.Perform(plain, Food.Eat);
        Assert.Equal((1, 9020), (plain.Count, f.Value));
        Assert.DoesNotContain(g.Player.Effects, e => e is CookedEffect);

        Give(g, "BoarJerky", 2);
        g.Perform(oven, Campfire.CookRecipe);
        Assert.Contains("你還不會煮任何食譜。", g.Log);
        Assert.Contains(g.ActionsFor(oven), a => a.Command == Campfire.CookWith && a.Text == "選材料煮");
        Assert.True(Cooking.Cook(g, oven, new[] { g.Bag.Objects.Single(o => o.Blueprint == "BoarJerky") }));
        Assert.Equal(1, Have(g, "BoarJerky"));
        var stew = CookbookRecipes.Find("GoatJerky_ReedRootSheaf")!;
        g.LearnDish(stew);
        Give(g, "GoatJerky", 1);
        Give(g, "ReedRootSheaf", 1);
        Assert.True(g.CookFromDish(stew, oven));
        Assert.False(g.AutoRunning);
        Assert.DoesNotContain(g.Player.Effects, e => e is CookedEffect);

        // 存讀檔之後，名字與加成都還在；吃了才有
        var back = ConditionTests.Reload(g);
        Assert.Contains(back.Bag.Objects, o => o.BaseName == "野豬肉乾煮的一餐");
        var dish = back.Bag.Objects.Single(o => o.BaseName == stew.Name);
        back.Perform(dish, Food.Eat);
        var meal = back.Player.GetEffect<IngredientMealEffect>()!;
        Assert.Equal((15, true), (meal.HitpointsPercent, meal.LessFatigue));
        Assert.False(back.AutoRunning);
        // 不用材料也煮得出來，不能拿來賣錢
        Assert.Equal(0, dish.GetPart<Commerce>()!.Value);
    }

    // 吃完還是明顯疲勞以上就沒有加成，只恢復 1000；吃完掉到界線以下的照樣有
    [Theory]
    [InlineData(50000, false)]
    [InlineData(Fatigue.ObviousAt + 1000, false)]
    [InlineData(Fatigue.ObviousAt + 900, true)]
    public void 明顯疲勞以上吃料理與漿果餅沒有加成(int value, bool gains)
    {
        var (g, oven) = ByOven();
        var f = g.Player.AddPart(new Fatigue());
        foreach (var preset in new[] { false, true })
        {
            f.Recover(Fatigue.Max);
            f.Recover(-value);
            g.Player.RemoveEffects(e => e is CookedEffect);
            g.Log.Clear();
            if (preset) g.Perform(oven, Oven.FixedMeal);
            else g.Perform(g.Bag.Add(CookedMeal.Create("燉菜", [Ingredient.HP])), Food.Eat);
            Assert.Equal(gains, g.Player.Effects.Any(e => e is CookedEffect));
            Assert.Equal(!gains, g.Log.Contains("你太累了，這一餐沒有加成。"));
            Assert.InRange(f.Value, value - 1000, value - 980);
        }
    }

    // R19：灶台的固定菜色「漿果餅」（名字在資料檔）：不用材料、直接吃，自然回血 +10～15%、疲勞增加慢一半，到明顯疲勞為止；營火沒有
    [Fact]
    public void 灶台的固定菜色不用材料_回血加疲勞慢一半_到明顯疲勞為止()
    {
        var (g, oven) = ByOven();
        g.Bag.Objects.Clear();
        var f = g.Player.AddPart(new Fatigue());
        var fire = GameObjectFactory.Create("Campfire");
        g.Zone.Add(fire, g.Player.X - 1, g.Player.Y);
        Assert.Contains(g.ActionsFor(oven), a => a.Command == Oven.FixedMeal && a.Text == $"吃{CookbookRecipes.PresetName}");
        Assert.DoesNotContain(g.ActionsFor(fire), a => a.Command == Oven.FixedMeal);
        Assert.Equal("漿果餅", CookbookRecipes.PresetName);
        var seen = new HashSet<int>();
        for (var i = 0; i < 30; i++)
        {
            f.Recover(Fatigue.Max);
            f.Recover(-10000);
            g.Log.Clear();
            g.Perform(oven, Oven.FixedMeal);
            // 恢復 1000，花的那一回合只加一半
            Assert.Equal(9010, f.Value);
            Assert.Empty(g.Bag.Objects);
            var meal = g.Player.GetEffect<IngredientMealEffect>()!;
            Assert.True(meal.LessFatigue);
            Assert.InRange(meal.Healing, 10, 15);
            Assert.Equal(0, meal.BleedingSave);
            seen.Add(meal.Healing);
            Assert.Contains("你吃了漿果餅。", g.Log[^1]);
            Assert.Contains("疲勞增加慢一半", g.Log[^1]);
            f.Recover(-Fatigue.ObviousAt);
            Assert.False(g.Player.HasEffect<IngredientMealEffect>());
        }
        Assert.True(seen.Count >= 4);
        // 附近有敵人不能吃
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 3, g.Player.Y);
        g.Log.Clear();
        g.Perform(oven, Oven.FixedMeal);
        Assert.Contains("附近有敵人，不能煮東西。", g.Log);
        Assert.False(g.Player.HasEffect<IngredientMealEffect>());
    }
}
