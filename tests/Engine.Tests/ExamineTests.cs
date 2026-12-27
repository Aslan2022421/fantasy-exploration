using FantasyExploration.Engine;
using static FantasyExploration.Engine.Tests.PotionHelp;

namespace FantasyExploration.Engine.Tests;

// D7-2 鑑定：認得與不認得的樣子、檢查的結果、賣價、商人代認、存檔
public class ExamineTests
{
    public ExamineTests() => TestData.Load();

    [Theory]
    [InlineData(16, 1, -1)]
    [InlineData(16, 6, 0)]
    [InlineData(16, 7, 1)]
    [InlineData(16, 17, 1)]
    [InlineData(16, 18, 4)]
    [InlineData(16, 44, 5)]
    [InlineData(16, 73, 8)]
    [InlineData(16, 95, 9)]
    [InlineData(16, 96, 10)]
    [InlineData(0, 14, 0)]
    [InlineData(0, 15, 1)]
    [InlineData(0, 44, 2)]
    [InlineData(0, 55, 3)]
    [InlineData(0, 67, 4)]
    [InlineData(0, 78, 6)]
    [InlineData(0, 86, 7)]
    [InlineData(0, 89, 8)]
    [InlineData(0, 99, 9)]
    [InlineData(0, 100, 10)]
    [InlineData(-50, 17, 0)]
    [InlineData(-50, 18, 1)]
    [InlineData(35, 2, 4)]
    [InlineData(500, 2, 4)]
    public void 檢查照評分與擲出的數字(int rating, int n, int expected) => Assert.Equal(expected, GameState.ExamineResult(rating, n));

    [Fact]
    public void 智力十六檢查藥水失手百分之六() => Assert.Equal(6, Enumerable.Range(1, 100).Count(n => GameState.ExamineResult(16, n) <= 0));

    [Fact]
    public void 不認得的寫瓶子顏色_同一種子一樣_不同藥不一樣()
    {
        var (a, b) = (Field(7), Field(7));
        var names = All.Select(p => Give(a, p).Name).ToList();
        Assert.Equal(names, All.Select(p => Give(b, p).Name));
        Assert.Equal(All.Length, names.Distinct().Count());
        Assert.All(names, n => Assert.EndsWith("色的藥水", n));
        Assert.All(a.Bag.Objects.Where(o => All.Contains(o.Blueprint)), o =>
        {
            Assert.Equal("藥水", o.Category);
            Assert.StartsWith("小玻璃瓶裡", o.Description);
            Assert.Equal(a.BottleOf(o.GetPart<Tonic>()!.Kind).Color, o.GetPart<Render>()!.ShownColor);
        });
        Assert.NotEqual(names, All.Select(p => Give(Field(8), p).Name));
    }

    [Fact]
    public void 認得一瓶_背包_地上_商人身上_拆出來的都寫真名_瓶子顏色不變()
    {
        var g = Field();
        var mine = Give(g, "SalvePotion", 3);
        var ground = GameObjectFactory.Create("SalvePotion");
        g.Zone.Add(ground, 41, 12);
        var trader = Put(g, "Merchant", 0, 1);
        var sold = trader.GetPart<Inventory>()!.Add(GameObjectFactory.Create("SalvePotion"));
        var color = mine.GetPart<Render>()!.ShownColor;
        var apart = mine.Split(1);
        foreach (var o in new[] { mine, ground, sold, apart }) Assert.EndsWith("色的藥水", o.BaseName);
        g.SettleExamine(mine, 5, sips: false);
        Assert.StartsWith("你認出", g.Log[^1]);
        foreach (var o in new[] { mine, ground, sold, apart })
        {
            Assert.Equal("癒傷藥水", o.BaseName);
            Assert.Equal(color, o.GetPart<Render>()!.ShownColor);
        }
        Assert.DoesNotContain(g.ActionsFor(mine), a => a.Command == Examiner.Examine);
        Assert.EndsWith("色的藥水", Give(g, "BlazePotion").Name);
    }

    // 拿著不認得的藥做各種事，訊息裡都不能出現真名
    [Fact]
    public void 撿_丟_投擲_自動撿_裝備組_買賣的訊息都不洩漏真名()
    {
        var g = Field();
        SureThrow(g);
        var pile = Give(g, "SalvePotion", 6);
        g.Drop(pile, 2);
        g.Drop(pile, 1);
        g.PickUp(g.Zone.ObjectsAt(40, 12).First(o => o.Blueprint == "SalvePotion"));
        g.SetAutoPick(pile, true);
        g.SetImportant(pile, true);
        g.SetImportant(pile, false);
        g.SetNote(pile, "試試看");
        g.DeleteNote(pile);
        pile = g.Bag.Objects.First(o => o.Blueprint == "SalvePotion");
        Assert.True(g.Equip(pile, Body.Slots.Single(s => s.Id == Body.ThrownSlot)));
        var set = g.SaveLoadout();
        g.Throw(45, 12);
        g.Throw(45, 12);
        g.Unequip(Body.Slots.Single(s => s.Id == Body.ThrownSlot));
        foreach (var o in g.Bag.Objects.Where(o => o.Blueprint == "SalvePotion").ToList()) g.Drop(o);
        g.EquipLoadout(set);
        Assert.Contains("背包裡沒有", g.Log[^1]);
        var trader = Put(g, "Merchant", 0, 1);
        var stock = trader.GetPart<Inventory>()!;
        stock.Add(GameObjectFactory.Create("SalvePotion"));
        var coins = GameObjectFactory.Create("Coin");
        coins.GetPart<Stacker>()!.Count = 500;
        g.Bag.Add(coins);
        Assert.True(g.Trade(trader, new[] { (stock.Objects.Single(o => o.Blueprint == "SalvePotion"), 1) }, Array.Empty<(GameObject, int)>()));
        var hand = g.Bag.Objects.Single(o => o.Blueprint == "SalvePotion");
        Assert.True(g.Equip(hand, Body.Slots.Single(s => s.Id == "LeftHand")));
        Assert.Contains(g.Log, l => l.Contains("色的藥水"));
        Assert.DoesNotContain(g.Log, l => l.Contains("癒傷"));
    }

    // 丟得遠、丟得準
    private static void SureThrow(GameState g)
    {
        g.Player.GetStat(Stats.Agility)!.BaseValue = 2_000_016;
        g.Player.GetStat(Stats.Strength)!.BaseValue = 26;
    }

    [Fact]
    public void 任務報酬的藥水也寫瓶子顏色()
    {
        var g = Field();
        var potions = Enumerable.Range(1, 60).SelectMany(id => g.RewardsOf(new Quest { Id = id, GiverZone = g.Zone.Id })).SelectMany(r => r).Where(o => o.HasPart<Tonic>()).ToList();
        Assert.NotEmpty(potions);
        Assert.All(potions, o => Assert.EndsWith("色的藥水", o.BaseName));
    }

    [Fact]
    public void 檢查花一個動作_沒進展_喝到自己()
    {
        var g = Field();
        var salve = Give(g, "SalvePotion", 3);
        var before = g.Actions.Segments;
        g.Perform(salve, Examiner.Examine);
        Assert.Equal(before + ActionManager.SegmentsPerTurn, g.Actions.Segments);

        var blaze = Give(g, "BlazePotion", 2);
        g.SettleExamine(blaze, 0, sips: false);
        Assert.EndsWith("讓你摸不著頭緒。", g.Log[^1]);
        Assert.Equal(2, blaze.Count);
        Assert.False(blaze.IsBroken);
        g.SettleExamine(blaze, -1, sips: true);
        Assert.Equal(1, blaze.Count);
        Assert.True(g.Player.HasEffect<BlazeEffect>());
        Assert.Contains(g.Log, l => l.StartsWith("你不小心喝到了"));
        Assert.Equal("熾血藥水", blaze.Name);
    }

    [Fact]
    public void 混亂時看懂也以為弄壞了_其實沒事()
    {
        var g = Field();
        var salve = Give(g, "SalvePotion");
        g.Player.ApplyEffect(new ConfusedEffect { Duration = 20 });
        g.SettleExamine(salve, 8, sips: false);
        Assert.StartsWith("你以為把", g.Log[^1]);
        Assert.False(salve.GetPart<Examiner>()!.Understood);
    }

    // 遊戲裡還沒有要檢查又會壞的東西，用測試自己的
    private static void LoadRelic() => GameObjectFactory.LoadXml("""
            <objects><object Name="TestRelic" Inherits="Equipment">
              <part Name="Render" DisplayName="測試古物" /><part Name="Examiner" Complexity="3" Unknown="怪東西" />
              <part Name="Commerce" Value="100" />
            </object></objects>
            """);

    // 一疊只壞一個；只看懂一半時還是寫代稱
    [Fact]
    public void 會壞的東西失手就壞掉_懂一部分()
    {
        LoadRelic();
        var g = Field();
        var relic = Give(g, "TestRelic", 3);
        Assert.Equal("怪東西", relic.BaseName);
        var full = g.SellPrice(relic);
        g.SettleExamine(relic, 0, sips: false);
        Assert.Equal(2, relic.Count);
        Assert.Contains(g.Bag.Objects, o => o.Blueprint == "TestRelic" && o.IsBroken);
        g.SettleExamine(relic, 2, sips: false);
        Assert.Equal("你對怪東西有了一點頭緒。", g.Log[^1]);
        Assert.Equal("怪東西", relic.BaseName);
        Assert.Equal(full * 2, g.SellPrice(relic), 6);
        g.SettleExamine(relic, 2, sips: false);
        Assert.EndsWith("讓你摸不著頭緒。", g.Log[^1]);
        g.SettleExamine(relic, 9, sips: false);
        Assert.Equal("測試古物", relic.BaseName);
        Assert.Equal(full * 10, g.SellPrice(relic), 6);
        g.Understand("TestRelic", 1);
        Assert.Equal(3, g.UnderstandingOf("TestRelic"));
    }

    [Fact]
    public void 別人的東西檢查前先問_弄壞算闖入一次_之前偷過才翻臉()
    {
        LoadRelic();
        var g = Field();
        var keeper = Put(g, "Villager", 0, 2);
        var village = Factions.OfVillage(g.Zone.WX, g.Zone.WY);
        keeper.GetPart<Brain>()!.Faction = village;
        var salve = GameObjectFactory.Create("SalvePotion");
        salve.GetPart<Physics>()!.Owner = village;
        g.Zone.Add(salve, 41, 12);
        Assert.Contains("檢查可能會弄壞", g.ActionsFor(salve).Single(a => a.Command == Examiner.Examine).Warning);
        Assert.Equal("", g.ActionsFor(Give(g, "BlazePotion")).Single(a => a.Command == Examiner.Examine).Warning);
        Assert.Equal('X', g.ActionsFor(salve).Single(a => a.Command == Examiner.Examine).Key);
        var relic = GameObjectFactory.Create("TestRelic");
        relic.GetPart<Physics>()!.Owner = village;
        g.Zone.Add(relic, 41, 12);
        g.SettleExamine(relic, 1, sips: false);
        var brain = keeper.GetPart<Brain>()!;
        Assert.False(brain.HasOpinion(g.Player, OpinionKind.Trespass));
        g.SettleExamine(relic, 0, sips: false);
        Assert.True(relic.IsBroken);
        // 記一筆闖入（−25），小事不計較（W4「動村民的東西」）
        Assert.True(brain.HasOpinion(g.Player, OpinionKind.Trespass));
        Assert.False(g.IsHostile(keeper));

        // 之前偷過（−30）的，加起來低於 −50 就翻臉
        var other = Field();
        var angry = Put(other, "Villager", 0, 2);
        angry.GetPart<Brain>()!.Faction = village;
        angry.GetPart<Brain>()!.AddOpinion(other.Player, OpinionKind.Theft, other.TurnsSurvived, 1.5);
        Assert.False(other.IsHostile(angry));
        var second = GameObjectFactory.Create("TestRelic");
        second.GetPart<Physics>()!.Owner = village;
        other.Zone.Add(second, 41, 12);
        other.SettleExamine(second, 0, sips: false);
        Assert.True(other.IsHostile(angry));
    }

    [Fact]
    public void 不認得的賣一成_商人的貨原價_付兩枚請商人認()
    {
        var g = Field();
        var trader = Put(g, "Merchant", 0, 1);
        var salve = Give(g, "SalvePotion");
        Assert.Equal(4 * g.TradeFactor(trader), g.SellPrice(salve, trader), 6);
        Assert.Equal(40 / g.TradeFactor(trader), g.BuyPrice(salve, trader), 6);
        Assert.Equal(2, GameState.IdentifyCost(salve));
        Assert.True(g.CanIdentify(trader, salve));
        Assert.False(g.CanIdentify(Put(g, "Villager", 1, 0), salve));
        Assert.False(g.PayToIdentify(trader, salve));
        Assert.Contains("還差 2 枚", g.Log[^1]);
        Give(g, "Coin", 5);
        var had = GameState.CoinsOf(trader);
        Assert.True(g.PayToIdentify(trader, salve));
        Assert.Equal((3, had + 2), (g.Coins, GameState.CoinsOf(trader)));
        Assert.Equal("癒傷藥水", salve.Name);
        Assert.Equal(40 * g.TradeFactor(trader), g.SellPrice(salve, trader), 6);
        Assert.False(g.CanIdentify(trader, salve));
    }

    [Fact]
    public void 存檔記得認得哪些_沒有這一項的存檔讀得進來()
    {
        var g = Field();
        Give(g, "SalvePotion");
        Give(g, "BlazePotion");
        g.Understand("SalvePotion");
        var unknown = g.NameOf("BlazePotion");
        var path = Path.Combine(Path.GetTempPath(), $"fe-know-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Contains(back.Bag.Objects, o => o.Name == "癒傷藥水");
            Assert.Equal(unknown, back.Bag.Objects.Single(o => o.Blueprint == "BlazePotion").Name);
            var old = File.ReadAllText(path).Replace("\"Understanding\":{\"SalvePotion\":1},", "");
            Assert.DoesNotContain("Understanding", old);
            File.WriteAllText(path, old);
            Assert.EndsWith("色的藥水", SaveGame.Load(path)!.Bag.Objects.Single(o => o.Blueprint == "SalvePotion").Name);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 沒有做的三種哪裡都不會出現()
    {
        Assert.Equal(All.Length, Enum.GetValues<TonicKind>().Length);
        Assert.Equal(All.Append("Potion").Order(), GameObjectFactory.Names.Where(n => GameObjectFactory.Get(n).Parts.Any(p => p.Name == "Tonic")).Order());
        Assert.Empty(Populations.MissingReferences());
    }
}
