using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 會接續的委託：藥師用你採回來的藥草做好草藥膏，隔天託你送到長不出那種藥草的聚落（SalveQuest）
public class SalveTests
{
    public SalveTests() => TestData.Load();

    private const string Salve = "HerbSalve";

    private static Conversation Pick(Conversation c, string id, params (string, string)[] with) => ErrandTests.Pick(c, id, with);

    // 藥師託採 herb 的村子，接下、採了 count 份，還沒交
    private static (GameState g, Quest gather) Gathered(int count, Func<string, bool> herb)
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.ToList())
            {
                g.GoTo(v.x, v.y);
                if (!VillageTrades.HasApothecary(g.World, v.x, v.y)) continue;
                if (g.OfferQuest(q => q.Kind == QuestKind.Gather && herb(q.Item) && g.GiverOf(q)!.Blueprint == "Apothecary") is not { } q) continue;
                g.AcceptQuest(q);
                var o = GameObjectFactory.Create(q.Item);
                o.GetPart<Stacker>()!.Count = count;
                g.Bag.Add(o);
                return (g, q);
            }
        }
        throw new InvalidOperationException("找不到託採藥的藥師");
    }

    // 照對話交 count 份；回傳他說的話
    private static string HandIn(GameState g, Quest q, int count)
    {
        var talk = Pick(new Conversation(g, g.GiverOf(q)!), "you.done.gather", ("thing", q.TargetName));
        talk.Options.Single(o => o.Label.StartsWith($"交 {count} 份")).Do();
        g.TurnInQuest(q, 0, talk.Handing);
        return talk.Text;
    }

    private static bool Brews(string item) => item is "Yarrow" or "Aloe";

    // 交了 7 份、過一天、答應送；箱子裡是 3 份
    private static (GameState g, Quest q) Carrying()
    {
        var (g, gather) = Gathered(7, Brews);
        HandIn(g, gather, 7);
        GoblinAgainTests.Days(g, 1);
        var q = g.OffersHere.Single(o => o.Before == gather.Id);
        Pick(Pick(new Conversation(g, g.GiverOf(q)!), "you.salve"), "you.accept");
        return (g, q);
    }

    private static int Jars(GameObject who) => who.GetPart<Inventory>()!.Objects.Where(o => o.Blueprint == Salve).Sum(o => o.Count);

    [Fact]
    public void 從採藥走到送到_隔天才做好_進對方的貨()
    {
        var (g, gather) = Gathered(9, Brews);
        var maker = g.GiverOf(gather)!;
        Assert.EndsWith(Speech.Raw("gather.brew").Single(), HandIn(g, gather, 9));
        g = ConditionTests.Reload(g);
        gather = g.Quests.Last();
        maker = g.GiverOf(gather)!;
        // 還沒好：問得到，不列成有事的人，也占一個名額
        Assert.Equal(Speech.Raw("salve.wait").Single(), Pick(new Conversation(g, maker), "you.salve").Text);
        Assert.Equal("", g.MatterText(maker));
        Assert.InRange(g.OffersHere.Count, 0, GameState.MostMatters - 1);
        // 晚幾天才來也不算遲
        GoblinAgainTests.Days(g, 5);
        var q = g.OffersHere.Single(o => o.Before == gather.Id);
        Assert.Equal((4, Salve, 0), (q.Most, q.Item, q.Due));
        var (tx, ty) = ErrandTests.At(q.Target);
        Assert.NotEqual(gather.Item, VillageTrades.ProductHere(g.World, tx, ty));
        Assert.Contains($"上一件是「{gather.Title}」", q.Text);
        var talk = Pick(new Conversation(g, maker), "you.salve");
        Assert.Contains($"上次你帶回來的{gather.TargetName}", talk.Text);
        Assert.Contains(q.Receiver, talk.Text);
        Assert.False(ErrandTests.Has(talk, "you.help"));
        Assert.Contains(gather.TargetName, Pick(talk, "you.salve.why").Text);
        Assert.Equal(Speech.Raw("accept.salve").Single(), Pick(talk, "you.accept").Text);
        Assert.Equal((int)g.Actions.Turns + GameState.ParcelDays * Calendar.TurnsPerDay + g.TravelTurns(tx, ty), q.Due);

        // 路上是一箱，不能用、不能賣
        g = ConditionTests.Reload(g);
        q = g.Quests.Last();
        var box = g.HeldFor(q)!;
        Assert.Equal("一箱草藥膏", box.Name);
        Assert.False(box.HasPart<Salve>() || g.CanSell(box));
        Assert.Equal(0, Jars(g.Player));

        ErrandTests.Go(g, q.Target);
        var who = g.World.Zones.Values.SelectMany(z => z.Creatures).Single(o => o.Id == q.ReceiverId);
        Assert.True(who.Blueprint is "Apothecary" or Leaders.Blueprint);
        var before = Jars(who);
        talk = Pick(new Conversation(g, who), "you.deliver", ("thing", box.Name));
        Assert.Equal(Speech.Raw(who.IsTrader ? "receive.salve" : "receive.salve.elder").Single(), talk.Text);
        Assert.NotEqual("", g.TurnInQuest(q));
        Assert.Equal(before + 4, Jars(who));
        // 補貨也不會清掉
        if (who.IsTrader) { who.GetPart<Restocker>()!.Stock(new Random(1), 1); Assert.True(Jars(who) >= 4); }
        Assert.Equal("salve", g.Deeds.Last(d => d.Kind == DeedKind.Goods).Tale);
        ErrandTests.Go(g, q.GiverZone);
        GoblinAgainTests.Days(g, 1);
        g.Deeds.RemoveAll(d => d.Tale != "salve");
        var teller = g.Zone.Creatures.First(o => o.Id != q.GiverId && ErrandTests.Has(new Conversation(g, o), "you.news"));
        Assert.StartsWith($"{q.Giver}說，草是那個人採的", Pick(new Conversation(g, teller), "you.news").Text);
    }

    // 收件的是藥師：說藥師的話，進他的貨，補貨也不清掉，冒險者買得到
    [Fact]
    public void 對方是藥師_進他的貨_買得到()
    {
        var (g, q) = Carrying();
        var to = g.World.Villages.First(v => v != ErrandTests.At(q.GiverZone) && VillageTrades.HasApothecary(g.World, v.x, v.y));
        g.GoTo(to.x, to.y);
        var who = g.Zone.Creatures.Single(o => o.Blueprint == "Apothecary");
        (q.Target, q.ReceiverId, q.Receiver) = (g.Zone.Id, who.Id, Person.Of(who).Name);
        var before = Jars(who);
        Assert.Equal(Speech.Raw("receive.salve").Single(), Pick(new Conversation(g, who), "you.deliver", ("thing", "一箱草藥膏")).Text);
        g.TurnInQuest(q);
        who.GetPart<Restocker>()!.Stock(new Random(1), 1);
        Assert.True(Jars(who) >= 3 && before == 0);
        Assert.True(g.BuyPrice(who.GetPart<Inventory>()!.Objects.First(o => o.Blueprint == Salve), who) > 0);
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(6, 3)]
    [InlineData(10, 5)]
    public void 做幾份照交的算(int herbs, int jars)
    {
        var (g, gather) = Gathered(herbs, Brews);
        HandIn(g, gather, herbs);
        Assert.Equal(jars, g.Offers.Single(o => o.Before == gather.Id).Most);
    }

    [Fact]
    public void 做不成藥的沒有下一件()
    {
        var (g, gather) = Gathered(5, b => !Brews(b) && !GameState.IsOre(b));
        Assert.DoesNotContain("動手做藥", HandIn(g, gather, 5));
        Assert.DoesNotContain(g.Offers, o => o.Item == Salve);
    }

    [Fact]
    public void 藥師死了由首領代收_不接下去()
    {
        var (g, gather) = Gathered(6, Brews);
        Damage.Deal(g.GiverOf(gather)!, 1000);
        Assert.True(ErrandTests.Has(new Conversation(g, ErrandTests.Elder(g)), "you.done.gather", ("thing", gather.TargetName)));
        g.TurnInQuest(gather, 0, 6);
        Assert.True(gather.Done);
        Assert.DoesNotContain(g.Offers, o => o.Item == Salve);
    }

    [Fact]
    public void 拒絕就到此為止_藥師死了就取消()
    {
        foreach (var refuse in new[] { true, false })
        {
            var (g, gather) = Gathered(6, Brews);
            HandIn(g, gather, 6);
            GoblinAgainTests.Days(g, 1);
            var q = g.OffersHere.Single(o => o.Item == Salve);
            var maker = g.GiverOf(q)!;
            if (refuse) Pick(Pick(new Conversation(g, maker), "you.salve"), "you.refuse");
            else Damage.Deal(maker, 1000);
            Assert.DoesNotContain(g.OffersHere, o => o.Item == Salve);
            g = ConditionTests.Reload(g);
            Assert.DoesNotContain(g.OffersHere, o => o.Item == Salve);
            if (refuse) Assert.False(ErrandTests.Has(new Conversation(g, g.Zone.Creatures.Single(o => o.Id == maker.Id)), "you.salve"));
        }
    }

    // 逾期：箱子在身上、丟在地上都拆開，兩邊聲望都扣
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 逾期就拆開歸你(bool held)
    {
        var (g, q) = Carrying();
        TestData.NeverTired(g);
        if (!held) g.Drop(g.HeldFor(q)!);
        g.Actions.Segments = (q.Due - 1L) * ActionManager.SegmentsPerTurn;
        for (var i = 0; i < 5 && !q.TurnedIn; i++) g.Wait();
        Assert.Equal(Quest.Overdue, q.Outcome);
        Assert.DoesNotContain(g.World.Zones.Values.SelectMany(z => z.AllObjects()).Concat(g.Bag.Objects), o => o.Blueprint == "Cargo");
        if (held)
        {
            Assert.Equal(3, Jars(g.Player));
            Assert.Contains(g.Log, l => l.EndsWith("草藥膏 x3歸你了。"));
            Assert.True(g.Bag.Objects.First(o => o.Blueprint == Salve).HasPart<Salve>());
        }
        else Assert.Contains(g.Zone.AllObjects(), o => o.Blueprint == Salve && o.Count == 3);
        foreach (var zone in new[] { q.GiverZone, q.Target })
            Assert.True(g.ReputationWith(Factions.OfVillage(ErrandTests.At(zone).x, ErrandTests.At(zone).y)) < 100);
    }

    [Fact]
    public void 放棄把箱子還回去()
    {
        var (g, q) = Carrying();
        Pick(Pick(new Conversation(g, g.GiverOf(q)!), "you.giveup"), "you.giveup.yes");
        Assert.Equal(Quest.Dropped, q.Outcome);
        Assert.DoesNotContain(g.Bag.Objects, o => o.Blueprint is "Cargo" or Salve);
        Assert.DoesNotContain(g.OffersHere, o => o.Item == Salve);
    }

    [Fact]
    public void 收件人死了_首領收著()
    {
        var (g, q) = Carrying();
        ErrandTests.Go(g, q.Target);
        var who = g.World.Zones.Values.SelectMany(z => z.Creatures).Single(o => o.Id == q.ReceiverId);
        var elder = ErrandTests.Elder(g);
        if (who != elder) Damage.Deal(who, 1000);
        Assert.Same(q, g.DeliveryFor(elder));
        Assert.NotEqual("", g.TurnInQuest(q));
        Assert.Equal(3, Jars(elder));
        Assert.Equal(who != elder, q.StoodIn);
    }
}
