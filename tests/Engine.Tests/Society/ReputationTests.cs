using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W4 偷竊、聲望變動、買賣的聲望修正
public class ReputationTests
{
    public ReputationTests() => TestData.Load();

    private const string Home = "Village:1.1";

    // 旁邊一個別人的箱子，三格外一個看得到的村民
    private static (GameState g, GameObject box, Brain witness) Robbery(params double[] values)
    {
        var g = ConditionTests.Field();
        var v = ConditionTests.Put(g, "Villager", 3, 0, hostile: false);
        v.GetPart<Brain>()!.Faction = Home;
        var box = GameObjectFactory.Create("Chest");
        var items = box.GetPart<Inventory>()!.Objects;
        items.Clear();
        foreach (var value in values)
        {
            var o = GameObjectFactory.Create("Club");
            o.GetPart<Commerce>()!.Value = value;
            o.GetPart<Physics>()!.Owner = Home;
            o.Holder(box);
            items.Add(o);
        }
        box.GetPart<Physics>()!.Owner = Home;
        g.Zone.Add(box, g.Player.X + 1, g.Player.Y);
        return (g, box, v.GetPart<Brain>()!);
    }

    [Theory]
    [InlineData(5, -20)]
    [InlineData(20, -20)]
    [InlineData(100, -100)]
    [InlineData(10_000, -200)] // 最多 10 倍
    public void 偷竊的分數照價值(double value, int points)
    {
        var (g, box, witness) = Robbery(value);
        g.TakeFrom(box, box.GetPart<Inventory>()!.Objects[0]);
        Assert.Equal(0, witness.OpinionOf(g.Player, g.TurnsSurvived));
        g.SettleTheft();
        Assert.Equal(points, witness.OpinionOf(g.Player, g.TurnsSurvived));
        // 溫和的人：偷 5 元不會翻臉，偷 100 元會
        Assert.Equal(points < -50, g.IsHostile(witness.Parent));
        g.SettleTheft();
        Assert.Equal(points, witness.OpinionOf(g.Player, g.TurnsSurvived));
    }

    [Fact]
    public void 一次拿好幾樣照總價值算一次_全部拿走也是()
    {
        var (g, box, witness) = Robbery(30, 40, 50);
        g.TakeAll(box);
        Assert.Empty(box.GetPart<Inventory>()!.Objects);
        Assert.Equal(-120, witness.OpinionOf(g.Player, g.TurnsSurvived));
        Assert.Contains("看到的人把你當成敵人了。", g.Log);
    }

    [Fact]
    public void 拿了東西接著做別的事就算關上()
    {
        var (g, box, witness) = Robbery(100);
        g.TakeFrom(box, box.GetPart<Inventory>()!.Objects[0]);
        g.Wait();
        Assert.Equal(-100, witness.OpinionOf(g.Player, g.TurnsSurvived));
    }

    [Fact]
    public void 開別人的箱子算闖入_自己放進去的拿回來不算偷()
    {
        var (g, box, witness) = Robbery();
        g.OpenedContainer(box);
        Assert.Equal(-25, witness.OpinionOf(g.Player, g.TurnsSurvived));
        var mine = g.Bag.Objects[0];
        g.PutInto(box, mine, 1);
        g.TakeFrom(box, box.GetPart<Inventory>()!.Objects[0]);
        g.SettleTheft();
        Assert.False(witness.HasOpinion(g.Player, OpinionKind.Theft));
    }

    // 開箱 −25，拿走 −20 ×（總價值 ÷ 20，至少 1）；加起來低於 −50 才翻臉
    [Theory]
    [InlineData(false, new double[] { })]
    [InlineData(false, new double[] { 5 })]
    [InlineData(false, new double[] { 25 })]
    [InlineData(false, new double[] { 10, 15 })]
    [InlineData(true, new double[] { 26 })]
    [InlineData(true, new double[] { 10, 16 })]
    public void 開箱再拿_總價值超過二十五才翻臉(bool angry, double[] values)
    {
        var (g, box, witness) = Robbery(values);
        g.OpenedContainer(box);
        Assert.False(g.IsHostile(witness.Parent));
        foreach (var o in box.GetPart<Inventory>()!.Objects.ToList()) g.TakeFrom(box, o);
        g.SettleTheft();
        Assert.Equal(angry, g.IsHostile(witness.Parent));
    }

    [Fact]
    public void 一直偷便宜的東西會累加到翻臉()
    {
        var (g, box, witness) = Robbery(5, 5, 5);
        foreach (var angry in new[] { false, false, true })
        {
            g.TakeFrom(box, box.GetPart<Inventory>()!.Objects[0]);
            g.SettleTheft();
            Assert.Equal(angry, g.IsHostile(witness.Parent));
        }
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 5)]
    public void 打別人的東西_第幾下或剩多少時求援(bool accidental, int nth)
    {
        var tags = accidental ? new[] { DamageTags.Accidental } : Array.Empty<string>();
        var (g, box, witness) = Robbery();
        box.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        for (var i = 1; i < nth; i++) Damage.Deal(box, 1, g.Player, tags);
        Assert.False(witness.HasOpinion(g.Player, OpinionKind.Trespass));
        Damage.Deal(box, 1, g.Player, tags);
        Assert.True(witness.HasOpinion(g.Player, OpinionKind.Trespass));

        var (g2, box2, witness2) = Robbery();
        box2.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        Damage.Deal(box2, accidental ? 700 : 500, g2.Player, tags);
        Assert.False(witness2.HasOpinion(g2.Player, OpinionKind.Trespass));
        Damage.Deal(box2, 1, g2.Player, tags);
        Assert.True(witness2.HasOpinion(g2.Player, OpinionKind.Trespass));
    }

    [Fact]
    public void 打死村長扣聲望約二百_打死村民不扣()
    {
        var seen = new HashSet<int>();
        var rng = new Random(1);
        for (var i = 0; i < 2000; i++) seen.Add(GameState.VaryReputation(-200, rng));
        Assert.Equal((-220, -180), (seen.Min(), seen.Max()));
        Assert.All(seen, v => Assert.Equal(0, v % 5));

        var g = new GameState(3);
        var home = Factions.OfVillage(g.Zone.WX, g.Zone.WY);
        Damage.Deal(g.Zone.Creatures.First(o => o.Blueprint == "Villager"), 1000, g.Player);
        Assert.Equal(0, g.ReputationWith(home));
        Damage.Deal(g.Zone.Creatures.First(o => o.Blueprint == "VillageElder"), 1000, g.Player);
        Assert.InRange(g.ReputationWith(home), -220, -180);
        Assert.Equal(home, Assert.Single(g.ReputationNotes).Faction);
        // 別的生物打死的不算
        var g2 = new GameState(3);
        Damage.Deal(g2.Zone.Creatures.First(o => o.Blueprint == "VillageElder"), 1000, g2.Zone.Creatures.First(o => o.Blueprint == "Goat"));
        Assert.Equal(0, g2.ReputationWith(home));
    }

    [Fact]
    public void 交任務加聲望_開局村第一個五十_其他一百()
    {
        var g = new GameState(3);
        var home = Factions.OfVillage(g.Zone.WX, g.Zone.WY);
        void TurnIn(GameState x)
        {
            var q = TestData.AnyQuest(x);
            x.Quests.Add(q);
            q.Progress = Math.Max(1, q.Need);
            Assert.NotEqual("", x.TurnInQuest(q));
        }
        TurnIn(g);
        Assert.Equal(50, g.ReputationWith(home));
        TurnIn(g);
        Assert.Equal(150, g.ReputationWith(home));
        var (vx, vy) = g.World.Villages[1];
        g.GoTo(vx, vy);
        TurnIn(g);
        Assert.Equal(100, g.ReputationWith(Factions.OfVillage(vx, vy)));
    }

    [Fact]
    public void 變動的訊息_跨級才寫新態度()
    {
        var g = FactionTests.Quiet();
        var home = Factions.OfVillage(g.Zone.WX, g.Zone.WY);
        g.ChangeReputation(home, 200);
        g.ChangeReputation(home, 100);
        g.ChangeReputation(home, -50);
        g.ChangeReputation(home, -1);
        var town = g.VillageName(g.Zone.WX, g.Zone.WY);
        Assert.Equal(new[]
        {
            $"你在{town}的聲望增加 200，現在是 200。", $"你在{town}的聲望增加 100，現在是 300。", $"{town}現在喜歡你。",
            $"你在{town}的聲望減少 50，現在是 250。", $"你在{town}的聲望減少 1，現在是 249。", $"{town}現在對你無所謂。",
        }, g.Log);
        Assert.Equal(new[] { false, true, false, true }, g.ReputationNotes.Select(n => n.Crossed));
        Assert.Contains('G', g.ColorsOf(0));
        Assert.Contains('R', g.ColorsOf(3));
    }

    [Theory]
    [InlineData(-600, 0.14)]
    [InlineData(-250, 0.28)]
    [InlineData(0, 0.35)]
    [InlineData(250, 0.42)]
    [InlineData(600, 0.56)]
    public void 五級聲望的買賣價(int reputation, double factor)
    {
        var g = FactionTests.Quiet();
        g.Player.GetStat(Stats.Charisma)!.BaseValue = 16;
        var trader = FactionTests.Put(g, "Merchant", 5, 5);
        trader.GetPart<Brain>()!.Faction = Home;
        g.Reputations[Home] = reputation;
        var sword = GameObjectFactory.Create("BronzeBattleAxe");
        Assert.Equal(factor, g.TradeFactor(trader), 6);
        Assert.Equal(25 / factor, g.BuyPrice(sword, trader), 6);
        Assert.Equal(25 * factor, g.SellPrice(sword, trader), 6);
    }

    [Fact]
    public void 聲望頁列資料檔的派系與知道的村莊()
    {
        var g = new GameState(3);
        var known = g.KnownFactions;
        Assert.Contains("Beasts", known);
        Assert.Contains(Factions.OfVillage(g.Zone.WX, g.Zone.WY), known);
        var (vx, vy) = g.World.Villages[1];
        Assert.DoesNotContain(Factions.OfVillage(vx, vy), known);
        g.KnownVillages.Add($"{vx}.{vy}");
        Assert.Contains(Factions.OfVillage(vx, vy), g.KnownFactions);
    }
}

file static class Boxes
{
    // Holder 只有引擎能設：放進容器用 Inventory.Add 會併疊，這裡要各自一件
    public static void Holder(this GameObject o, GameObject box) => typeof(GameObject)
        .GetProperty("Holder", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(o, box);
}
