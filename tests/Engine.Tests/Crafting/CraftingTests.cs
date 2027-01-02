using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 製造：配方、熔煉、打造、圖紙、拆解、存讀檔
public class CraftingTests
{
    public CraftingTests() => TestData.Load();

    private static int Have(GameState g, string blueprint) => MaterialTests.Have(g, blueprint);
    private static Recipe R(string makes) => Recipes.Find(makes)!;

    private static GameObject Give(GameState g, string blueprint, int count = 1)
    {
        var o = GameObjectFactory.Create(blueprint);
        if (o.GetPart<Stacker>() is { } pile) pile.Count = count;
        return g.Bag.Add(o);
    }

    // 空地、背包清空、旁邊一座鐵砧、會全部的配方
    private static GameState Smithy(bool anvil = true, bool knows = true)
    {
        var g = ConditionTests.Field();
        g.Bag.Objects.Clear();
        if (anvil) ConditionTests.Put(g, "Anvil", 1, 1);
        if (knows) foreach (var r in Recipes.All) g.Learn(r);
        return g;
    }

    [Fact]
    public void 每張配方的材料都有來源()
    {
        var lands = GameObjectFactory.Names.Where(n => n.StartsWith("World")).ToList();
        var sources = lands.SelectMany(l => OreBuilder.OnSurface(l).Keys)
            // 樹與植株要真的有地形會長
            .Concat(lands.SelectMany(l => Terrains.Tag(l, "Trees").Split(',')).Where(GameObjectFactory.Has).Select(t => GameObjectFactory.Create(t).GetPart<Choppable>()?.Wood ?? ""))
            .Concat(lands.SelectMany(l => new[] { Terrains.Tag(l, "Plant"), Terrains.Tag(l, "BankPlant") }).Where(GameObjectFactory.Has).Select(p => GameObjectFactory.Create(p).GetPart<Harvestable>()!.Product))
            // 皮要有生物切得到那種肉
            .Concat(GameObjectFactory.Names.Select(n => GameObjectFactory.Create(n).GetPart<Corpse>()?.Meat).Where(m => !string.IsNullOrEmpty(m)).Select(m => GameObjectFactory.Get(m!).Tags.ContainsKey("Pelt") ? "Pelt" : ""))
            .ToHashSet();
        var made = new HashSet<string>();
        for (var before = -1; before != made.Count;)
        {
            before = made.Count;
            foreach (var r in Recipes.All.Where(r => r.Needs.All(n => n.Of.Any(m => sources.Contains(m) || made.Contains(m))))) made.Add(r.Makes);
        }
        Assert.Equal(Recipes.All.Select(r => r.Makes).Order(), made.Order());
        Assert.Equal(29, Recipes.All.Count);
        Assert.All(Recipes.All, r => Assert.All(r.Needs, n => Assert.All(n.Of, m => Assert.True(GameObjectFactory.Has(m), m))));
        // 每一種木材、獸皮都拿得到
        Assert.All(Recipes.All.SelectMany(r => r.Needs).SelectMany(n => n.Of), m => Assert.True(sources.Contains(m) || made.Contains(m), m));
    }

    [Theory]
    [InlineData("BronzePickaxe", "BronzeIngot")]
    [InlineData("Pickaxe", "IronIngot")]
    [InlineData("SteelPickaxe", "SteelIngot")]
    public void 鎬的配方_金屬錠木材各一(string pick, string ingot)
    {
        var r = R(pick);
        Assert.Equal(("工具", true, true), (r.Group, r.Anvil, r.Gear));
        Assert.Equal(new[] { ingot, "Wood" }, r.Needs.Select(n => n.Of.Count == 1 ? n.Of[0] : "Wood").ToArray());
        Assert.Equal(new[] { 1, 1 }, r.Needs.Select(n => n.Count).ToArray());
        var g = Smithy();
        Give(g, ingot, 1);
        Give(g, "Wood", 1);
        Assert.True(g.Craft(r));
        Assert.Equal(1, Have(g, pick));
        Assert.Equal((0, 0), (Have(g, ingot), Have(g, "Wood")));
        Assert.Equal(ingot, Recipes.ToTakeApart(GameObjectFactory.Create(pick))!.Needs[0].Of[0]);
    }

    // R15：手上的材料列出每一種配方用得上的東西與總數，不是材料的不列
    [Fact]
    public void 手上的材料列出全部種類與數量()
    {
        var g = Smithy(knows: false);
        Give(g, "IronOre", 2);
        Give(g, "IronOre", 1);
        Give(g, "CopperOre", 1);
        Give(g, "Club", 1);
        var held = g.HeldMaterials();
        Assert.Equal(new[] { "CopperOre", "IronOre" }, held.Select(m => m.Blueprint).OrderBy(b => b).ToArray());
        Assert.Equal(3, held.Single(m => m.Blueprint == "IronOre").Count);
        Assert.All(held, m => Assert.Equal(GameObjectFactory.NameOf(m.Blueprint), m.Name));
    }

    [Fact]
    public void 熔煉要貼著鐵砧_一次一個動作_數量照舊版()
    {
        var g = Smithy();
        Give(g, "CopperOre", 2);
        Give(g, "TinOre", 2);
        Give(g, "IronOre", 2);
        Give(g, "Coal", 4);
        var turns = g.TurnsSurvived;
        Assert.True(g.Craft(R("BronzeIngot")));
        Assert.Equal((turns + 1, 2, 0, 0), (g.TurnsSurvived, Have(g, "BronzeIngot"), Have(g, "CopperOre"), Have(g, "TinOre")));
        Assert.Equal("你做好了青銅錠 x2。", g.Log[^1]);
        Assert.True(g.Craft(R("IronIngot")));
        Assert.True(g.Craft(R("IronIngot")));
        Assert.True(g.Craft(R("SteelIngot")));
        Assert.Equal((1, 0, 0, 0), (Have(g, "SteelIngot"), Have(g, "IronIngot"), Have(g, "IronOre"), Have(g, "Coal")));

        var far = Smithy(anvil: false);
        ConditionTests.Put(far, "Anvil", 2, 0);
        Give(far, "CopperOre", 2);
        Give(far, "TinOre", 2);
        var before = far.Actions.Segments;
        Assert.False(far.Craft(R("BronzeIngot")));
        Assert.Equal("不能做青銅錠：要站在鐵砧旁邊。", far.Log[^1]);
        Assert.Equal((before, 2), (far.Actions.Segments, Have(far, "CopperOre")));
    }

    [Fact]
    public void 沒學會_材料不夠_敵人在旁邊都做不了_不花時間也不扣材料()
    {
        var g = Smithy(knows: false);
        Give(g, "IronIngot", 3);
        var before = g.Actions.Segments;
        Assert.Equal(new[] { "還沒學會", "材料不夠" }, g.WhyNot(R("IronLongSword")));
        Assert.False(g.Craft(R("IronDagger")));
        g.Learn(R("IronDagger"));
        ConditionTests.Put(g, "Wolf", -3, 0);
        Assert.Equal(new[] { "附近有敵人" }, g.WhyNot(R("IronDagger")));
        Assert.False(g.Craft(R("IronDagger")));
        Assert.Equal((before, 3, 0), (g.Actions.Segments, Have(g, "IronIngot"), Have(g, "IronDagger")));
    }

    [Fact]
    public void 木材做棍棒_獸皮做皮革_繃帶與藥膏不用鐵砧()
    {
        var g = Smithy(anvil: false);
        Give(g, "Wood");
        Assert.Contains("材料不夠", g.WhyNot(R("Club")));
        Give(g, "Wood");
        Assert.True(g.Craft(R("Club")));
        Assert.Equal((0, 1), (Have(g, "Wood"), Have(g, "Club")));

        Give(g, "Pelt", 2);
        Give(g, "Pelt");
        Assert.True(g.Craft(R("CuredLeather")));
        Assert.True(g.Craft(R("LeatherArmor")));
        Assert.Equal((0, 0, 1), (Have(g, "Pelt"), Have(g, "CuredLeather"), Have(g, "LeatherArmor")));

        Give(g, "Flax", 2);
        Give(g, "Yarrow");
        Give(g, "Aloe", 2);
        Assert.True(g.Craft(R("Bandage")));
        Assert.True(g.Craft(R("HerbSalve")));
        Assert.Equal((1, 1, 1, 0), (Have(g, "Bandage"), Have(g, "HerbSalve"), Have(g, "Yarrow"), Have(g, "Aloe")));
    }

    [Fact]
    public void 標記重要的不拿來當材料()
    {
        var g = Smithy();
        g.SetImportant(Give(g, "IronIngot", 5), true);
        Assert.Equal(0, g.Have(R("IronDagger").Needs[0]));
        Assert.False(g.Craft(R("IronDagger")));
    }

    [Fact]
    public void 草藥膏回十點_沒受傷或有敵人不能塗()
    {
        var g = Smithy();
        var salve = Give(g, "HerbSalve", 3);
        g.Perform(salve, Salve.Apply);
        Assert.Equal("你沒有受傷。", g.Log[^1]);
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        (hp.BaseValue, hp.Penalty) = (100, 50);
        var turns = g.TurnsSurvived;
        g.Perform(salve, Salve.Apply);
        // 那一回合自己也會長一點回來
        Assert.InRange(hp.Penalty, 38, 40);
        Assert.Equal((turns + 1, 2), (g.TurnsSurvived, Have(g, "HerbSalve")));
        ConditionTests.Put(g, "Wolf", -3, 0);
        g.Perform(salve, Salve.Apply);
        Assert.Equal((2, "附近有敵人，不能塗藥膏。"), (Have(g, "HerbSalve"), g.Log[^1]));
    }

    [Fact]
    public void 圖紙每一張都抽得到_讀了學會並用掉_已經會的留著()
    {
        var rng = new Random(3);
        var kinds = Enumerable.Range(0, 1000).Select(_ => GameObjectFactory.Create("Schematic", rng)).ToList();
        Assert.Equal(Recipes.All.Select(r => r.Makes).Order(), kinds.Select(o => o.GetPart<Schematic>()!.Recipe).Distinct().Order());
        var sword = kinds.First(o => o.GetPart<Schematic>()!.Recipe == "IronLongSword");
        Assert.Equal(("圖紙：鐵長劍", 200), (sword.Name, sword.Value));
        Assert.Equal(50, kinds.First(o => o.GetPart<Schematic>()!.Recipe == "Bandage").ValueEach);

        var g = Smithy(knows: false);
        g.Bag.Add(sword);
        var before = g.Actions.Segments;
        g.Perform(sword, Schematic.LearnIt);
        Assert.True(g.Knows(R("IronLongSword")));
        Assert.Empty(g.Bag.Objects);
        Assert.Equal(before, g.Actions.Segments);

        var again = g.Bag.Add(kinds.Last(o => o.GetPart<Schematic>()!.Recipe == "IronLongSword"));
        g.Perform(again, Schematic.LearnIt);
        Assert.Equal("你已經會做鐵長劍了。", g.Log[^1]);
        Assert.Contains(again, g.Bag.Objects);
    }

    [Fact]
    public void 拆解_主料一定一份_其他各一半_四分之一學會()
    {
        var g = Smithy(anvil: false, knows: false);
        const int n = 2000;
        var (ingots, wood, learned) = (0, 0, 0);
        for (var i = 0; i < n; i++)
        {
            g.KnownRecipes.Clear();
            g.Bag.Objects.Clear();
            var sword = Give(g, "IronLongSword");
            var before = g.Actions.Segments;
            g.Perform(sword, Physics.TakeApart);
            Assert.Equal(before, g.Actions.Segments);
            Assert.Equal(0, Have(g, "IronLongSword"));
            Assert.InRange(Have(g, "IronIngot"), 1, 3);
            ingots += Have(g, "IronIngot") - 1;
            wood += g.Bag.Objects.Count(o => o.BlueprintTag("Material") == "Wood");
            if (g.Knows(R("IronLongSword"))) learned++;
        }
        // 範圍是四個標準差以上
        Assert.InRange(ingots / (2.0 * n), 0.46, 0.54);
        Assert.InRange(wood / (double)n, 0.45, 0.55);
        Assert.InRange(learned / (double)n, 0.21, 0.29);
    }

    [Fact]
    public void 整疊拆一件花一個動作_看得到敵人不能開始()
    {
        var g = Smithy();
        var pile = Give(g, "IronDagger", 4);
        var turns = g.TurnsSurvived;
        g.Perform(pile, Physics.TakeApartAll);
        Assert.Equal((turns + 4, 0, 4), (g.TurnsSurvived, Have(g, "IronDagger"), Have(g, "IronIngot")));

        pile = Give(g, "IronDagger", 2);
        ConditionTests.Put(g, "Wolf", -5, 0);
        g.Perform(pile, Physics.TakeApartAll);
        Assert.Equal(2, Have(g, "IronDagger"));
    }

    [Fact]
    public void 做不出來的與遺物不能拆_穿著的_重要的先問_拆了穿著的就卸下()
    {
        var g = Smithy();
        ObjectAction? Apart(GameObject o) => g.ActionsFor(o).FirstOrDefault(a => a.Command == Physics.TakeApart);
        foreach (var no in new[] { "AdamantDagger", "CopperDagger", "ShortBow", "IronIngot", "Bandage", "CuredLeather" }) Assert.Null(Apart(Give(g, no)));
        var relic = Give(g, "IronLongSword");
        relic.AddPart(new Relic());
        Assert.Null(Apart(relic));
        g.Bag.Objects.Clear();

        MaterialTests.Hold(g, "BronzeDagger");
        var worn = g.Body.In("RightHand")!;
        Assert.NotEqual("", Apart(worn)!.Warning);
        Assert.True(Apart(worn)!.Consumes && Apart(worn)!.TouchesOwned);
        g.Perform(worn, Physics.TakeApart);
        Assert.Null(g.Body.In("RightHand"));
        Assert.Equal(1, Have(g, "BronzeIngot"));
    }

    [Fact]
    public void 舊木杖配方與圖紙轉為棍棒()
    {
        var g = Smithy(knows: false);
        g.KnownRecipes.Add("Staff");
        Give(g, "Schematic").GetPart<Schematic>()!.Recipe = "Staff";
        var back = ConditionTests.Reload(ConditionTests.Reload(g));
        Assert.Equal("Club", Assert.Single(back.KnownRecipes));
        Assert.Equal("Club", back.Bag.Objects.Single(o => o.HasPart<Schematic>()).GetPart<Schematic>()!.Recipe);
    }

    [Fact]
    public void 學會的配方與圖紙存得起來()
    {
        var g = Smithy(knows: false);
        g.Learn(R("Bandage"));
        g.Learn(R("SteelIngot"));
        var paper = Give(g, "Schematic");
        var back = ConditionTests.Reload(g);
        Assert.Equal(new[] { "Bandage", "SteelIngot" }, back.KnownRecipes.Order());
        var same = back.Bag.Objects.Single(o => o.Blueprint == "Schematic");
        Assert.Equal((paper.Name, paper.Value, paper.GetPart<Schematic>()!.Recipe), (same.Name, same.Value, same.GetPart<Schematic>()!.Recipe));
    }

    [Fact]
    public void 鐵匠賣青銅錠兩到四個_圖紙四到六張_野外很少見()
    {
        var rng = new Random(8);
        for (var i = 0; i < 60; i++)
        {
            var wares = Populations.Create("Smith Wares", 1, rng);
            Assert.InRange(wares.Where(o => o.Blueprint == "BronzeIngot").Sum(o => o.Count), 2, 4);
            // 護甲表偶爾也會掉出圖紙以外的東西，圖紙只從這一項來
            Assert.InRange(wares.Where(o => o.Blueprint == "Schematic").Sum(o => o.Count), 4, 6);
        }
        for (var tier = 1; tier <= 5; tier++)
        {
            const int n = 40000;
            var hits = Enumerable.Range(0, n).Sum(_ => Populations.Roll($"Loot {tier}", rng).Count(p => p.Blueprint == "Schematic"));
            Assert.InRange(hits, 1, n / 100);
        }
    }

    // design/plan/world.md「經濟」的表：DF 賣的價錢除以 4，重量照密度
    [Theory]
    [InlineData("Wood", 0.75, 2)]
    [InlineData("Coal", 0.75, 5)]
    [InlineData("CopperOre", 1.5, 14)]
    [InlineData("TinOre", 1.5, 26)]
    [InlineData("IronOre", 6, 20)]
    [InlineData("SilverOre", 7.5, 39)]
    [InlineData("BronzeIngot", 6.25, 5)]
    [InlineData("IronIngot", 12.5, 5)]
    [InlineData("SteelIngot", 37.5, 5)]
    public void 材料的原價與重量照表(string blueprint, double value, int weight)
    {
        var o = GameObjectFactory.Create(blueprint);
        Assert.Equal((value, weight), (o.ValueEach, o.Weight));
    }
}
