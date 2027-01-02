using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 同伴（design/companions.md）：入隊與離隊、跟著走、指令、一起打、經驗、說話、存檔
public class CompanionTests
{
    public CompanionTests() => TestData.Load();

    private const string Home = "Village:1.1";

    private static GameObject Villager(GameState g, int dx, int dy)
    {
        var o = ConditionTests.Put(g, "Villager", dx, dy, hostile: false);
        o.GetPart<Brain>()!.Faction = Home;
        return o;
    }

    private static GameObject Mate(GameState g, int dx = 1, int dy = 0)
    {
        var o = Villager(g, dx, dy);
        g.Join(o);
        return o;
    }

    private static int Far(GameObject a, GameObject b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    private static Companion Part(GameObject o) => o.GetPart<Companion>()!;
    private static void Strong(GameState g) => g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;

    [Fact]
    public void 叫同伴打村民_算冒險者打的()
    {
        var g = ConditionTests.Field();
        Strong(g);
        var mate = Mate(g);
        var victim = Villager(g, 3, 0);
        victim.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        Assert.False(g.IsHostile(victim));
        Assert.True(g.OrderAttack(mate, victim.X, victim.Y));
        for (var n = 0; n < 30 && !g.IsHostile(victim); n++) g.Wait();
        Assert.True(g.IsHostile(victim));
    }

    [Fact]
    public void 同伴超重照收_不能走也不換區()
    {
        var g = new GameState(4);
        var mate = Mate(g);
        var ore = GameObjectFactory.Create("IronOre");
        ore.GetPart<Stacker>()!.Count = 100;
        g.Bag.Add(ore);
        var home = g.Zone;
        var pos = (mate.X, mate.Y);
        Assert.True(g.Trade(mate, [], [(ore, 100)]));
        Assert.True(mate.IsOverburdened);
        Assert.False(mate.IsMobile);
        g.Wait();
        Assert.Equal(pos, (mate.X, mate.Y));
        g.GoTo(home.WX + 1, home.WY);
        Assert.Same(home, mate.Zone);
    }

    // ---- 入隊、離隊 ----

    [Theory]
    [InlineData(1, 1, 200)]
    [InlineData(1, 6, 140)]
    [InlineData(5, 1, 248)]
    [InlineData(1, 20, 50)]
    public void 入隊花的聲望看等級差_至少五十(int theirs, int mine, int cost)
    {
        var g = ConditionTests.Field();
        var o = Villager(g, 1, 0);
        o.GetStat(Stats.Level)!.BaseValue = theirs;
        g.Player.GetStat(Stats.Level)!.BaseValue = mine;
        Assert.Equal(cost, g.JoinCost(o));
    }

    [Fact]
    public void 聲望夠才答應_花掉聲望_用自己的名字_最多五個()
    {
        var g = ConditionTests.Field();
        var o = Villager(g, 1, 0);
        g.Reputations[Home] = 199;
        Assert.Equal(JoinAnswer.Unknown, g.AskToJoin(o));
        Assert.False(o.IsCompanion);
        g.Reputations[Home] = 1100;
        Assert.Equal(JoinAnswer.Yes, g.AskToJoin(o));
        Assert.Equal(900, g.ReputationWith(Home));
        Assert.Equal(o.GetPart<Person>()!.Name, o.Name);
        for (var i = 0; i < 4; i++) Assert.Equal(JoinAnswer.Yes, g.AskToJoin(Villager(g, -2 + i, 2)));
        Assert.Equal(JoinAnswer.Full, g.AskToJoin(Villager(g, 3, 2)));
        Assert.Equal(GameState.MaxCompanions, g.Companions.Count);
    }

    [Fact]
    public void 對話請人入隊_問完是哪裡人才有_標價寫在選項上_村長與商人沒有這一句()
    {
        var g = new GameState(3);
        var from = Speech.Say("you.from", null);
        bool Asks(Conversation c) => c.Options.Any(t => t.Label.StartsWith("要不要跟我一起走"));
        foreach (var o in g.Zone.Creatures.Where(o => o.HasPart<Talker>()).ToList())
        {
            var c = new Conversation(g, o);
            Assert.False(Asks(c));
            c.Options.Single(t => t.Label == from).Do();
            Assert.Equal(Free(o), Asks(c));
        }
        // 一般村民；做買賣的、有事要託的不走
        bool Free(GameObject o) => o.Blueprint == "Villager" && !o.HasPart<Restocker>() && g.OffersHere.All(q => q.GiverId != o.Id);
        var v = g.Zone.Creatures.First(Free);
        var ask = Speech.Say("you.join", null);
        var talk = new Conversation(g, v);
        talk.Options.Single(o => o.Label == from).Do();
        talk.Options.Single(o => o.Label == ask).Do();
        Assert.Contains(talk.Text, Speech.Raw("join.no"));
        g.Reputations[v.GetPart<Brain>()!.Faction] = 200;
        talk = new Conversation(g, v);
        talk.Options.Single(o => o.Label == from).Do();
        talk.Options.Single(o => o.Label == ask).Do();
        Assert.Contains(talk.Text, Speech.Raw("join.yes"));
        Assert.Contains(talk.Options, o => o.Label == Speech.Say("you.mate.how", null));
        Assert.Equal(v.Name, new Conversation(g, v).Title);
    }

    [Fact]
    public void 解散後回到原本的派系與稱呼_花一百()
    {
        var g = ConditionTests.Field();
        var o = Villager(g, 1, 0);
        var name = o.Name;
        o.GetPart<Brain>()!.AddOpinion(g.Player, OpinionKind.Trespass, 0);
        g.Join(o);
        var energy = g.Player.Stat(Stats.Energy);
        var before = g.Actions.Segments;
        g.Dismiss(o);
        Assert.InRange((g.Actions.Segments - before) * 100 + energy - g.Player.Stat(Stats.Energy), 100, 100);
        Assert.False(o.IsCompanion);
        Assert.Empty(g.Companions);
        Assert.Equal(name, o.Name);
        Assert.Equal(0, g.FeelingOf(o, g.Player));
        Assert.Contains(g.Log, l => l.Contains('「'));
    }

    // ---- 跟著走 ----

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(9)]
    public void 跟到指定的距離就停(int distance)
    {
        var g = ConditionTests.Field();
        var o = Mate(g, 14);
        g.SetFollowDistance(o, distance);
        Assert.Equal(distance, Part(o).FollowDistance);
        for (var i = 0; i < 25; i++) g.Wait();
        Assert.Equal(distance, Far(o, g.Player));
    }

    [Fact]
    public void 換區與上下樓都跟過來_留下的不跟()
    {
        var g = new GameState(4);
        Strong(g);
        var folk = g.Zone.Creatures.Where(o => o.Blueprint == "Villager").Take(2).ToList();
        folk.ForEach(g.Join);
        var village = g.Zone;
        folk[1].GetPart<Companion>()!.Staying = true;
        g.GoTo(village.WX + 1, village.WY);
        Assert.Equal(g.Zone, folk[0].Zone);
        Assert.InRange(Far(folk[0], g.Player), 1, 3);
        Assert.Equal(village, folk[1].Zone);
        g.GoTo(village.WX + 5, village.WY);
        Assert.Equal(g.Zone, folk[0].Zone);
        Assert.False(g.CanTell(folk[1]));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 在世界地圖上時留在原地_那一區照常跑_下來就到身邊()
    {
        var g = new GameState(4);
        Strong(g);
        g.CanGetLost = false;
        TestData.NeverTired(g);
        var o = g.Zone.Creatures.First(c => c.Blueprint == "Villager");
        g.Join(o);
        o.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        o.GetStat(Stats.Hitpoints)!.Penalty = 50;
        var village = g.Zone;
        Assert.True(g.EnterWorldMap());
        Assert.Equal(village, o.Zone);
        Assert.True(g.IsRunning(village));
        g.PlayerStep(1, 0);
        Assert.Equal(village, o.Zone);
        Assert.InRange(o.GetStat(Stats.Hitpoints)!.Penalty, 0, 49);
        g.LeaveWorldMap();
        Assert.Equal(g.Zone, o.Zone);
        Assert.NotEqual(village, o.Zone);
    }

    [Fact]
    public void 休息到同伴也回滿()
    {
        var g = ConditionTests.Field();
        var o = Mate(g);
        Assert.False(g.StartRestParty());
        o.GetStat(Stats.Hitpoints)!.Penalty = 5;
        Assert.True(g.StartRestParty());
        for (var i = 0; i < 500 && g.TickAuto(); i++) { }
        Assert.Equal(0, o.GetStat(Stats.Hitpoints)!.Penalty);
        Assert.False(g.AutoRunning);
    }

    [Fact]
    public void 自動走路不會被同伴擋住()
    {
        var g = ConditionTests.Field();
        for (var y = 0; y < Zone.Height; y++)
            if (y != 12)
                g.Zone.Add(GameObjectFactory.Create("Wall"), 42, y);
        var o = Mate(g, 2);
        g.TellToStay(o);
        for (var y = 0; y < Zone.Height; y++) for (var x = 0; x < Zone.Width; x++) g.Zone.Seen[x, y] = true;
        Assert.NotNull(Pathfinder.FirstStep(g.Zone, g.Player, 45, 12));
        Assert.True(g.StartWalkTo(45, 12));
        for (var i = 0; i < 20 && g.TickAuto(); i++) { }
        Assert.Equal((45, 12), (g.Player.X, g.Player.Y));
    }

    // ---- 指令 ----

    [Fact]
    public void 留下_跟上_走到_聽不到就沒用()
    {
        var g = ConditionTests.Field();
        var o = Mate(g);
        g.TellToStay(o);
        Assert.True(Part(o).Staying);
        var at = (o.X, o.Y);
        for (var i = 0; i < 6; i++) g.PlayerStep(-1, 0);
        Assert.Equal(at, (o.X, o.Y));
        Assert.True(g.OrderMove(o, 50, 14));
        for (var i = 0; i < 15; i++) g.Wait();
        Assert.Equal((50, 14), (o.X, o.Y));
        g.TellToCome(o);
        for (var i = 0; i < 25; i++) g.Wait();
        Assert.Equal(1, Far(o, g.Player));
        g.Zone.TryMove(o, g.Player.X + 25, 12);
        Assert.False(g.CanTell(o));
        Assert.Contains($"{o.Name}聽不到你說話！", g.Log);
    }

    [Fact]
    public void 奉命攻擊不敵對的也打_自己人不行()
    {
        var g = ConditionTests.Field();
        var o = Mate(g);
        var goat = ConditionTests.Put(g, "Goat", 4, 0, hostile: false);
        Assert.False(g.OrderAttack(o, g.Player.X, g.Player.Y));
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.Equal(0, goat.GetStat(Stats.Hitpoints)!.Penalty);
        Assert.True(g.OrderAttack(o, goat.X, goat.Y));
        for (var i = 0; i < 80; i++) g.Wait();
        Assert.True(goat.GetPart<Brain>()!.HasOpinion(o, OpinionKind.Attack));
    }

    [Fact]
    public void 主動的會去打敵人_只防守的被打才還手()
    {
        var g = ConditionTests.Field();
        g.Reputations["Goblins"] = -300;
        var o = Mate(g);
        g.ToggleEngagement(o);
        var foe = ConditionTests.Put(g, "Goblin", 9, 0);
        foe.ApplyEffect(new AsleepEffect { Duration = Effect.Indefinite });
        for (var i = 0; i < 20; i++) g.Wait();
        Assert.Equal(0, o.GetPart<Brain>()!.TargetId);
        g.ToggleEngagement(o);
        for (var i = 0; i < 20; i++) g.Wait();
        Assert.Equal(foe.Id, o.GetPart<Brain>()!.TargetId);
    }

    [Fact]
    public void 有名字的不肯改名_沒有的可以()
    {
        var g = ConditionTests.Field();
        Assert.False(g.CanRename(Mate(g)));
        var goat = ConditionTests.Put(g, "Goat", -1, 0, hostile: false);
        g.Join(goat);
        g.Rename(goat, "小白");
        Assert.Equal("小白", goat.Name);
        Assert.True(g.CanRename(goat));
    }

    [Fact]
    public void 給的裝備自己換上_不用錢()
    {
        var g = ConditionTests.Field();
        var o = Mate(g);
        var sword = GameObjectFactory.Create("CopperLongSword");
        g.Bag.Add(sword);
        var coins = g.Coins;
        Assert.True(g.Trade(o, new List<(GameObject, int)>(), new List<(GameObject, int)> { (sword, 1) }));
        g.FinishGiving(o);
        Assert.Equal(coins, g.Coins);
        Assert.Equal("CopperLongSword", o.GetPart<Body>()!.In("RightHand")?.Blueprint);
        Assert.Contains(g.Log, l => l.Contains($"給{o.Name}"));
    }

    // ---- 一起打 ----

    [Fact]
    public void 敵友照冒險者_同隊打到不翻臉()
    {
        var g = ConditionTests.Field();
        var o = Mate(g);
        var foe = ConditionTests.Put(g, "Goblin", 5, 0);
        Assert.Equal(g.FeelingOf(foe, g.Player), g.FeelingOf(foe, o));
        Assert.Equal(100, g.FeelingOf(o, g.Player));
        foe.GetPart<Brain>()!.TargetId = Brain.PlayerTarget;
        Assert.Equal(Attitude.Hostile, g.AttitudeOf(o, foe));
        g.ForceAttack(1, 0);
        Assert.False(o.GetPart<Brain>()!.HasOpinion(g.Player, OpinionKind.Attack));
        Assert.True(g.IsFriendly(o));
        Assert.False(g.Mishap(o, g.Player, hurt: true));
    }

    [Fact]
    public void 經驗十格內一起得_同伴打倒的也給冒險者()
    {
        var g = ConditionTests.Field();
        var (near, far) = (Mate(g), Mate(g, 20));
        g.TellToStay(far);
        var wolf = ConditionTests.Put(g, "Goblin", 0, 1);
        var worth = GameState.XpValue(wolf);
        var before = g.Xp;
        Damage.Deal(wolf, 1_000_000, g.Player);
        Assert.Equal((worth, worth, 0), (g.Xp - before, near.Stat(Stats.XP), far.Stat(Stats.XP)));
        before = g.Xp;
        Damage.Deal(ConditionTests.Put(g, "Goblin", 0, 1), 1_000_000, far);
        Assert.Equal((worth, worth, worth), (g.Xp - before, near.Stat(Stats.XP), far.Stat(Stats.XP)));
        typeof(GameState).GetMethod("AwardXp", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(g, new object[] { 400 });
        Assert.True(near.Stat(Stats.Level) > 1);
    }

    [Fact]
    public void 同伴死了跳訊息_別的同伴說一句()
    {
        var g = ConditionTests.Field();
        var (a, b) = (Mate(g), Mate(g, -1));
        var foe = ConditionTests.Put(g, "Goblin", 5, 0);
        Damage.Deal(a, 1_000_000, foe);
        Assert.Equal($"你的同伴{a.Name}死了：被哥布林殺死。", Assert.Single(g.CompanionDeaths));
        Assert.Contains(g.Log, l => l.StartsWith($"{b.Name}：「") && l.Contains(a.Name));
        Assert.Equal(b, Assert.Single(g.Companions));
    }

    // ---- 存檔、台詞 ----

    [Fact]
    public void 存檔讀檔後同伴與指令都還在()
    {
        var g = ConditionTests.Field();
        var o = Mate(g);
        g.SetFollowDistance(o, 5);
        g.ToggleEngagement(o);
        g.TellToStay(o);
        var back = Assert.Single(ConditionTests.Reload(g).Companions);
        Assert.Equal((5, true, true, o.Name), (Part(back).FollowDistance, Part(back).Defensive, Part(back).Staying, back.Name));
        Assert.Equal(Part(o).OldName, Part(back).OldName);
        Assert.NotNull(back.GetPart<Body>());
    }

    [Fact]
    public void 同伴的台詞三種脾氣都有_每種大事都有話()
    {
        foreach (var id in Speech.Ids.Where(i => i.StartsWith("mate.") || i.StartsWith("join."))) Assert.Equal(3, Speech.Raw(id).Count());
        foreach (var kind in Enum.GetValues<DeedKind>()) Assert.Contains($"mate.deed.{kind}", Speech.Ids);
    }
}
