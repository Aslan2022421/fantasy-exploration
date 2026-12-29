using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 疲勞值、六個狀態與各自的影響、舊存檔（design/plan/world.md「疲勞與休息」）
public class FatigueTests
{
    public FatigueTests() => TestData.Load();

    internal static (GameState g, Fatigue f) Tired(int value = 0)
    {
        var g = ConditionTests.Field();
        var f = g.Player.AddPart(new Fatigue());
        f.Recover(-value);
        g.Warnings.Clear();
        return (g, f);
    }

    [Theory]
    [InlineData(0, "精力飽滿")]
    [InlineData(1, "精力充足")]
    [InlineData(17999, "精力充足")]
    [InlineData(18000, "略感疲勞")]
    [InlineData(36000, "明顯疲勞")]
    [InlineData(54000, "嚴重疲勞")]
    [InlineData(71999, "嚴重疲勞")]
    [InlineData(72000, "極度疲勞")]
    public void 六個狀態的界線(int value, string name) => Assert.Equal(name, new Fatigue { Value = value }.StageName);

    [Theory]
    [InlineData(100)]
    [InlineData(200)]
    public void 每回合加二十_跟迅捷無關(int speed)
    {
        var (g, f) = Tired();
        g.Player.GetStat(Stats.Speed)!.BaseValue = speed;
        var start = g.TurnsSurvived;
        while (g.TurnsSurvived < start + 10) g.Wait();
        Assert.Equal(200, f.Value);
    }

    [Fact]
    public void 三千六百回合滿_不會超過()
    {
        Assert.Equal(3600, Fatigue.Max / Fatigue.PerTurn);
        var (g, f) = Tired(Fatigue.Max - 10);
        g.Wait();
        Assert.Equal(Fatigue.Max, f.Value);
        f.Recover(100000);
        Assert.Equal(0, f.Value);
    }

    [Fact]
    public void 略感疲勞只寫一句_不打斷()
    {
        var (g, f) = Tired(Fatigue.SlightAt - 20);
        Assert.True(g.StartWait(5));
        Assert.True(g.TickAuto());
        Assert.Equal(FatigueStage.Slight, f.Stage);
        Assert.Contains("你有點累了。", g.Log);
        Assert.Empty(g.Warnings);
        Assert.False(g.Player.HasEffect<TiredEffect>());
    }

    [Theory]
    [InlineData(Fatigue.ObviousAt, "明顯疲勞")]
    [InlineData(Fatigue.SevereAt, "嚴重疲勞")]
    [InlineData(Fatigue.Max, "極度疲勞")]
    public void 變重的時候停下等待_跳警告_不會自然回血(int at, string name)
    {
        var (g, _) = Tired(at - 20);
        Assert.True(g.StartWait(5));
        Assert.False(g.TickAuto());
        Assert.Equal(name, Assert.Single(g.Warnings).Title);
        Assert.Equal(name, g.Player.GetEffect<TiredEffect>()!.Name);
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 3;
        Assert.False(g.StartRest());
        var regen = g.Player.GetPart<NaturalHealing>()!;
        regen.RegenCounter = 0;
        g.Wait();
        Assert.Equal(0, regen.RegenCounter);
    }

    [Fact]
    public void 嚴重疲勞移動速度降到七十三_恢復就退回()
    {
        var (g, f) = Tired(Fatigue.SevereAt - 1);
        Assert.Equal(100, g.PlayerMoveSpeed);
        f.Recover(-1);
        Assert.Equal(73, g.PlayerMoveSpeed);
        f.Recover(-Fatigue.Max);
        Assert.Equal(73, g.PlayerMoveSpeed);
        f.Recover(Fatigue.Max);
        Assert.Equal(100, g.PlayerMoveSpeed);
        Assert.Empty(g.Player.Effects);
    }

    [Fact]
    public void 躺著時換狀態_站起來速度還是對的()
    {
        var (g, f) = Tired(Fatigue.Max);
        g.Player.ApplyEffect(new ProneEffect());
        f.Recover(1);
        g.Player.RemoveEffect(g.Player.GetEffect<ProneEffect>()!);
        Assert.Equal(73, g.PlayerMoveSpeed);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(Fatigue.SevereAt - 1, 0, 0)]
    [InlineData(Fatigue.SevereAt, 0.2, 0.3)]
    public void 嚴重疲勞四分之一機率失手(int value, double least, double most)
    {
        var (g, _) = Tired(value);
        var rng = new Random(3);
        Assert.InRange(Enumerable.Range(0, 2000).Count(_ => Fatigue.Fumbles(g.Player, rng)) / 2000.0, least, most);
        Assert.False(Fatigue.Fumbles(ConditionTests.Put(g, "Wolf", 3, 0), rng));
        Assert.Equal((1, 1, 3), (Fatigue.Fumbled(1), Fatigue.Fumbled(2), Fatigue.Fumbled(7)));
    }

    [Fact]
    public void 失手寫在訊息裡()
    {
        var (g, f) = Tired(Fatigue.SevereAt);
        var foe = ConditionTests.Put(g, "Wolf", 1, 0);
        foe.ApplyEffect(new ParalyzedEffect { Duration = 9000 });
        for (var i = 0; i < 200 && !g.Log.Any(l => l.Contains("失手了")); i++) g.PlayerStep(1, 0);
        Assert.Contains(g.Log, l => l.Contains("失手了") && l.Contains("造成"));
        f.Recover(Fatigue.Max);
        g.Log.Clear();
        for (var i = 0; i < 60; i++) g.PlayerStep(1, 0);
        Assert.DoesNotContain(g.Log, l => l.Contains("失手了"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 射箭與投擲也會失手_恢復就不會(bool shoot)
    {
        var (g, f) = Tired(Fatigue.SevereAt);
        g.Player.GetStat(Stats.Agility)!.BaseValue = 2_000_016;
        g.Player.GetStat(Stats.Strength)!.BaseValue = 26;
        var foe = ConditionTests.Put(g, "Wolf", 4, 0);
        foe.ApplyEffect(new ParalyzedEffect { Duration = 9000 });
        var supply = GameObjectFactory.Create(shoot ? "WoodenArrow" : "CopperDagger");
        supply.GetPart<Stacker>()!.Count = 500;
        g.Bag.Add(supply);
        if (!shoot) Assert.True(g.Equip(supply, Body.Slots.Single(s => s.Id == Body.ThrownSlot)));
        TestData.Look(g);
        void Attack()
        {
            if (shoot) g.Fire(foe.X, foe.Y);
            else g.Throw(foe.X, foe.Y);
        }
        for (var i = 0; i < 200 && !g.Log.Any(l => l.Contains("失手了")); i++) Attack();
        Assert.Contains(g.Log, l => l.Contains("失手了") && l.Contains("造成"));
        f.Recover(Fatigue.Max);
        g.Log.Clear();
        for (var i = 0; i < 40; i++) Attack();
        Assert.Contains(g.Log, l => l.Contains("造成"));
        Assert.DoesNotContain(g.Log, l => l.Contains("失手了"));
    }

    [Fact]
    public void 極度疲勞會累死()
    {
        var (g, _) = Tired(Fatigue.Max);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 4;
        for (var i = 0; i < 1000 && !g.PlayerDead; i++) g.Wait();
        Assert.True(g.PlayerDead);
        Assert.Equal("累死", g.DeathCause);
    }

    [Fact]
    public void 太累不能上世界地圖_走到一半太累就只能下來()
    {
        var g = new GameState(5, openField: true) { CanGetLost = false };
        var f = g.Player.GetPart<Fatigue>()!;
        f.Recover(-Fatigue.ObviousAt);
        Assert.False(g.EnterWorldMap());
        Assert.Contains("你累得走不了遠路。", g.Log);
        f.Recover(Fatigue.Max);
        Assert.True(g.EnterWorldMap());
        // 草原一格 300 回合，一回合 20
        g.PlayerStep(1, 0);
        Assert.InRange(f.Value, 5900, 7600);
        f.Recover(-Fatigue.ObviousAt);
        var x = g.Player.X;
        g.PlayerStep(1, 0);
        Assert.Equal(x, g.Player.X);
        Assert.True(g.LeaveWorldMap());
    }

    [Fact]
    public void 睡床鋪時疲勞停住_不恢復()
    {
        var (g, f) = Tired(5000);
        var bed = ConditionTests.Put(g, "Bed", 0, 0);
        Assert.True(g.Sleep(bed, 150));
        while (g.TickAuto()) { }
        Assert.InRange(f.Value, 5000, 5020);
    }

    [Fact]
    public void 疲勞跟著存檔()
    {
        var (g, _) = Tired(Fatigue.SevereAt + 5);
        var back = ConditionTests.Reload(g);
        Assert.Equal(Fatigue.SevereAt + 5, back.Player.GetPart<Fatigue>()!.Value);
        Assert.Equal(73, back.PlayerMoveSpeed);
        back.Player.GetPart<Fatigue>()!.Recover(Fatigue.Max);
        Assert.Equal(100, back.PlayerMoveSpeed);
    }

    // 第 54 版：飽食與水分、極餓（迅捷 −10）、吸血鬼（三項 +16）、口渴減半的餐點、能吃的屍體
    [Fact]
    public void 舊存檔的飽食與水分換成疲勞從零開始_極餓與吸血鬼退回_屍體不能吃()
    {
        var g = new GameState(5, openField: true);
        var me = g.Player;
        var (speed, strength) = (me.Stat(Stats.Speed), me.Stat(Stats.Strength));
        me.ApplyEffect(new IngredientMealEffect { LessFatigue = true, Duration = Effect.Indefinite });
        g.Bag.Add(GameObjectFactory.Create("Corpse"));
        me.GetStat(Stats.Speed)!.Bonus -= 10;
        me.GetStat(Stats.Strength)!.Bonus += 16;
        var path = Path.Combine(Path.GetTempPath(), $"fe-tired-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 54;
            var parts = root["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()).Single(o => (string?)o!["Blueprint"] == "Adventurer")!["Parts"]!.AsArray();
            parts.Remove(parts.Single(p => (string?)p!["Type"] == "Fatigue"));
            var meal = parts.Single(p => (string?)p!["Type"] == "IngredientMealEffect")!.AsObject();
            meal.Remove("LessFatigue");
            meal["LessThirst"] = "True";
            parts.Add(new JsonObject { ["Type"] = "Stomach", ["Food"] = "0", ["Water"] = "9000" });
            parts.Add(new JsonObject { ["Type"] = "FamishedEffect", ["Duration"] = "9999", ["Shifts"] = "Speed:-10" });
            parts.Add(new JsonObject { ["Type"] = "VampireEffect", ["Duration"] = "9999", ["Shifts"] = "Strength:16" });
            var bag = parts.Single(p => (string?)p!["Type"] == "Inventory")!["@Objects"]!.AsArray();
            bag.Single(o => (string?)o!["Blueprint"] == "Corpse")!["Parts"]!.AsArray().Add(new JsonObject { ["Type"] = "Food" });
            File.WriteAllText(path, root.ToJsonString());
            var back = SaveGame.Load(path)!;
            for (var again = 0; again < 2; again++)
            {
                Assert.Equal(0, back.Player.GetPart<Fatigue>()!.Value);
                Assert.Equal((speed, strength), (back.Player.Stat(Stats.Speed), back.Player.Stat(Stats.Strength)));
                Assert.True(Assert.Single(back.Player.Effects) is IngredientMealEffect { LessFatigue: true });
                Assert.False(back.Bag.Objects.Single(o => o.Blueprint == "Corpse").HasPart<Food>());
                SaveGame.Save(back, path);
                back = SaveGame.Load(path)!;
            }
        }
        finally { File.Delete(path); }
    }
}
