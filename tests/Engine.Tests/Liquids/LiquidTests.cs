using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// D4-3 液體與容器。用測試自己的液體，數值不跟著遊戲的資料變
public class LiquidTests
{
    public LiquidTests()
    {
        TestData.Load();
        Liquid.LoadXml("""
            <liquids>
              <liquid Name="TestWater" DisplayName="水" Adjective="摻水" Color="Blue" Evaporativity="2" Value="1" />
              <liquid Name="TestSalt" DisplayName="鹽" Adjective="鹹" Color="White" Evaporativity="0" />
              <liquid Name="TestHoney" DisplayName="蜜" Adjective="甜" Color="Yellow" Weight="0.5" Value="2" Dangerous="true" />
            </liquids>
            """);
        GameObjectFactory.LoadXml("""
            <objects>
              <object Name="TestSkin" Inherits="Item">
                <part Name="Render" DisplayName="皮袋" />
                <part Name="Physics" Takeable="true" Weight="1" />
                <part Name="LiquidVolume" MaxVolume="64" CanSeal="true" />
              </object>
            </objects>
            """);
    }

    private static LiquidVolume Skin(string contents = "", int volume = 0)
    {
        var v = GameObjectFactory.Create("TestSkin").GetPart<LiquidVolume>()!;
        (v.Contents, v.Volume) = (contents, volume);
        return v;
    }

    private static GameState Quiet()
    {
        var g = new GameState(5);
        TestData.NeverTired(g);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    [Fact]
    public void 照份數混合_名字跟著變()
    {
        var a = Skin("TestWater:1000", 30);
        var b = Skin("TestSalt:1000", 10);
        Assert.Equal(10, a.Take(b, 99));
        Assert.Equal((40, "TestSalt:250;TestWater:750"), (a.Volume, a.Contents));
        Assert.Equal("鹹的水", a.LiquidName);
        Assert.Equal("皮袋［鹹的水 40 份］", a.Parent.Name);
        Assert.False(a.IsPure("TestWater"));
        Assert.Equal(("", "皮袋［空］"), (b.Contents, b.Parent.Name));
    }

    [Fact]
    public void 成分加起來永遠是1000_再少也算有()
    {
        var a = Skin("TestWater:1000", 0);
        a.MaxVolume = 100000;
        a.Volume = 50000;
        a.Take(Skin("TestSalt:1000", 1), 1);
        Assert.Equal("TestSalt:1;TestWater:999", a.Contents);
        var rng = new Random(1);
        for (var i = 0; i < 300; i++)
        {
            a.Take(Skin(rng.Next(2) == 0 ? "TestHoney:1000" : "TestSalt:400;TestWater:600", rng.Next(1, 40)), rng.Next(1, 50));
            Assert.Equal(1000, a.Parts.Sum(p => p.Permille));
        }
    }

    [Fact]
    public void 裝不下的不倒_重量與價值照份數()
    {
        var a = Skin("TestHoney:1000", 60);
        var b = Skin("TestHoney:1000", 20);
        Assert.Equal(4, a.Take(b, 20));
        Assert.Equal((64, 16), (a.Volume, b.Volume));
        Assert.Equal((33, 128.01), (a.Parent.Weight, a.Parent.ValueEach));
    }

    [Fact]
    public void 封口之後只能打開封口()
    {
        var g = Quiet();
        var v = Skin("TestWater:1000", 5);
        g.Bag.Add(v.Parent);
        Assert.Contains(g.ActionsFor(v.Parent), a => a.Command == LiquidVolume.Drink);
        g.Perform(v.Parent, LiquidVolume.Seal);
        Assert.Equal((true, 1L), (v.Sealed, g.TurnsSurvived));
        Assert.DoesNotContain(g.ActionsFor(v.Parent), a => a.Command is LiquidVolume.Drink or LiquidVolume.Pour or LiquidVolume.Fill);
        g.Perform(v.Parent, LiquidVolume.Seal);
        Assert.False(v.Sealed);
    }

    private sealed class Taster : Part, IHandle<DrankLiquidEvent>
    {
        public List<(string, int)> Tasted { get; } = new();
        public bool HandleEvent(DrankLiquidEvent e) { Tasted.Add((e.Liquid, e.Permille)); return true; }
    }

    [Fact]
    public void 喝一份_每種成分各自起作用_危險的先問()
    {
        var g = Quiet();
        var taster = g.Player.AddPart(new Taster());
        var v = Skin("TestHoney:700;TestWater:300", 5);
        g.Bag.Add(v.Parent);
        Assert.NotEqual("", g.ActionsFor(v.Parent).Single(a => a.Command == LiquidVolume.Drink).Warning);
        g.Perform(v.Parent, LiquidVolume.Drink);
        Assert.Equal(new[] { ("TestHoney", 700), ("TestWater", 300) }, taster.Tasted);
        Assert.Equal((4, 1L), (v.Volume, g.TurnsSurvived));
    }

    [Fact]
    public void 倒在地上變一灘_再倒會混進去_可以裝回來()
    {
        var g = Quiet();
        var at = (g.Player.X, g.Player.Y);
        var water = Skin("TestWater:1000", 40);
        g.Bag.Add(water.Parent);
        g.PourOnGround(water, 30, at);
        g.PourOnGround(water, 10, at);
        var pool = Assert.Single(g.Zone.ObjectsAt(at.X, at.Y), o => o.HasPart<LiquidVolume>());
        Assert.Equal(("一灘水", 40, 0L), (pool.Name, pool.GetPart<LiquidVolume>()!.Volume, g.TurnsSurvived));
        g.Perform(pool, LiquidVolume.Collect);
        Assert.Equal((40, 1L), (water.Volume, g.TurnsSurvived));
        Assert.Null(pool.Zone);
    }

    [Fact]
    public void 地上的會乾掉_容器裡的不會_不揮發的留下來()
    {
        var g = Quiet();
        var mixed = Skin("TestSalt:500;TestWater:500", 60);
        // 倒在旁邊：站在裡面會沾到身上
        var (dx, dy) = TestData.FreeDir(g);
        g.PourOnGround(mixed, 60, (g.Player.X + dx, g.Player.Y + dy));
        var pool = g.Zone.ObjectsAt(g.Player.X + dx, g.Player.Y + dy).Select(o => o.GetPart<LiquidVolume>()).First(v => v != null)!;
        var kept = Skin("TestWater:1000", 60);
        g.Bag.Add(kept.Parent);
        for (var i = 0; i < 60; i++) g.Wait();
        Assert.Equal(60, kept.Volume);
        Assert.InRange(pool.Volume, 30, 58);
        Assert.Equal("TestSalt", pool.Primary!.Name);
        // 鹽不會少
        Assert.InRange(pool.Volume * pool.Parts[0].Permille / 1000.0, 28, 32);
    }

    [Fact]
    public void 液體存檔再讀回來()
    {
        var g = Quiet();
        var v = Skin("TestSalt:250;TestWater:750", 12);
        v.Sealed = true;
        g.Bag.Add(v.Parent);
        var path = Path.Combine(Path.GetTempPath(), $"fe-liquid-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!.Bag.Objects.Single(o => o.Blueprint == "TestSkin");
            Assert.Equal("皮袋［鹹的水 12 份，封口］", back.Name);
        }
        finally { File.Delete(path); }
    }
}
