using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 地上的液體（D4-4）：滑、黏、沾濕、染色、清潔、流血與濺血
public class PuddleTests
{
    public PuddleTests() => TestData.Load();

    private static LiquidVolume Pour(GameState g, string liquid, int volume, int dx, int dy)
    {
        var made = GameObjectFactory.Create("Pool");
        var v = made.GetPart<LiquidVolume>()!;
        (v.Contents, v.Volume) = ($"{liquid}:1000", volume);
        v.Refresh();
        g.Zone.Add(made, g.Player.X + dx, g.Player.Y + dy);
        return v;
    }

    private static GameObject Skin(GameState g, string contents, int volume)
    {
        var skin = PotionHelp.Give(g, "EmptyWaterskin");
        var v = skin.GetPart<LiquidVolume>()!;
        (v.Contents, v.Volume) = (contents, volume);
        return skin;
    }

    [Theory]
    [InlineData("Slime", 1, 5)]
    [InlineData("Slime", 30, 9)]
    [InlineData("Slime", 199, 15)]
    [InlineData("Sap", 1, 1)]
    [InlineData("Sap", 500, 10)]
    [InlineData("Slime", 100000, 24)]
    public void 難度照份數(string liquid, int volume, int difficulty)
    {
        var v = new LiquidVolume { MaxVolume = LiquidVolume.Open, Contents = $"{liquid}:1000", Volume = volume };
        var l = Liquid.Get(liquid);
        Assert.Equal(difficulty, l.Slippery ? v.SlipDifficulty(l, 1000) : v.StickDifficulty(l, 1000));
    }

    [Fact]
    public void 踩到黏液沒過就滑一格_過了不滑_涉水深度不滑()
    {
        foreach (var (volume, high, slips) in new[] { (50, false, true), (50, true, false), (300, false, false) })
        {
            var g = PotionHelp.Field();
            Pour(g, "Slime", volume, 1, 0);
            var x = g.Player.X;
            PotionHelp.Rig(g, high);
            g.PlayerStep(1, 0);
            // 擲最小：往北滑
            Assert.Equal(slips ? (x + 1, 11) : (x + 1, 12), (g.Player.X, g.Player.Y));
            Assert.Equal(slips, g.Log.Contains("你踩到黏液，滑了一下！"));
        }
    }

    [Fact]
    public void 黏怪不怕滑也不怕黏()
    {
        var g = PotionHelp.Field();
        PotionHelp.Rig(g, high: false);
        Pour(g, "Slime", 50, 5, 0);
        Pour(g, "Sap", 50, 6, 0);
        var slime = PotionHelp.Put(g, "Slime", 4, 0);
        g.Zone.TryMove(slime, g.Player.X + 5, g.Player.Y);
        g.Zone.TryMove(slime, g.Player.X + 6, g.Player.Y);
        g.Wait();
        Assert.False(slime.HasEffect<StuckEffect>());
        Assert.DoesNotContain(g.Log, l => l.Contains("滑了一下"));
    }

    [Fact]
    public void 踩到樹液黏住_掙脫了才走得開_那一灘沒了就脫困()
    {
        var g = PotionHelp.Field();
        var sap = Pour(g, "Sap", 300, 1, 0);
        var x = g.Player.X;
        PotionHelp.Rig(g, high: false);
        g.PlayerStep(1, 0);
        var stuck = g.Player.GetEffect<StuckEffect>()!;
        Assert.Equal((x + 1, sap.StickDifficulty(Liquid.Get("Sap"), 1000)), (g.Player.X, stuck.SaveTarget));
        g.PlayerStep(1, 0);
        Assert.Equal(x + 1, g.Player.X);
        PotionHelp.Rig(g, high: true);
        g.PlayerStep(1, 0);
        Assert.Equal(x + 2, g.Player.X);
        Assert.False(g.Player.HasEffect<StuckEffect>());

        PotionHelp.Rig(g, high: false);
        g.PlayerStep(-1, 0);
        Assert.True(g.Player.HasEffect<StuckEffect>());
        g.Zone.Remove(sap.Parent);
        g.Wait();
        Assert.False(g.Player.HasEffect<StuckEffect>());
    }

    [Fact]
    public void 自動走路繞開樹液()
    {
        var g = PotionHelp.Field();
        for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) g.Zone.Seen[x, y] = true;
        for (var dy = -3; dy <= 3; dy++) Pour(g, "Sap", 50, 3, dy);
        var goal = g.Player.X + 6;
        Assert.True(g.StartWalkTo(goal, g.Player.Y));
        while (g.TickAuto()) Assert.False(g.Zone.StopsAutoWalk(g.Player.X, g.Player.Y));
        Assert.Equal(goal, g.Player.X);
    }

    [Fact]
    public void 倒在身上會沾濕_慢慢乾_東西的名字寫得出來_乾了恢復()
    {
        var g = PotionHelp.Field();
        g.Equip(PotionHelp.Give(g, "IronHelmet"), Body.Slots.Single(s => s.Id == "Head"));
        var skin = Skin(g, "Water:1000", 60);
        g.PourOnSelf(skin.GetPart<LiquidVolume>()!, 60);
        Assert.True(skin.GetPart<LiquidVolume>()!.Empty);
        var wet = g.Player.GetEffect<LiquidCoveredEffect>()!;
        Assert.InRange(wet.Volume, 30, LiquidVolume.Exposure(g.Player));
        Assert.Equal("溼了", wet.Name);
        Assert.Equal("鐵盔（溼了）", g.Body.In("Head")!.Name);
        // 只有水：不用洗
        Assert.False(g.AnythingToClean);
        for (var i = 0; i < 100 && g.Player.HasEffect<LiquidCoveredEffect>(); i++)
        {
            g.PlayerStep(i % 2 == 0 ? 1 : -1, 0);
            g.PlayerStep(0, i % 2 == 0 ? 1 : -1);
        }
        Assert.Equal("鐵盔", g.Body.In("Head")!.Name);
    }

    [Fact]
    public void 沾到污泥會染在裝備上_生物不會_用水洗得掉_花一個動作一份水()
    {
        var g = PotionHelp.Field();
        g.Equip(PotionHelp.Give(g, "IronHelmet"), Body.Slots.Single(s => s.Id == "Head"));
        var helmet = g.Body.In("Head")!;
        LiquidStainedEffect.Stain(helmet, new LiquidVolume { MaxVolume = 99, Contents = "Blood:1000", Volume = 2 });
        LiquidCoveredEffect.Cover(g.Player, "Sludge:1000", 5);
        Assert.Equal(("鐵盔（染了血）", "沾著污泥"), (helmet.Name, g.Player.GetEffect<LiquidCoveredEffect>()!.Name));
        var skin = Skin(g, "Water:1000", 10);
        var before = g.TurnsSurvived;
        g.Perform(skin, LiquidVolume.Clean);
        Assert.Equal((9, before + 1, "鐵盔"), (skin.GetPart<LiquidVolume>()!.Volume, g.TurnsSurvived, helmet.Name));
        Assert.False(g.Player.HasEffect<LiquidEffect>());
        Assert.Contains("你用水洗掉自己、鐵盔上的污泥、血。", g.Log);
        Assert.DoesNotContain(g.ActionsFor(skin), a => a.Command == LiquidVolume.Clean);
        // 洗下來的在腳下
        Assert.NotNull(g.Zone.PoolAt(g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 髒的液體不能拿來洗()
    {
        var g = PotionHelp.Field();
        LiquidCoveredEffect.Cover(g.Player, "Blood:1000", 5);
        Assert.DoesNotContain(g.ActionsFor(Skin(g, "Slime:1000", 10)), a => a.Command == LiquidVolume.Clean);
        Assert.DoesNotContain(g.ActionsFor(Skin(g, "Slime:900;Water:100", 10)), a => a.Command == LiquidVolume.Clean);
        Assert.Contains(g.ActionsFor(Skin(g, "Slime:100;Water:900", 10)), a => a.Command == LiquidVolume.Clean);
    }

    [Fact]
    public void 著火時淋水會降溫_淋樹液燒得更旺()
    {
        int After(string liquid)
        {
            var g = PotionHelp.Field();
            Thermal.Change(g.Player, 500);
            g.PourOnSelf(Skin(g, $"{liquid}:1000", 60).GetPart<LiquidVolume>()!, 60);
            return Thermal.Of(g.Player);
        }
        Assert.True(After("Water") < 350);
        Assert.True(After("Sap") > 525);
    }

    [Fact]
    public void 火把沾溼會熄_溼的點不著_乾了又行()
    {
        var g = PotionHelp.Field();
        var torch = PotionHelp.Give(g, "Torch");
        g.Equip(torch, Body.Slots.Single(s => s.Id == "LeftHand"));
        torch = g.Body.In("LeftHand")!;
        g.Options.AutoTorch = false;
        torch.GetPart<Torch>()!.Set(true);
        LiquidCoveredEffect.Cover(torch, "Water:1000", 1);
        Assert.False(torch.GetPart<Torch>()!.Lit);
        g.Perform(torch, Torch.LightIt);
        Assert.Equal((false, "火把溼了，點不著。"), (torch.GetPart<Torch>()!.Lit, g.Log[^1]));
        for (var i = 0; i < 40; i++) g.Wait();
        g.Perform(torch, Torch.LightIt);
        Assert.True(torch.GetPart<Torch>()!.Lit);
    }

    [Theory]
    [InlineData("Wolf", "Blood")]
    [InlineData("Slime", "Slime")]
    [InlineData("Treant", "Sap")]
    [InlineData("Skeleton", null)]
    public void 流血會留下牠的那種液體(string blueprint, string? liquid)
    {
        var g = PotionHelp.Field();
        var o = PotionHelp.Put(g, blueprint, 5, 0);
        o.GetStat(Stats.Hitpoints)!.BaseValue = 9999;
        for (var i = 0; i < 200; i++)
        {
            o.ApplyEffect(new BleedingEffect { SaveTarget = 99 });
            g.Wait();
        }
        var found = g.Zone.AllObjects().Select(p => p.GetPart<LiquidVolume>()).Where(v => v is { IsPool: true, Empty: false }).SelectMany(v => v!.Parts.Select(p => p.Liquid.Name)).Distinct().ToList();
        Assert.Equal(liquid == null ? new List<string>() : new List<string> { liquid }, found);
        if (liquid == "Blood") Assert.Contains(g.Zone.AllObjects(), p => p.Name == "一灘血");
    }

    [Fact]
    public void 純的血跡不會乾_倒出來的會()
    {
        var g = PotionHelp.Field();
        g.Zone.PutPool(GameObjectFactory.Create("BloodSplash"), 60, 12, new Random(1));
        g.PourOnGround(Skin(g, "Blood:1000", 5).GetPart<LiquidVolume>()!, 5, (g.Player.X + 1, g.Player.Y));
        for (var i = 0; i < 1500; i++) g.Actions.RunSegment(() => new[] { g.Zone }, g.Player, _ => 1000);
        for (var i = 0; i < 6000 && g.Zone.PoolAt(g.Player.X + 1, g.Player.Y) != null; i++) g.Actions.RunSegment(() => new[] { g.Zone }, g.Player, _ => 1000);
        Assert.Equal(1, g.Zone.PoolAt(60, 12)!.Volume);
        Assert.Null(g.Zone.PoolAt(g.Player.X + 1, g.Player.Y));
    }

    [Fact]
    public void 倒在污泥裡金屬生鏽_精金與皮的不會_淺的不會()
    {
        foreach (var (volume, rusts) in new[] { (300, true), (100, false) })
        {
            var g = PotionHelp.Field();
            g.Bag.Objects.Clear();
            g.Body.Equipped.Clear();
            PotionHelp.Give(g, "IronHelmet");
            PotionHelp.Give(g, "AdamantHelmet");
            PotionHelp.Give(g, "LeatherCap");
            Pour(g, "Sludge", volume, 0, 0);
            PotionHelp.Rig(g, high: false);
            g.Player.ApplyEffect(new ProneEffect());
            Assert.Equal(rusts ? new[] { "IronHelmet" } : Array.Empty<string>(), g.Bag.Objects.Where(o => o.IsRusted).Select(o => o.Blueprint));
            Assert.Equal(rusts, g.Log.Contains("污泥濺進嘴裡，滿嘴鐵鏽味。"));
        }
    }

    [Fact]
    public void 喝黏液混亂_喝污泥中毒_喝樹液恢復疲勞()
    {
        var g = PotionHelp.Field();
        g.Player.AddPart(new Fatigue());
        g.Perform(Skin(g, "Slime:1000", 2), LiquidVolume.Drink);
        Assert.Equal((5, 7), (g.Player.GetEffect<ConfusedEffect>()!.Level, g.Player.GetEffect<ConfusedEffect>()!.MentalPenalty));
        g.Perform(Skin(g, "Sludge:1000", 2), LiquidVolume.Drink);
        Assert.Equal("(1d2+2)d2", g.Player.GetEffect<PoisonedEffect>()!.DamageDice);
        var fatigue = g.Player.GetPart<Fatigue>()!;
        fatigue.Recover(Fatigue.Max);
        fatigue.Recover(-10000);
        g.Perform(Skin(g, "Sap:1000", 2), LiquidVolume.Drink);
        Assert.InRange(fatigue.Value, 9000, 9100);
        Assert.Equal((3, 8), Dice.Range("(1d2+2)d2"));
    }

    [Fact]
    public void 危險的液體走進去之前先問一次()
    {
        Liquid.LoadXml("""<liquids><liquid Name="TestAcid" DisplayName="酸" Color="LightGreen" DangerousToTouch="true" /></liquids>""");
        var g = PotionHelp.Field();
        Pour(g, "TestAcid", 5, 1, 0);
        var x = g.Player.X;
        g.PlayerStep(1, 0);
        Assert.Equal((x, "東邊是一灘酸，看起來很危險。再往東走一次就走進去。"), (g.Player.X, g.Log[^1]));
        g.PlayerStep(1, 0);
        Assert.Equal(x + 1, g.Player.X);
    }

    [Fact]
    public void 一疊拆開時液體照數量分_乾了併回去()
    {
        var g = PotionHelp.Field();
        g.Bag.Objects.Clear();
        var pile = PotionHelp.Give(g, "IronDagger", 4);
        LiquidCoveredEffect.Cover(pile, "Water:1000", 4);
        var one = pile.Split(1);
        Assert.Equal((1, 3), (one.GetEffect<LiquidCoveredEffect>()!.Volume, pile.GetEffect<LiquidCoveredEffect>()!.Volume));
        g.Bag.Add(one);
        for (var i = 0; i < 60; i++) g.Wait();
        Assert.Equal(4, Assert.Single(g.Bag.Objects).Count);
    }

    [Fact]
    public void 存檔再讀回來還是沾著_染著_黏著()
    {
        var g = PotionHelp.Field();
        LiquidCoveredEffect.Cover(g.Player, "Sludge:1000", 7);
        var helmet = PotionHelp.Give(g, "IronHelmet");
        LiquidStainedEffect.Stain(helmet, new LiquidVolume { MaxVolume = 99, Contents = "Blood:1000", Volume = 2 });
        g.Zone.PutPool(GameObjectFactory.Create("SludgePuddle"), 60, 12, new Random(1));
        g.Player.ApplyEffect(new StuckEffect { Duration = 9, HeldBy = 77 });
        var back = ConditionTests.Reload(g);
        Assert.Equal(("Sludge:1000", 7), (back.Player.GetEffect<LiquidCoveredEffect>()!.Contents, back.Player.GetEffect<LiquidCoveredEffect>()!.Volume));
        Assert.Contains(back.Bag.Objects, o => o.Name == "鐵盔（染了血）");
        Assert.Equal(77, back.Player.GetEffect<StuckEffect>()!.HeldBy);
        var pool = back.Zone.PoolAt(60, 12)!;
        Assert.Equal((g.Zone.PoolAt(60, 12)!.Volume, true, "一灘污泥"), (pool.Volume, pool.Lasting, pool.Parent.Name));
    }

    // 第 41 版（這次改動之前）的存檔讀得進來：身上是乾的，地上原本的水照舊
    [Fact]
    public void 舊存檔讀得進來()
    {
        var g = PotionHelp.Field();
        g.Zone.Add(GameObjectFactory.Create("WaterPool300"), 60, 12);
        var path = Path.Combine(Path.GetTempPath(), $"fe-puddle-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            File.WriteAllText(path, File.ReadAllText(path).Replace($"\"FormatVersion\":{SaveGame.FormatVersion}", "\"FormatVersion\":41").Replace("\"Lasting\":\"False\"", ""));
            var back = SaveGame.Load(path)!;
            Assert.Equal((300, "Water:1000"), (back.Zone.PoolAt(60, 12)!.Volume, back.Zone.PoolAt(60, 12)!.Contents));
            Assert.False(back.Player.HasEffect<LiquidEffect>());
            back.PlayerStep(1, 0);
        }
        finally { File.Delete(path); }
    }
}
