using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 沒有狼與哥布林時託的事（GameState.Errands）：送信、送產物、送一件物品、採藥採礦
public class ErrandTests
{
    public ErrandTests() => TestData.Load();

    // 找一個剛好有人託這一種的村子，冒險者就在那裡
    internal static (GameState g, Quest q) Offered(QuestKind kind, Func<Quest, bool>? also = null, bool awayFromHome = false)
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.Skip(awayFromHome ? 1 : 0).ToList())
            {
                g.GoTo(v.x, v.y);
                if (g.OfferQuest(q => q.Kind == kind && (also == null || also(q))) is { } q) return (g, q);
            }
        }
        throw new InvalidOperationException($"找不到託 {kind} 的村子");
    }

    // 這個聚落的首領；國王在城堡那一區
    internal static GameObject Elder(GameState g) => LeaderZone(g).Creatures.Single(o => !o.IsDead && o.GetPart<Talker>() is { QuestGiver: true });

    private static Zone LeaderZone(GameState g)
    {
        var (x, y) = Leaders.ZoneOf(g.World, g.World.SettlementAt(g.Zone.WX, g.Zone.WY)!);
        return g.World.GetZone(x, y, Zone.SurfaceZ);
    }

    internal static bool Has(Conversation c, string id, params (string, string)[] with) => c.Options.Any(o => o.Label == Speech.Say(id, null, with));

    internal static Conversation Pick(Conversation c, string id, params (string, string)[] with)
    {
        c.Options.Single(o => o.Label == Speech.Say(id, null, with)).Do();
        Assert.DoesNotMatch("[{}]", c.Text);
        Assert.NotEqual("", c.Text);
        return c;
    }

    internal static (int x, int y) At(string zone)
    {
        var p = zone.Split('.').Select(int.Parse).ToArray();
        return (p[0], p[1]);
    }

    internal static void Go(GameState g, string zone) => g.GoTo(At(zone).x, At(zone).y);

    // 跟託這件事的人說話、答應他
    internal static Conversation Talk(GameState g, Quest q) => new(g, g.GiverOf(q)!);
    internal static Conversation Accept(GameState g, Quest q) => Pick(Pick(Talk(g, q), "you.help"), "you.accept");

    internal static string MapGlyph(GameState g, string zone)
    {
        g.RefreshWorldMap();
        return g.World.WorldMap.ObjectsAt(At(zone).x / 3, At(zone).y / 3).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!.RenderString;
    }

    private static int Rep(GameState g, string zone) => g.ReputationWith(Factions.OfVillage(At(zone).x, At(zone).y));

    [Theory]
    [InlineData(QuestKind.Letter)]
    [InlineData(QuestKind.Goods)]
    [InlineData(QuestKind.Parcel)]
    public void 接下拿到東西_地圖標出來_讀檔後交給那個人_當場拿報酬(QuestKind kind)
    {
        var (g, q) = Offered(kind);
        var home = g.Zone.Id;
        var talk = Pick(Talk(g, q), "you.help");
        Assert.Contains(q.Receiver, talk.Text);
        Pick(talk, $"you.{q.Word}.why");
        Pick(talk, "you.accept");
        Assert.Equal(Speech.Raw("accept.carry").Single(), talk.Text);
        Assert.Contains(q.Receiver, q.Text);
        Assert.Contains(q.Place, q.Text);

        g = ConditionTests.Reload(g);
        q = g.CurrentQuest!;
        Assert.NotNull(g.HeldFor(q));
        Assert.Contains(q.Receiver, g.DeliveryTextOf(g.HeldFor(q)!));
        Assert.StartsWith("還沒送到", g.StatusOf(q));
        Assert.True(g.KnowsVillage(At(q.Target).x, At(q.Target).y));
        Assert.Equal("!", MapGlyph(g, q.Target));
        Assert.False(q.Ready);
        Assert.True(Has(Talk(g, q), "you.progress"));
        Assert.False(Has(Talk(g, q), "you.deliver", ("thing", g.HeldFor(q)!.Name)));

        Go(g, q.Target);
        var who = g.Zone.Creatures.Single(o => o.Id == q.ReceiverId);
        // 沒說過話也寫名字，清單上寫他要收什麼，任務頁寫已經到了
        Assert.False(Person.Of(who).Met);
        Assert.Equal(q.Receiver, who.Name);
        Assert.EndsWith("的收件人", g.ReceiveText(who));
        Assert.All(g.Zone.Creatures.Where(o => o != who && o.HasPart<Talker>()), o => Assert.Equal("", g.ReceiveText(o)));
        Assert.StartsWith("收件人在這個", g.StatusOf(q));
        Assert.NotEqual(q.Giver, q.Receiver);
        Assert.DoesNotContain("（", q.Text);
        Assert.All(g.Zone.Creatures.Where(o => o != who && o.HasPart<Talker>()), o => Assert.Null(g.DeliveryFor(o)));
        var (xp, coins) = (g.Xp, Coins(g));
        talk = Pick(new Conversation(g, who), "you.deliver", ("thing", g.HeldFor(q)!.Name));
        if (kind == QuestKind.Letter)
        {
            // 信只給路費，說完就收下，沒有東西可挑
            Assert.Null(talk.Finishing);
            Assert.Equal(Pay(q), Coins(g) - coins);
            Assert.Contains(g.Log, l => l.StartsWith($"任務「{q.Title}」完成了，你拿到錢幣"));
        }
        else
        {
            Assert.Same(q, talk.Finishing);
            Assert.Equal(3, g.RewardsOf(q).Count);
            Assert.NotEqual("", g.TurnInQuest(q, 1));
        }
        Assert.True(q.Done);
        Assert.Equal("完成", g.StatusOf(q));
        Assert.Null(g.HeldFor(q));
        Assert.True(g.Xp >= xp + GameState.QuestXp);
        Assert.True(Rep(g, home) > 0);
        Assert.Equal(0, Rep(g, q.Target));
        Assert.Equal("", g.TurnInQuest(q));
        var deed = g.Deeds.Last(d => d.Kind != DeedKind.Visit);
        Assert.Equal((kind.ToString(), At(home)), (deed.Kind.ToString(), (deed.WX, deed.WY)));
        Assert.Contains(g.Chronicle(), e => e.Text.EndsWith($"送到了{q.Place}。"));

        // 三十天內同一個村子不再託同一種
        Go(g, home);
        for (var i = 0; i < 6; i++)
        {
            var next = g.OffersHere;
            Assert.DoesNotContain(next, o => o.Kind == kind);
            foreach (var o in next) (o.TurnedIn, o.EndTurn) = (true, (int)g.Actions.Turns);
            g.Quests.AddRange(next);
            g.Offers.Clear();
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 產物送到不產的地方_貨箱不能吃賣煮_也不會壓得走不動()
    {
        foreach (var seed in new[] { 1, 2 })
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.ToList())
            {
                g.GoTo(v.x, v.y);
                if (g.OfferQuest(q => q.Kind == QuestKind.Goods) is not { } q) continue;
                Assert.Equal(q.Item, VillageTrades.ProductHere(g.World, v.x, v.y));
                Assert.NotEqual(q.Item, VillageTrades.ProductHere(g.World, At(q.Target).x, At(q.Target).y));
                g.AcceptQuest(q);
                var cargo = g.HeldFor(q)!;
                Assert.Contains(q.TargetName, cargo.Name);
                Assert.InRange(cargo.GetPart<Physics>()!.Weight, 1, 3 * 39);
                Assert.False(g.Player.IsOverburdened);
                Assert.False(g.CanSell(cargo));
                Assert.True(cargo.IsImportant);
                Assert.False(cargo.HasPart<Food>() || cargo.HasPart<Ingredient>() || cargo.HasPart<Preservable>() || cargo.HasPart<Tonic>());
                Assert.DoesNotContain(Recipes.All.SelectMany(r => r.Needs).SelectMany(n => n.Of), b => b == cargo.Blueprint);
                g.GiveUp(q);
            }
        }
    }

    [Fact]
    public void 放棄_東西收回去_掉在別處的也不留_不扣聲望_三十天內不再託()
    {
        var (g, q) = Offered(QuestKind.Letter);
        var home = g.Zone.Id;
        Accept(g, q);
        g.Drop(g.HeldFor(q)!);
        Assert.Equal("東西不在身上", g.StatusOf(q));
        var talk = Talk(g, q);
        Assert.Equal(Speech.Raw("progress.lost").Single(), Pick(talk, "you.progress").Text);
        // 問清楚了才算，可以反悔
        Pick(Pick(talk, "you.giveup"), "you.giveup.no");
        Assert.Same(q, g.CurrentQuest);
        Pick(Pick(talk, "you.giveup"), "you.giveup.yes");
        Assert.Null(g.CurrentQuest);
        Assert.Equal((Quest.Dropped, false), (g.StatusOf(q), q.Done));
        Assert.DoesNotContain(g.World.Zones.Values.SelectMany(z => z.AllObjects()), o => o.Blueprint == "Letter");
        Assert.Equal(0, Rep(g, home));
        Assert.DoesNotContain(g.OffersHere, o => o.Kind == QuestKind.Letter);
        // 沒做完的不算「上次」
        var next = g.OffersHere[0];
        (next.GiverId, next.Giver) = (q.GiverId, q.Giver);
        Assert.DoesNotContain("上次", Pick(Talk(g, next), "you.help").Text);
    }

    // 收件人不在了由村長代收，村長也不在就誰都行；走丟的東西撿回來照樣交得了
    [Fact]
    public void 收件人死了還是交得了()
    {
        var (g, q) = Offered(QuestKind.Letter, q => !q.Text.Contains("村長"));
        Accept(g, q);
        g.Drop(g.HeldFor(q)!);
        g.PickUp(g.Zone.AllObjects().Single(o => o.Blueprint == "Letter"));
        Go(g, q.Target);
        var elder = Elder(g);
        Assert.Null(g.DeliveryFor(elder));
        g.Zone.Remove(g.Zone.Creatures.Single(o => o.Id == q.ReceiverId));
        Assert.Same(q, g.DeliveryFor(elder));
        var other = g.Zone.Creatures.First(o => o != elder && o.HasPart<Talker>());
        Assert.Null(g.DeliveryFor(other));
        var there = elder.Zone!;
        there.Remove(elder);
        Assert.Same(q, g.DeliveryFor(other));
        there.Add(elder, elder.X, elder.Y);
        var coins = Coins(g);
        var talk = Pick(new Conversation(g, elder), "you.deliver.other", ("thing", "信"), ("name", q.Receiver));
        Assert.Equal(Speech.Say("receive.letter.other", null, ("name", q.Receiver)), talk.Text);
        Assert.True(q.Done);
        Assert.Equal(Pay(q), Coins(g) - coins);
    }

    // 15 枚，加上託付的村子到目的地每隔世界地圖一格 1 枚
    private static int Pay(Quest q) => 15 + Math.Max(Math.Abs(At(q.Target).x - At(q.GiverZone).x), Math.Abs(At(q.Target).y - At(q.GiverZone).y)) / 3;

    [Fact]
    public void 送信近的比遠的少_只有錢()
    {
        var g = new GameState(1);
        int Coin(int cells)
        {
            var only = Assert.Single(Assert.Single(g.RewardsOf(new Quest { Kind = QuestKind.Letter, GiverZone = "121.37.10", Target = $"{121 + cells * 3}.37.10" })));
            Assert.Equal("Coin", only.Blueprint);
            return only.Count;
        }
        Assert.Equal((17, 25), (Coin(2), Coin(10)));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 問幾次_拒絕後_讀檔後都是同一件()
    {
        foreach (var kind in new[] { QuestKind.Letter, QuestKind.Goods, QuestKind.Parcel, QuestKind.Gather })
        {
            var (g, q) = Offered(kind);
            Assert.Contains(q, g.OffersHere);
            Pick(Pick(Talk(g, q), "you.help"), "you.refuse");
            Assert.Contains(q, g.OffersHere);
            var back = ConditionTests.Reload(g);
            var again = back.OfferQuest(o => o.Kind == kind)!;
            Assert.Equal((q.Text, q.GiverId, q.Giver, q.ReceiverId, q.Item), (again.Text, again.GiverId, again.Giver, again.ReceiverId, again.Item));
            Assert.Equal(q.Giver, Person.Of(back.GiverOf(again)!).Name);
            Pick(Talk(back, again), "you.help");
            if (kind == QuestKind.Gather) continue;
            back.GoTo(At(q.Target).x, At(q.Target).y);
            Assert.Contains(back.Zone.Creatures, o => o.Id == q.ReceiverId && Person.Of(o).Name == q.Receiver);
        }
    }

    // 附近沒有狼與哥布林、跑腿的事三十天內都託過了，才會說沒有
    [Fact]
    public void 都託過了村長才說沒有()
    {
        var (g, _) = Offered(QuestKind.Letter);
        foreach (var kind in Enum.GetValues<QuestKind>().Where(k => k > QuestKind.Site))
            g.Quests.Add(new Quest { Id = g.Quests.Count + 1, GiverZone = g.Zone.Id, Kind = kind, TurnedIn = true, EndTurn = (int)g.Actions.Turns });
        // 狼與哥布林也才剛解決
        g.Deeds.Add(new Deed { Kind = DeedKind.Fetch, WX = g.Zone.WX, WY = g.Zone.WY, Turn = (int)g.Actions.Turns });
        g.Offers.Clear();
        // 三分之一會輪到找地點的，那是另一回事
        for (var i = 0; i < 20 && g.OfferQuest() is { } site; i++)
        {
            Assert.Equal(QuestKind.Site, Assert.Single(g.OffersHere).Kind);
            g.Offers.Clear();
            g.Quests.Add(new Quest { Id = g.Quests.Count + 1, GiverZone = g.Zone.Id, Kind = QuestKind.Site, TurnedIn = true });
        }
        Assert.Empty(g.OffersHere);
        // 村長沒有事也可以問，別人沒有事就不列
        Assert.All(g.Zone.Creatures.Where(o => o.HasPart<Talker>() && o != Elder(g)), o => Assert.False(Has(new Conversation(g, o), "you.help")));
        Assert.Equal(Speech.Raw("need.none").Single(), Pick(new Conversation(g, Elder(g)), "you.need").Text);
        Assert.Equal(Speech.Raw("quest.none").Single(), Pick(new Conversation(g, Elder(g)), "you.help").Text);
        Assert.Null(g.CurrentQuest);
    }

    // ---- 送一件物品 ----

    [Fact]
    public void 物品是真的東西_裝備著也交得了_賣掉買回來也行()
    {
        var (g, q) = Offered(QuestKind.Parcel, q => GameObjectFactory.Create(q.Item).HasPart<MeleeWeapon>());
        Accept(g, q);
        var item = g.HeldFor(q)!;
        Assert.Equal(q.Item, item.Blueprint);
        Assert.False(item.IsImportant);
        Assert.True(g.CanSell(item));
        Assert.True(g.Equip(item, Body.EquipSlotsFor(item).First()));
        Assert.DoesNotContain(item, g.Bag.Objects);
        Assert.Same(item, g.HeldFor(q));
        g = ConditionTests.Reload(g);
        q = g.CurrentQuest!;
        Go(g, q.Target);
        var held = g.HeldFor(q)!;
        Assert.NotEqual("", g.TurnInQuest(q));
        Assert.DoesNotContain(held, g.Player.GetPart<Body>()!.Equipped.Values);
        Assert.DoesNotContain(held, g.Bag.Objects);
        Assert.True(q.Done);
    }

    // 期限是路程加兩天。在區裡等、睡覺、在世界地圖上趕路，時間都算
    [Theory]
    [InlineData("等待")]
    [InlineData("趕路")]
    [InlineData("睡覺")]
    public void 逾期就歸你_兩邊聲望各扣一次(string how)
    {
        var (g, q) = Offered(QuestKind.Parcel, awayFromHome: true);
        TestData.NeverTired(g);
        var home = g.Zone.Id;
        Accept(g, q);
        var (tx, ty) = At(q.Target);
        Assert.Equal((int)g.Actions.Turns + 2 * Calendar.TurnsPerDay + g.TravelTurns(tx, ty), q.Due);
        Assert.Contains("天", g.StatusOf(q));
        g.Actions.Segments = (q.Due - 3L) * ActionManager.SegmentsPerTurn;
        g.Wait();
        Assert.False(q.TurnedIn);
        Assert.EndsWith("剩不到一天", g.StatusOf(q));
        if (how == "趕路")
        {
            foreach (var o in g.Zone.Creatures.Where(g.IsHostile).ToList()) g.Zone.Remove(o);
            Assert.True(g.EnterWorldMap());
            for (var i = 0; i < 4 && !q.TurnedIn; i++) g.PlayerStep(i % 2 == 0 ? 1 : -1, 0);
            Assert.True(q.TurnedIn && g.OnWorldMap);
            Assert.NotEqual("!", g.World.WorldMap.ObjectsAt(tx / 3, ty / 3).Single(o => o.HasPart<TerrainTravel>()).GetPart<Render>()!.RenderString);
        }
        else if (how == "睡覺") g.Player.ApplyEffect(new AsleepEffect { Voluntary = false, Duration = 10 });
        for (var i = 0; i < 12 && !q.TurnedIn; i++) g.Wait();
        Assert.Equal((Quest.Overdue, false), (q.Outcome, q.Done));
        Assert.Equal((-100, -100), (Rep(g, home), Rep(g, q.Target)));
        Assert.Contains(g.Log, l => l.StartsWith($"任務「{q.Title}」逾期了，") && l.EndsWith("歸你了。"));
        // 視窗最前面寫的原因跟訊息紀錄同一句
        Assert.Contains(Assert.Single(g.ReputationReasons), g.Log);
        var item = g.Bag.Objects.First(o => o.Blueprint == q.Item);
        Assert.False(item.Tags.ContainsKey(GameState.ParcelTag));
        Assert.Null(g.HeldFor(q));
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.Equal((-100, -100), (Rep(g, home), Rep(g, q.Target)));
        // 託的人記得，三十天內也不再有人託送物品
        if (g.OnWorldMap) Assert.True(g.LeaveWorldMap());
        Go(g, home);
        Assert.DoesNotContain(g.OffersHere, o => o.Kind == QuestKind.Parcel);
        var next = g.OffersHere[0];
        (next.GiverId, next.Giver) = (q.GiverId, q.Giver);
        Assert.StartsWith(Speech.Say("quest.late", null, ("thing", q.TargetName)), Pick(Talk(g, next), "you.help").Text);
    }

    [Fact]
    public void 物品弄丟了不能放棄_等到逾期_還在身上可以還回去()
    {
        var (g, q) = Offered(QuestKind.Parcel);
        Accept(g, q);
        var item = g.HeldFor(q)!;
        g.Bag.Objects.Remove(item);
        var talk = Talk(g, q);
        Assert.False(Has(talk, "you.giveup"));
        Assert.Equal(Speech.Say("progress.parcel.lost", null, ("thing", q.TargetName), ("name", q.Receiver)), Pick(talk, "you.progress").Text);
        Assert.StartsWith("東西不在身上", g.StatusOf(q));
        Assert.False(Promises(talk, q));
        g.Bag.Add(item);
        Pick(Pick(Talk(g, q), "you.giveup"), "you.giveup.yes");
        Assert.Equal(Quest.Dropped, q.Outcome);
        Assert.DoesNotContain(item, g.Bag.Objects);
        Assert.Equal(0, Rep(g, q.GiverZone));
    }

    // ---- 採藥、採礦 ----

    [Fact]
    [Trait("Speed", "Slow")]
    public void 只託附近採得到_當地不產的藥草與礦石()
    {
        var (herbs, ores) = (0, 0);
        for (var seed = 1; seed <= 3; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.ToList())
            {
                g.GoTo(v.x, v.y);
                // 只留採東西的
                foreach (var kind in new[] { QuestKind.Letter, QuestKind.Goods, QuestKind.Parcel })
                    g.Quests.Add(new Quest { GiverZone = g.Zone.Id, Kind = kind, TurnedIn = true, EndTurn = (int)g.Actions.Turns });
                if (g.OfferQuest(q => q.Kind == QuestKind.Gather) is not { } q) continue;
                var ore = GameState.IsOre(q.Item);
                if (ore) ores++; else herbs++;
                Assert.Equal(ore ? (3, 6) : (5, 10), (q.Need, q.Most));
                bool Grows(string land) => ore ? OreBuilder.OnSurface(land).ContainsKey(q.Item)
                    : Terrains.Tag(land, "Plant") is { Length: > 0 } plant && GameObjectFactory.Create(plant).GetPart<Harvestable>()!.Product == q.Item;
                Assert.False(Grows(g.World.TerrainAt(v.x, v.y)));
                Assert.NotEqual(q.Item, VillageTrades.ProductHere(g.World, v.x, v.y));
                Assert.Contains(from dx in Enumerable.Range(-6, 13) from dy in Enumerable.Range(-6, 13)
                    where ZoneManager.Exists(v.x + dx * 3, v.y + dy * 3, Zone.SurfaceZ) select g.World.TerrainAt(v.x + dx * 3, v.y + dy * 3), Grows);
                // 說的那個方向、那種地形真的有那種礦岩，地面上或下得去的地底
                if (ore) Assert.Contains(from dx in Enumerable.Range(-19, 39) from dy in Enumerable.Range(-19, 39) let p = (x: v.x + dx, y: v.y + dy)
                    where ZoneManager.Exists(p.x, p.y, Zone.SurfaceZ) && Grows(g.World.TerrainAt(p.x, p.y)) && q.Place.Contains(GameObjectFactory.NameOf(g.World.TerrainAt(p.x, p.y))) select p,
                    p => g.World.HoldsOre(p.x, p.y, q.Item) || g.World.HoldsOreBelow(p.x, p.y, q.Item));
                Assert.Contains(q.Place, q.Text);
            }
        }
        Assert.True(herbs > 3 && ores > 3, $"{herbs}、{ores}");
    }

    private static void Give(GameState g, Quest q, int count, bool important = false)
    {
        var o = GameObjectFactory.Create(q.Item);
        o.GetPart<Stacker>()!.Count = count;
        if (important) o.Tags["Important"] = "1";
        g.Bag.Add(o);
    }

    private static int Coins(GameState g) => GameState.CoinsOf(g.Player);

    [Fact]
    public void 交幾份自己選_交越多拿越多_重要的先問()
    {
        var (g, q) = Offered(QuestKind.Gather, q => !GameState.IsOre(q.Item));
        g.Bag.Objects.RemoveAll(o => o.Blueprint == q.Item);
        var talk = Pick(Talk(g, q), "you.help");
        Assert.Contains(q.TargetName, talk.Text);
        Assert.Contains("五份", Pick(talk, "you.gather.why").Text);
        Pick(talk, "you.accept");
        Assert.Equal("0/5", g.StatusOf(q));
        Give(g, q, 4);
        Pick(Talk(g, q), "you.progress");
        Assert.Equal("4/5", g.StatusOf(q));
        Give(g, q, 3);
        Give(g, q, 5, important: true);
        g = ConditionTests.Reload(g);
        q = g.CurrentQuest!;
        talk = Pick(Talk(g, q), "you.done.gather", ("thing", q.TargetName));
        Assert.Equal("可以回報，有 12 份", g.StatusOf(q));
        // 5～10 份六列，再加「再多找一些」；7 份以內不用動到重要的
        Assert.Equal(7, talk.Options.Count);
        Assert.Equal(3, talk.Options.Count(o => o.Act == TalkAct.Reward));
        Assert.True(GameState.GatherPay(q, 10) > GameState.GatherPay(q, 5) && GameState.GatherXp(10) > GameState.GatherXp(5));
        talk.Options[4].Do();
        Assert.Contains("重要", talk.Text);
        talk.Options[1].Do();
        Assert.Equal(7, talk.Options.Count);
        talk.Options[4].Do();
        talk.Options[0].Do();
        Assert.Equal((q, 9), (talk.Finishing, talk.Handing));
        var (coins, xp) = (Coins(g), g.Xp);
        var choice = g.RewardsOf(q).FindIndex(r => r[0].Blueprint != "Coin");
        Assert.NotEqual("", g.TurnInQuest(q, choice, talk.Handing));
        Assert.Equal((GameState.GatherPay(q, 9), 109), (Coins(g) - coins, g.Xp - xp));
        // 剩下的 3 份都是標成重要的
        Assert.Equal((0, 3), (g.GatheredFor(q, important: false), g.GatheredFor(q, important: true)));
        Assert.Contains(g.Chronicle(), e => e.Text.EndsWith($"找來了{q.TargetName}。"));
        Assert.DoesNotContain(g.OffersHere, o => o.Kind == QuestKind.Gather);
    }

    [Fact]
    public void 採東西可以放棄_自己的東西留著()
    {
        var (g, q) = Offered(QuestKind.Gather);
        Accept(g, q);
        Give(g, q, 2);
        Pick(Pick(Talk(g, q), "you.giveup"), "you.giveup.yes");
        Assert.Equal(Quest.Dropped, q.Outcome);
        Assert.True(g.GatheredFor(q, important: true) >= 2);
        Assert.Equal(0, Rep(g, q.GiverZone));
    }

    private static bool Promises(Conversation c, Quest q) => Has(c, "you.promised", ("giver", q.Giver));

    // 「我正在替某人做事」只對別的村民說：不對託的人自己說，也不對村長說；能不能放棄都一樣
    [Theory]
    [InlineData(QuestKind.Slay)]
    [InlineData(QuestKind.Site)]
    [InlineData(QuestKind.Letter)]
    public void 正在替誰做事_不會跟他自己說(QuestKind kind)
    {
        var (g, q) = Offered(kind);
        g.AcceptQuest(q);
        Assert.Equal(kind == QuestKind.Letter, g.CanGiveUp(q));
        Assert.False(Promises(Talk(g, q), q));
        Assert.False(Promises(new Conversation(g, Elder(g)), q));
        var other = g.Zone.Creatures.First(o => o.HasPart<Talker>() && o != Elder(g) && o.Id != q.GiverId);
        Pick(new Conversation(g, other), "you.promised", ("giver", q.Giver));
    }

    [Fact]
    public void 東西不在身上時逾期_不寫歸你()
    {
        var (g, q) = Offered(QuestKind.Parcel);
        TestData.NeverTired(g);
        Accept(g, q);
        g.Bag.Objects.Remove(g.HeldFor(q)!);
        g.Actions.Segments = q.Due * (long)ActionManager.SegmentsPerTurn;
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.Equal($"任務「{q.Title}」逾期了。", Assert.Single(g.ReputationReasons));
        Assert.Equal(2, g.ReputationNotes.Count);
    }
}
