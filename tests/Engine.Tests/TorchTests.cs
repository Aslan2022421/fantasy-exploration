using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W6 火把與火把架：拿在手上點著、燃料、併疊、自動點熄、燒完，村莊的燈與舊存檔補燈
public class TorchTests
{
    public TorchTests() => TestData.Load();

    private static BodySlot Hand(string id) => Body.Slots.Single(s => s.Id == id);

    private static (GameState g, GameObject pile) WithTorches(int count, int turn = 1100)
    {
        var g = ConditionTests.Field();
        DaylightTests.SetTurnOfDay(g, turn);
        var torch = GameObjectFactory.Create("Torch");
        torch.GetPart<Stacker>()!.Count = count;
        return (g, g.Bag.Add(torch));
    }

    private static Torch Held(GameState g) => g.Body.In("LeftHand")!.GetPart<Torch>()!;

    [Fact]
    public void 拿在手上點著_照四格_收起來就熄()
    {
        var (g, pile) = WithTorches(2);
        Assert.False(pile.GetPart<Torch>()!.Lit);
        Assert.False(g.Visible[44, 12]);
        Assert.True(g.Equip(pile, Hand("LeftHand")));
        Assert.True(Held(g).Lit);
        Assert.True(g.Visible[44, 12]);
        Assert.False(g.Visible[45, 12]);
        g.Unequip(Hand("LeftHand"));
        Assert.All(g.Bag.Objects.Where(o => o.HasPart<Torch>()), o => Assert.False(o.GetPart<Torch>()!.Lit));
        // 投擲武器格不算拿在手上
        g.Equip(pile, Hand(Body.ThrownSlot));
        Assert.False(g.Body.In(Body.ThrownSlot)!.GetPart<Torch>()!.Lit);
    }

    [Fact]
    public void 點著每回合燒一份_燃料不同的不併疊()
    {
        var (g, pile) = WithTorches(3);
        g.Equip(pile, Hand("LeftHand"));
        var fuel = Held(g).Fuel;
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.Equal(fuel - 10, Held(g).Fuel);
        g.Unequip(Hand("LeftHand"));
        Assert.Equal(new[] { 1, 2 }, g.Bag.Objects.Where(o => o.HasPart<Torch>()).Select(o => o.Count).Order());
        // 沒點過的收回去照樣併成一疊
        DaylightTests.SetTurnOfDay(g, 600);
        g.Bag.Add(GameObjectFactory.Create("Torch"));
        Assert.Equal(new[] { 1, 3 }, g.Bag.Objects.Where(o => o.HasPart<Torch>()).Select(o => o.Count).Order());
    }

    [Fact]
    public void 地表白天自動熄_晚上自動點_關掉選項就不動()
    {
        var (g, pile) = WithTorches(1, 600);
        g.Equip(pile, Hand("LeftHand"));
        g.Wait();
        Assert.False(Held(g).Lit);
        DaylightTests.SetTurnOfDay(g, 1100);
        Assert.True(Held(g).Lit);
        g.Options.AutoTorch = false;
        DaylightTests.SetTurnOfDay(g, 600);
        g.Wait();
        Assert.True(Held(g).Lit);
    }

    [Fact]
    public void 手動點熄各花一個動作()
    {
        var (g, pile) = WithTorches(1);
        g.Options.AutoTorch = false;
        g.Equip(pile, Hand("LeftHand"));
        var torch = g.Body.In("LeftHand")!;
        var turns = g.TurnsSurvived;
        g.Perform(torch, Torch.PutOut);
        Assert.False(Held(g).Lit);
        Assert.Equal(turns + 1, g.TurnsSurvived);
        g.Perform(torch, Torch.LightIt);
        Assert.True(Held(g).Lit);
        Assert.Equal(turns + 2, g.TurnsSurvived);
        // 背包裡的沒有這兩件事
        Assert.DoesNotContain(g.ActionsFor(g.Bag.Add(GameObjectFactory.Create("Torch"))), a => a.Command is Torch.LightIt or Torch.PutOut);
    }

    [Fact]
    public void 燒完就消失_寫一句_打斷自動動作()
    {
        var (g, pile) = WithTorches(1);
        g.Equip(pile, Hand("LeftHand"));
        Held(g).Fuel = 5;
        Assert.True(g.StartWait(50));
        while (g.TickAuto()) { }
        Assert.Null(g.Body.In("LeftHand"));
        Assert.Contains("你的火把燒完了。", g.Log);
        Assert.Contains("你停下等待，因為火把燒完了。", g.Log);
        Assert.False(g.Visible[43, 12]);
    }

    [Fact]
    public void 世界地圖上不燒()
    {
        var (g, pile) = WithTorches(1);
        g.CanGetLost = false;
        g.Equip(pile, Hand("LeftHand"));
        var fuel = Held(g).Fuel;
        Assert.True(g.EnterWorldMap());
        g.PlayerStep(1, 0);
        Assert.Equal(fuel, Held(g).Fuel);
    }

    [Theory]
    [InlineData(5000, "全新", "熾烈")]
    [InlineData(3500, "燒過一半", "明亮")]
    [InlineData(2000, "快燒完", "昏暗")]
    [InlineData(500, "只剩一點", "將熄")]
    public void 名字寫剩多少(int fuel, string unlit, string lit)
    {
        var torch = GameObjectFactory.Create("Torch");
        torch.GetPart<Torch>()!.Fuel = fuel;
        Assert.Equal($"火把（{unlit}）", torch.Name);
        torch.GetPart<Torch>()!.Set(true);
        Assert.Equal($"火把（{lit}）", torch.Name);
    }

    [Fact]
    public void 每間屋子門外與屋裡各一到兩盞_不擋路()
    {
        foreach (var seed in new[] { 3, 4, 5 })
        {
            var g = new GameState(seed);
            var lamps = g.Zone.AllObjects().Where(o => o.Blueprint == "TorchSconce").ToList();
            var houses = g.Zone.AllObjects().Count(o => o.HasPart<Door>());
            Assert.InRange(lamps.Count, houses * 2, houses * 4);
            Assert.All(lamps, l => Assert.False(l.GetPart<Physics>()!.Solid || l.GetPart<Physics>()!.Takeable));
            var indoors = lamps.Count(l => g.Zone.ObjectsAt(l.X, l.Y).Any(o => o.Blueprint == "WoodFloor"));
            Assert.InRange(indoors, houses, houses * 2);
        }
    }

    [Fact]
    public void 商人固定有四支火把()
    {
        var g = new GameState(3);
        var merchant = g.Zone.Creatures.Single(o => o.Blueprint == "Merchant");
        Assert.True(merchant.GetPart<Inventory>()!.Objects.Where(o => o.Blueprint == "Torch").Sum(o => o.Count) >= 4);
    }

    [Fact]
    public void 舊存檔的村莊補上燈()
    {
        // 種子挑一個鐵匠、藥師後來擺的家具沒有佔到燈的候選角落的，補的位置才會一模一樣（箱子的掉落表改了，村莊的家具會跟著換，種子要重挑；R23 加了小聚落的商人後重挑成 1）
        var g = new GameState(1);
        var before = g.Zone.AllObjects().Where(o => o.Blueprint == "TorchSconce").Select(o => (o.X, o.Y)).Order().ToList();
        foreach (var o in g.Zone.AllObjects().Where(o => o.Blueprint == "TorchSconce").ToList()) g.Zone.Remove(o);
        var path = Path.Combine(Path.GetTempPath(), $"fe-lamp-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 24;
            File.WriteAllText(path, root.ToJsonString());
            var back = SaveGame.Load(path)!;
            Assert.Equal(before, back.Zone.AllObjects().Where(o => o.Blueprint == "TorchSconce").Select(o => (o.X, o.Y)).Order());
        }
        finally { File.Delete(path); }
    }
}
