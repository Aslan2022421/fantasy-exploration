using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 住家裡的廚房與在灶上醃食物（VillageBuilder.Kitchen、Oven、Preservable）
public class KitchenTests
{
    public KitchenTests() => TestData.Load();

    private static readonly Lazy<List<Zone>> Built = new(() => Enumerable.Range(1, 3).AsParallel().AsOrdered().SelectMany(seed =>
    {
        var zm = new ZoneManager(seed);
        return zm.Villages.SelectMany(v => zm.SettlementAt(v.x, v.y)!.Zones).Where(p => zm.HasHouses(p.x, p.y)).Select(p => zm.GetZone(p.x, p.y, Zone.SurfaceZ)).ToList();
    }).ToList());

    private static GameObject OvenIn(Zone z) => z.AllObjects().Single(o => o.Blueprint == VillageBuilder.Oven);

    // 空地上一個灶，冒險者站在旁邊，背包裡沒有食物
    private static (GameState g, GameObject oven) ByOven()
    {
        var g = ConditionTests.Field();
        g.Bag.Objects.RemoveAll(o => o.HasPart<Food>());
        var oven = GameObjectFactory.Create(VillageBuilder.Oven);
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
    public void 有房子的每一區剛好一個灶_在有床有桌子的屋裡_沒有主人()
    {
        Assert.NotEmpty(Built.Value);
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
    public void 放了灶_屋裡每個人與每樣東西從門口照樣走得到()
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
            // 灶旁邊站得到人
            Assert.Contains(Roads.Ways, w => seen.Contains((oven.X + w.DX, oven.Y + w.DY)));
        }
    }

    [Fact]
    public void 灶照Qud_擋路_重一千_生命一千二()
    {
        var oven = GameObjectFactory.Create(VillageBuilder.Oven);
        Assert.Equal(("Ω", true, 1000, 1200), (oven.GetPart<Render>()!.RenderString, oven.GetPart<Physics>()!.Solid, (int)oven.GetPart<Physics>()!.Weight, oven.Stat(Stats.Hitpoints)));
        Assert.False(oven.HasPart<LightSource>());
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
        Assert.Equal(name.EndsWith("肉乾") || name == "醃魚" ? "Snack" : "None", made.GetPart<Food>()!.Satiation);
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
        // R17：灶也能煮（隨便煮、選材料煮、照食譜煮），但沒有烤肉（要會吃東西的人才列煮食）
        if (g.Player.GetPart<Stomach>() is null) g.Player.AddPart(new Stomach());
        var commands = g.ActionsFor(oven).Select(a => a.Command).ToList();
        Assert.Contains(Campfire.Cook, commands);
        Assert.Contains(Campfire.CookWith, commands);
        Assert.Contains(Campfire.CookRecipe, commands);
        Assert.DoesNotContain(Campfire.Roast, commands);
    }

    [Fact]
    public void 舊存檔的村莊補一個灶_原本的魚肉也能醃()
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

    // R17：灶的隨便煮與選材料煮跟營火一樣有效果；照食譜煮目前說還不會；灶的預設使用仍是醃製
    [Fact]
    public void 灶也能隨便煮與選材料煮_預設使用仍是醃製()
    {
        var (g, oven) = ByOven();
        var s = g.Player.GetPart<Stomach>() ?? g.Player.AddPart(new Stomach());
        s.Food = 100;
        Assert.Equal(Oven.Preserve, g.UseOf(oven)!.Command);
        var shift = g.TurnsSurvived;
        g.Perform(oven, Campfire.Cook);
        Assert.Equal((Stomach.Max, shift), (s.Food, g.TurnsSurvived));
        s.AddFood(-30000);
        Give(g, "BoarJerky", 2);
        g.Log.Clear();
        g.Perform(oven, Campfire.CookRecipe);
        Assert.Contains("你還不會煮任何食譜。", g.Log);
        Assert.Equal(2, Have(g, "BoarJerky"));
        Assert.Contains(g.ActionsFor(oven), a => a.Command == Campfire.CookWith);
        Assert.Equal(Oven.Preserve, g.UseOf(oven)!.Command);
    }

    // R19：灶的固定菜色「漿果餅」（名字在資料檔）：不用材料、直接吃，補滿飽食，自然回血 +10～15%、口渴減半，到變餓為止；營火沒有
    [Fact]
    public void 灶的固定菜色不用材料_回血加口渴減半_到變餓為止()
    {
        var (g, oven) = ByOven();
        g.Bag.Objects.Clear();
        var s = g.Player.GetPart<Stomach>() ?? g.Player.AddPart(new Stomach());
        s.Food = 100;
        var fire = GameObjectFactory.Create("Campfire");
        g.Zone.Add(fire, g.Player.X - 1, g.Player.Y);
        Assert.Contains(g.ActionsFor(oven), a => a.Command == Oven.FixedMeal && a.Text == $"吃{CookbookRecipes.PresetName}");
        Assert.DoesNotContain(g.ActionsFor(fire), a => a.Command == Oven.FixedMeal);
        Assert.Equal("漿果餅", CookbookRecipes.PresetName);
        Assert.Empty(g.Bag.Objects);
        var seen = new HashSet<int>();
        for (var i = 0; i < 30; i++)
        {
            s.Food = 100;
            s.CookCount = 0;
            g.Log.Clear();
            g.Perform(oven, Oven.FixedMeal);
            Assert.Equal(Stomach.Max, s.Food);
            Assert.Empty(g.Bag.Objects);
            var meal = g.Player.GetEffect<IngredientMealEffect>()!;
            Assert.True(meal.LessThirst);
            Assert.InRange(meal.Healing, 10, 15);
            Assert.Equal(0, meal.BleedingSave);
            seen.Add(meal.Healing);
            Assert.Contains($"你吃了漿果餅，吃飽了。", g.Log[^1]);
            Assert.Contains("口渴速度減半", g.Log[^1]);
            s.AddFood(-30000);
            Assert.False(g.Player.HasEffect<IngredientMealEffect>());
        }
        Assert.True(seen.Count >= 4);
        // 附近有敵人不能吃
        Give(g, "BoarJerky", 1);
        s.Food = 100;
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + 3, g.Player.Y);
        g.Log.Clear();
        g.Perform(oven, Oven.FixedMeal);
        Assert.Contains("附近有敵人，不能煮東西。", g.Log);
        Assert.False(g.Player.HasEffect<IngredientMealEffect>());
    }
}
