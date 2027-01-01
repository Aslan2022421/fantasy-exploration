using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 測試模式（GameState.Testing）：去任何地方、叫出生物與物品、作弊開關、存檔分開放
public class TestModeTests
{
    public TestModeTests() => TestData.Load();

    private static GameState Testing(bool field = true)
    {
        var g = field ? ConditionTests.Field() : new GameState(5);
        g.StartTesting();
        return g;
    }

    private static TestSwitch Switch(string tag) => GameState.TestSwitches.Single(s => s.Tag == tag);

    private static void Set(GameState g, string tag, bool on)
    {
        if (g.IsOn(Switch(tag)) != on) g.Toggle(Switch(tag));
    }

    // ---- 作弊開關 ----

    [Fact]
    public void 平常的局不是測試_測試的局一開始開著無敵()
    {
        Assert.False(ConditionTests.Field().IsTest);
        var g = Testing();
        Assert.True(g.IsTest);
        Assert.Equal(new[] { "無敵" }, GameState.TestSwitches.Where(g.IsOn).Select(s => s.Name));
    }

    [Fact]
    public void 無敵受再多傷都留一點_關掉就會死()
    {
        var g = Testing();
        Damage.Deal(g.Player, 10_000);
        Assert.Equal((false, 1), (g.PlayerDead, g.Player.Stat(Stats.Hitpoints)));
        Damage.Deal(g.Player, 10_000);
        Assert.False(g.PlayerDead);
        Set(g, TestTags.NoDeath, false);
        Damage.Deal(g.Player, 10_000);
        Assert.True(g.PlayerDead);
    }

    [Fact]
    public void 不會疲勞_打開時消除原本的_之後不增加()
    {
        var g = Testing();
        var tired = g.Player.GetPart<Fatigue>() ?? g.Player.AddPart(new Fatigue());
        tired.Value = 40_000;
        Set(g, TestTags.NoFatigue, true);
        for (var i = 0; i < 20; i++) g.Wait();
        Assert.Equal(0, tired.Value);
        Set(g, TestTags.NoFatigue, false);
        for (var i = 0; i < 20; i++) g.Wait();
        Assert.True(tired.Value > 0);
    }

    [Fact]
    public void 無視負重_超過上限也走得動()
    {
        var g = Testing();
        g.TestGive("IronOre", 200);
        Assert.True(g.Player.IsOverburdened);
        Set(g, TestTags.NoWeight, true);
        Assert.False(g.Player.IsOverburdened);
        var x = g.Player.X;
        g.PlayerStep(1, 0);
        Assert.Equal(x + 1, g.Player.X);
    }

    [Fact]
    public void 存檔讀回來_還是測試的局_開關不變()
    {
        var g = Testing();
        Set(g, TestTags.NoWeight, true);
        Set(g, TestTags.NoDeath, false);
        var back = ConditionTests.Reload(g);
        Assert.True(back.IsTest);
        Assert.Equal(GameState.TestSwitches.Select(g.IsOn), GameState.TestSwitches.Select(back.IsOn));
    }

    // ---- 去哪裡 ----

    [Fact]
    [Trait("Speed", "Slow")]
    public void 每一種地形都到得了_同一種再選一次換一區_不花時間()
    {
        var g = Testing(field: false);
        var start = g.Actions.Segments;
        var lands = g.TestLands();
        Assert.Equal(lands.Count, lands.Select(l => l.Name).Distinct().Count());
        Assert.Contains(lands, l => l.Name == "果林");
        foreach (var l in lands)
        {
            if (!l.Exists) { Assert.False(g.TestGoToLand(l.Land)); continue; }
            Assert.True(g.TestGoToLand(l.Land), l.Name);
            Assert.Equal(l.Land, g.World.TerrainAt(g.Zone.WX, g.Zone.WY));
            var first = g.Zone.Id;
            Assert.True(g.TestGoToLand(l.Land), l.Name);
            Assert.Equal(l.Land, g.World.TerrainAt(g.Zone.WX, g.Zone.WY));
            Assert.NotEqual(first, g.Zone.Id);
        }
        Assert.Equal(start, g.Actions.Segments);
    }

    [Fact]
    public void 聚落_據點_遺跡都到得了_從世界地圖也可以()
    {
        var g = Testing(field: false);
        Assert.Equal((g.World.Villages.Count, 70, g.World.Ruins.All.Count), (g.TestTowns().Count, g.TestLairs().Count, g.TestRuins().Count));
        foreach (var p in new[] { g.TestTowns()[^1], g.TestLairs()[0], g.TestRuins()[0] })
        {
            g.TestGoTo(p.WX, p.WY);
            Assert.Equal((p.WX, p.WY, Zone.SurfaceZ), (g.Zone.WX, g.Zone.WY, g.Zone.Z));
        }
        g.TestGoTo(g.TestHome.WX, g.TestHome.WY);
        Assert.True(g.EnterWorldMap());
        g.TestGoTo(g.TestHome.WX, g.TestHome.WY);
        Assert.False(g.OnWorldMap);
    }

    [Fact]
    public void 地下每一層都到得了_落在走得出去的地方_回得了地表()
    {
        var g = Testing(field: false);
        g.TestGoToLand("WorldGrassland");
        var (wx, wy) = (g.Zone.WX, g.Zone.WY);
        foreach (var depth in new[] { 1, 7, 20, ZoneManager.MaxZ - Zone.SurfaceZ })
        {
            g.TestGoToDepth(depth);
            Assert.Equal((wx, wy, depth), (g.Zone.WX, g.Zone.WY, g.Zone.Depth));
            var reach = ZoneBuilder.Reachable(g.Zone, g.Player.X, g.Player.Y);
            Assert.Contains(g.World.CaveOpenings(wx, wy, g.Zone.Z), p => reach[p.x, p.y]);
        }
        g.TestGoToDepth(0);
        Assert.Equal((wx, wy, 0), (g.Zone.WX, g.Zone.WY, g.Zone.Depth));
    }

    [Fact]
    public void 打開世界地圖_全部標上_日誌不一處一處提示()
    {
        var g = Testing(field: false);
        g.NewJournalEntries();
        g.TestReveal();
        Assert.All(g.World.Villages, v => Assert.True(g.KnowsVillage(v.x, v.y)));
        Assert.All(g.World.Lairs.All, l => Assert.True(g.KnowsLair(l.WX, l.WY)));
        Assert.All(g.World.Ruins.All, r => Assert.True(g.KnowsRuin(r.WX, r.WY)));
        Assert.Empty(g.NewJournalEntries());
    }

    // ---- 叫出東西 ----

    [Fact]
    public void 找得到生物與物品_打一部分的字也行_不列冒險者()
    {
        Assert.Contains(GameState.TestKinds(true, "巨蛙"), k => k.Blueprint == "GiantFrog");
        Assert.Equal(new[] { "DriedMango", "Mango" }, GameState.TestKinds(false, "芒果").Select(k => k.Blueprint).Order());
        Assert.Contains(GameState.TestKinds(false, "mango"), k => k.Blueprint == "Mango");
        Assert.Empty(GameState.TestKinds(true, "沒有這種東西"));
        Assert.DoesNotContain(GameState.TestKinds(true, ""), k => k.Blueprint is "NewAdventurer" or "Creature" or "Animal");
    }

    // 每一種都叫得出來、跑幾回合、存讀檔都不會出錯
    [Fact]
    [Trait("Speed", "Slow")]
    public void 每一種生物都放得出來_過幾回合不會出錯()
    {
        foreach (var k in GameState.TestKinds(true, ""))
        {
            var g = Testing();
            for (var x = g.Player.X + 2; x < g.Player.X + 5; x++) g.Zone.Add(GameObjectFactory.Create("ShallowWater"), x, g.Player.Y);
            Assert.True(g.TestSpawn(k.Blueprint, 2) == 2, k.Blueprint);
            Assert.Equal(2, g.Zone.Creatures.Count(o => o.Blueprint == k.Blueprint));
            for (var i = 0; i < 3; i++) g.Wait();
        }
    }

    [Fact]
    public void 每一種物品都拿得到_數量對_存讀檔都在()
    {
        var g = Testing();
        var kinds = GameState.TestKinds(false, "");
        foreach (var k in kinds)
        {
            int Have() => g.Bag.Objects.Where(o => o.Blueprint == k.Blueprint).Sum(o => o.Count);
            var before = Have();
            g.TestGive(k.Blueprint, 3);
            Assert.True(Have() - before == 3, $"{k.Blueprint}：{before} → {Have()}");
        }
        var back = ConditionTests.Reload(g);
        Assert.Equal(g.Bag.Objects.Sum(o => o.Count), back.Bag.Objects.Sum(o => o.Count));
    }

    [Fact]
    public void 水裡的生物附近沒有水就不放_世界地圖上不放()
    {
        var g = Testing();
        Assert.Equal(0, g.TestSpawn("RiverFish", 1));
        Assert.Contains("附近沒有放得下河魚的地方", g.Log[^1]);
        var map = Testing(field: false);
        map.TestGoToLand("WorldGrassland");
        foreach (var c in map.Zone.Creatures.Where(o => o != map.Player).ToList()) map.Zone.Remove(c);
        Assert.True(map.EnterWorldMap());
        Assert.Equal(0, map.TestSpawn("Wolf", 1));
    }

    // ---- 任務聲望 ----

    // 有的聚落託不出某一種（例如不產東西），所以多看幾個世界；接得到的都要做得完
    [Fact]
    [Trait("Speed", "Slow")]
    public void 每一種委託都接得到_找得到人_做得到可以回報_完成有報酬()
    {
        var got = new HashSet<string>();
        for (var seed = 1; seed <= 6; seed++)
            foreach (var (word, name) in GameState.TestQuestKinds)
            {
                var g = new GameState(seed);
                g.StartTesting();
                if (!g.TestTakeQuest(word)) { Assert.Contains($"「{name}」", g.Log[^1]); continue; }
                got.Add(word);
                var q = Assert.Single(g.TestQuests);
                Assert.Equal(word, q.Word);
                g.TestGoToPerson(q);
                var id = q.IsDelivery ? q.ReceiverId : q.GiverId;
                Assert.Contains(g.Zone.Creatures, o => o.Id == id && Math.Max(Math.Abs(o.X - g.Player.X), Math.Abs(o.Y - g.Player.Y)) <= 2);
                // 要送的東西丟了也拿得回來
                if (q.IsDelivery) g.Bag.Objects.Remove(g.HeldFor(q)!);
                Assert.True(g.TestMakeReady(q), $"{seed} {word}");
                var (xp, things) = (g.Xp, g.Bag.Objects.Sum(o => o.Count));
                Assert.True(g.TestFinishQuest(q));
                Assert.True(q.Done && g.Xp > xp, $"{seed} {word}");
                Assert.Empty(g.TestQuests);
            }
        Assert.Equal(GameState.TestQuestKinds.Select(k => k.Word).Order(), got.Order());
    }

    [Fact]
    public void 不在聚落裡接不到委託()
    {
        var g = Testing(field: false);
        g.TestGoToLand("WorldGrassland");
        Assert.False(g.TestTakeQuest("letter"));
        Assert.Contains("要在聚落裡", g.Log[^1]);
    }

    [Fact]
    public void 聲望調到每一級()
    {
        var g = Testing();
        var faction = g.KnownFactions[0];
        foreach (var v in GameState.TestReputations)
        {
            g.TestSetReputation(faction, v);
            Assert.Equal(v, g.ReputationWith(faction));
        }
        Assert.Equal(new[] { -2, -1, 0, 1, 2 }, GameState.TestReputations.Select(GameState.ReputationLevel));
    }

    // ---- 地圖 ----

    [Fact]
    public void 整張看得見_關掉就恢復()
    {
        var g = Testing(field: false);
        int Seen() => g.Visible.Cast<bool>().Count(v => v);
        var before = Seen();
        g.TestToggleSight();
        Assert.Equal(Zone.Width * Zone.Height, Seen());
        g.Wait();
        Assert.Equal(Zone.Width * Zone.Height, Seen());
        g.TestToggleSight();
        Assert.InRange(Seen(), 1, Zone.Width * Zone.Height - 1);
        Assert.True(before < Zone.Width * Zone.Height);
    }

    [Fact]
    public void 清掉敵人_不敵對的留著_沒有經驗()
    {
        var g = Testing();
        ConditionTests.Put(g, "Wolf", 3, 0);
        ConditionTests.Put(g, "Goblin", -3, 0);
        var goat = ConditionTests.Put(g, "Goat", 0, 3, hostile: false);
        g.TestClearFoes();
        Assert.Equal(new[] { goat }, g.Zone.Creatures.Where(o => o != g.Player));
        Assert.Equal(0, g.Xp);
        g.TestClearFoes();
        Assert.Contains("沒有敵人", g.Log[^1]);
    }

    [Fact]
    public void 植物全部變熟()
    {
        var g = Testing(field: false);
        g.TestGoToLand("WorldReedMarsh");
        List<Harvestable> Plants() => g.Zone.AllObjects().Select(o => o.GetPart<Harvestable>()).OfType<Harvestable>().ToList();
        Assert.Contains(Plants(), h => !h.Ripe);
        g.TestRipen();
        Assert.All(Plants(), h => Assert.True(h.Ripe && !h.Parent.Name.Contains("沒熟")));
    }

    [Fact]
    public void 重新生成_內容換一批_路與樓梯不變_隔壁與世界不變_存讀檔還是換過的()
    {
        var g = Testing(field: false);
        g.TestGoToLand("WorldGrassland");
        static string Print(Zone z, Func<GameObject, bool> wanted) => string.Join('|', z.AllObjects().Where(o => !o.HasTag("Player") && wanted(o)).Select(o => $"{o.Blueprint}{o.X},{o.Y}"));
        static bool Fixed(GameObject o) => o.HasTag("Road") || o.HasTag("Stairs");
        var (wx, wy) = (g.Zone.WX, g.Zone.WY);
        var (all, kept, beside) = (Print(g.Zone, _ => true), Print(g.Zone, Fixed), Print(g.World.GetZone(wx + 1, wy, Zone.SurfaceZ), _ => true));
        var lairs = g.World.Lairs.All.Select(l => l.Id).ToList();
        Assert.True(g.TestRegenerate());
        Assert.Equal((wx, wy), (g.Zone.WX, g.Zone.WY));
        Assert.NotEqual(all, Print(g.Zone, _ => true));
        Assert.Equal(kept, Print(g.Zone, Fixed));
        Assert.Equal(beside, Print(g.World.GetZone(wx + 1, wy, Zone.SurfaceZ), _ => true));
        Assert.Equal(lairs, g.World.Lairs.All.Select(l => l.Id));
        Assert.Same(g.Zone, g.World.GetZone(wx, wy, Zone.SurfaceZ));
        Assert.Equal(Print(g.Zone, _ => true), Print(ConditionTests.Reload(g).Zone, _ => true));
        for (var i = 0; i < 5; i++) g.Wait();

        // 地下也可以，落在走得出去的地方；聚落不行
        g.TestGoToDepth(3);
        Assert.True(g.TestRegenerate());
        Assert.Equal(3, g.Zone.Depth);
        g.TestGoTo(g.TestHome.WX, g.TestHome.WY);
        var home = g.Zone;
        Assert.False(g.TestRegenerate());
        Assert.Same(home, g.Zone);
    }

    // ---- 冒險者 ----

    [Fact]
    public void 補滿_生命疲勞狀態體溫都回來()
    {
        var g = Testing();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        var tired = g.Player.GetPart<Fatigue>() ?? g.Player.AddPart(new Fatigue());
        var before = ConditionTests.Numbers(g.Player);
        tired.Value = 60_000;
        foreach (var c in GameState.TestConditions.Where(c => c.Name is "中毒" or "流血" or "跛腳" or "失明" or "著火")) g.TestAfflict(c, 50);
        g.Wait();
        Assert.True(g.Player.HasEffect<BurningEffect>() && g.Player.HasEffect<BlindEffect>());
        g.TestHeal();
        Assert.Equal((1000, 0), (g.Player.Stat(Stats.Hitpoints), tired.Value));
        Assert.DoesNotContain(g.Player.Effects, e => e.Kind.HasFlag(EffectKind.Negative));
        Assert.Equal(before, ConditionTests.Numbers(g.Player));
        g.Wait();
        Assert.False(g.Player.HasEffect<BurningEffect>());
    }

    [Fact]
    public void 升級_經驗_屬性_錢幣_配方食譜()
    {
        var g = Testing();
        g.TestLevelUp(7);
        Assert.Equal((8, GameState.XpForLevel(8), 7), (g.Level, g.Xp, g.LevelUps.Count));
        g.TestAddXp(5);
        Assert.Equal(GameState.XpForLevel(8) + 5, g.Xp);
        var points = g.AttributePoints;
        g.TestAddPoints(3);
        Assert.Equal(points + 3, g.AttributePoints);
        foreach (var (stat, _) in GameState.Attributes) { g.TestSetAttribute(stat, 30); Assert.Equal(30, g.Player.Stat(stat)); }
        var coins = g.Coins;
        g.TestGive("Coin", 500);
        Assert.Equal(coins + 500, g.Coins);
        g.TestLearnAll();
        Assert.All(Recipes.All, r => Assert.True(g.Knows(r)));
        Assert.All(CookbookRecipes.All, d => Assert.True(g.KnowsDish(d)));
    }

    [Fact]
    public void 每一種狀態都掛得上_名字不重複_時間過了不會卡住()
    {
        Assert.Equal(GameState.TestConditions.Count, GameState.TestConditions.Select(c => c.Name).Distinct().Count());
        foreach (var c in GameState.TestConditions)
        {
            var g = Testing();
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
            g.TestAfflict(c, 5);
            Assert.DoesNotContain(g.Log, l => l.Contains("沒有作用"));
            Assert.Contains(g.Log, l => l.StartsWith("你"));
            for (var i = 0; i < 10; i++) g.Wait();
            Assert.False(g.Player.CannotAct, c.Name);
        }
    }

    // ---- 時間與天氣 ----

    [Fact]
    public void 跳到幾點_村民照作息_冒險者不累_再跳回白天都起來()
    {
        var g = Testing(field: false);
        var tired = g.Player.GetPart<Fatigue>()?.Value;
        g.TestGoToHour(22);
        Assert.Equal((22, 0), (g.Now.Hour, g.Now.Minute));
        List<GameObject> Folk() => g.Zone.Creatures.Where(o => o.GetPart<Brain>() is { BedX: >= 0, BedUp: false }).ToList();
        Assert.NotEmpty(Folk());
        Assert.All(Folk().Where(o => o.Blueprint != WorkHouses.Guard), o => Assert.True(o.HasEffect<AsleepEffect>(), o.Name));
        Assert.Equal(tired, g.Player.GetPart<Fatigue>()?.Value);
        g.TestGoToHour(12);
        Assert.Equal(12, g.Now.Hour);
        Assert.All(Folk().Where(o => o.Blueprint != WorkHouses.Guard), o => Assert.False(o.HasEffect<AsleepEffect>(), o.Name));
        for (var i = 0; i < 5; i++) g.Wait();
    }

    [Fact]
    public void 過幾天_採過的植物長回來_世界地圖上也能跳()
    {
        var g = Testing();
        g.Zone.Add(GameObjectFactory.Create("Dirt"), g.Player.X + 1, g.Player.Y);
        var plant = GameObjectFactory.Create("MintPlant");
        g.Zone.Add(plant, g.Player.X + 1, g.Player.Y);
        g.Perform(plant, Harvestable.Harvest);
        Assert.False(plant.GetPart<Harvestable>()!.Ripe);
        var (turns, at) = (g.TurnsSurvived, (g.Player.X, g.Player.Y));
        g.TestPassTime(31L * Calendar.TurnsPerDay);
        Assert.Equal((turns + 31 * Calendar.TurnsPerDay, at), (g.TurnsSurvived, (g.Player.X, g.Player.Y)));
        Assert.True(plant.GetPart<Harvestable>()!.Ripe);
        Assert.True(g.EnterWorldMap());
        var hour = (g.Now.Hour + 5) % 24;
        g.TestGoToHour(hour);
        Assert.True(g.OnWorldMap && g.Now.Hour == hour);
    }

    [Fact]
    public void 指定天氣_存讀檔還在_照原本的就解除()
    {
        var g = Testing();
        Assert.Equal(Sky.Clear, g.SkyOver(g.Zone));
        g.TestSetSky(Sky.Snow);
        Assert.Equal(Sky.Snow, g.SkyOver(g.Zone));
        Assert.Contains("下起大雪了。", g.Log);
        Assert.Equal(Sky.Snow, ConditionTests.Reload(g).TestSky);
        g.TestSetSky(Sky.Rain);
        Assert.Equal(Sky.Rain, g.SkyOver(g.Zone));
        g.TestSetSky(null);
        Assert.Null(g.TestSky);
    }

    // ---- 存檔 ----

    [Fact]
    public void 存取點_想留幾個都行_死了存檔還在_放棄才全部刪掉()
    {
        var saves = Path.Combine(Path.GetTempPath(), $"fe-testmode-{Guid.NewGuid():N}");
        try
        {
            var g = Testing();
            g.SavePath = SaveGame.NewSlot(Path.Combine(saves, "test"), DateTime.Now);
            SaveGame.Save(g, g.SavePath);
            var when = DateTime.Now;
            for (var i = 0; i < 3; i++) SaveGame.Save(g, SaveGame.NewPoint(g.SavePath, when));
            Assert.Equal(3, SaveGame.Points(g.SavePath).Count);
            Assert.Single(SaveGame.Slots(Path.Combine(saves, "test")));

            var back = SaveGame.Load(SaveGame.Points(g.SavePath)[0].Path)!;
            Assert.Equal((g.TurnsSurvived, g.Player.X, true), (back.TurnsSurvived, back.Player.X, back.IsTest));

            Set(g, TestTags.NoDeath, false);
            // 真的在回合裡燒死，才會走到記死亡的那一步
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1;
            g.TestAfflict(GameState.TestConditions.Single(c => c.Name == "著火"), 0);
            for (var i = 0; i < 5; i++) g.Wait();
            Assert.True(g.PlayerDead);
            Assert.True(File.Exists(g.SavePath));
            Assert.Equal(3, SaveGame.Points(g.SavePath).Count);

            back.SavePath = g.SavePath;
            back.Abandon();
            Assert.Empty(SaveGame.Slots(Path.Combine(saves, "test")));
            Assert.Empty(SaveGame.Points(g.SavePath));
        }
        finally { Directory.Delete(saves, recursive: true); }
    }

    [Fact]
    public void 測試的存檔不會列在平常的清單裡()
    {
        var saves = Path.Combine(Path.GetTempPath(), $"fe-testmode-{Guid.NewGuid():N}");
        try
        {
            var g = Testing();
            SaveGame.Save(g, SaveGame.NewSlot(Path.Combine(saves, "test"), DateTime.Now));
            Assert.Empty(SaveGame.Slots(saves));
            Assert.Single(SaveGame.Slots(Path.Combine(saves, "test")));
        }
        finally { Directory.Delete(saves, recursive: true); }
    }
}
