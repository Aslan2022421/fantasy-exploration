using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W3 生物互打：找目標、挑法、等候名單、機會目標、中間有不敵對的不射、冒險者沒有經驗
public class InfightTests
{
    public InfightTests() => TestData.Load();

    private static GameState Field(bool seen = true)
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++) g.Zone.Seen[x, y] = seen;
        return g;
    }

    // 照藍圖原本的派系
    private static GameObject Put(GameState g, string blueprint, int dx, int dy)
    {
        var o = ConditionTests.Put(g, blueprint, dx, dy);
        o.GetPart<Brain>()!.Faction = GameObjectFactory.Create(blueprint).GetPart<Brain>()!.Faction;
        return o;
    }

    // 冒險者關在離得遠的角落，不會被當成目標
    private static void Hide(GameState g)
    {
        g.Zone.TryMove(g.Player, 1, 1);
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (2, 0), (0, 1), (2, 1), (0, 2), (1, 2), (2, 2) })
            g.Zone.Add(GameObjectFactory.Create("Rock"), x, y);
    }

    [Fact]
    public void 狼與山羊放在一起會打_山羊會還手()
    {
        var g = Field();
        Hide(g);
        var wolf = ConditionTestsAt(g, "Wolf", 40, 12);
        var goat = ConditionTestsAt(g, "Goat", 43, 12);
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.True(goat.GetStat(Stats.Hitpoints)!.Penalty > 0);
        Assert.True(wolf.GetStat(Stats.Hitpoints)!.Penalty > 0);
        Assert.Equal(-75, goat.GetPart<Brain>()!.OpinionOf(wolf, g.TurnsSurvived));
        Assert.Equal(0, g.Player.GetStat(Stats.Hitpoints)!.Penalty);
    }

    private static GameObject ConditionTestsAt(GameState g, string blueprint, int x, int y) => Put(g, blueprint, x - g.Player.X, y - g.Player.Y);

    // 使用者定：看起來「難」以上的不主動惹；自己這邊剩下的生命加起來不到對方（連會來幫忙的同伴）的也不打
    [Theory]
    [InlineData(1, "Goat", 1, false)]
    [InlineData(2, "Goat", 1, true)]
    [InlineData(2, "Goat", 3, false)]
    [InlineData(2, "Horse", 1, false)]
    [InlineData(2, "GiantEagle", 1, false)]
    public void 狼先看打不打得過(int wolves, string prey, int herd, bool attacks)
    {
        var (g, pack, others) = Hunt(wolves, prey, herd);
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.Equal(attacks, others.Any(o => o.GetStat(Stats.Hitpoints)!.Penalty > 0));
        Assert.All(pack, o => Assert.False(o.IsDead));
    }

    [Fact]
    public void 受了傷的狼不再去惹下一隻()
    {
        var (g, pack, others) = Hunt(2, "Goat", 1);
        foreach (var o in pack)
        {
            o.RemovePart(o.GetPart<NaturalHealing>()!);
            o.GetStat(Stats.Hitpoints)!.Penalty = 1;
        }
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.Equal(0, others[0].GetStat(Stats.Hitpoints)!.Penalty);
    }

    [Fact]
    public void 野獸血少就跑_怪物不會()
    {
        var (g, pack, others) = Hunt(1, "Goat", 1);
        foreach (var o in others) g.Zone.Remove(o);
        var wolf = pack[0];
        wolf.RemovePart(wolf.GetPart<NaturalHealing>()!);
        var ogre = GameObjectFactory.Create("Ogre");
        g.Zone.Add(ogre, wolf.X, wolf.Y + 5);
        foreach (var o in new[] { wolf, ogre }) o.GetStat(Stats.Hitpoints)!.Penalty = o.GetStat(Stats.Hitpoints)!.BaseValue * 3 / 4;
        g.Wait();
        g.Wait();
        Assert.True(wolf.GetPart<SelfPreservation>()!.RetreatTurns > 0);
        Assert.Null(ogre.GetPart<SelfPreservation>());
    }

    // 空地上幾隻狼，3 格外幾隻不會動的動物；冒險者在遠處，整區都看過
    private static (GameState G, List<GameObject> Pack, List<GameObject> Others) Hunt(int wolves, string prey, int herd)
    {
        var g = ConditionTests.Field();
        g.UseLight = false;
        for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) g.Zone.Seen[x, y] = true;
        g.Zone.TryMove(g.Player, 70, 12);
        List<GameObject> Line(string blueprint, int count, int x) => Enumerable.Range(0, count).Select(i =>
        {
            var o = GameObjectFactory.Create(blueprint);
            g.Zone.Add(o, x, 10 + i);
            return o;
        }).ToList();
        var (pack, others) = (Line("Wolf", wolves, 20), Line(prey, herd, 23));
        foreach (var o in others) o.ApplyEffect(new ParalyzedEffect { Duration = 9999 });
        return (g, pack, others);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void 冒險者練起來以後狼不主動來咬(int level, bool attacks)
    {
        var g = ConditionTests.Field();
        g.UseLight = false;
        for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) g.Zone.Seen[x, y] = true;
        g.Player.GetStat(Stats.Level)!.BaseValue = level;
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var wolf = ConditionTests.Put(g, "Wolf", 3, 0, hostile: false);
        wolf.GetPart<Brain>()!.Faction = "Beasts";
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.Equal(attacks, wolf.GetPart<Brain>()!.Locked);
    }

    [Fact]
    public void 沒探索過的地方不會互打()
    {
        var g = Field(seen: false);
        Hide(g);
        var wolf = ConditionTestsAt(g, "Wolf", 40, 12);
        var goat = ConditionTestsAt(g, "Goat", 41, 12);
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.Equal(0, goat.GetStat(Stats.Hitpoints)!.Penalty);
        Assert.Equal(0, wolf.GetPart<Brain>()!.TargetId);
    }

    [Fact]
    public void 狼跟哥布林互不侵犯()
    {
        var g = Field();
        Hide(g);
        var both = new[] { ConditionTestsAt(g, "Wolf", 40, 12), ConditionTestsAt(g, "Goblin", 41, 12), ConditionTestsAt(g, "Wolf", 40, 13) };
        for (var i = 0; i < 40; i++) g.Wait();
        Assert.All(both, o => Assert.Equal(0, o.GetStat(Stats.Hitpoints)!.Penalty));
    }

    [Fact]
    public void 挑目標_一成隨機一成最後其餘第一個()
    {
        var list = Enumerable.Range(0, 4).Select(_ => GameObjectFactory.Create("Goat")).ToList();
        var rng = new Random(1);
        const int n = 40_000;
        var picks = new int[4];
        for (var i = 0; i < n; i++) picks[list.IndexOf(GameState.PickTarget(list, rng))]++;
        // 第一個 80%＋2.5%，最後 10%＋2.5%，中間各 2.5%
        Assert.InRange(picks[0] * 100.0 / n, 81.5, 83.5);
        Assert.InRange(picks[3] * 100.0 / n, 11.5, 13.5);
        Assert.InRange(picks[1] * 100.0 / n, 2, 3);
        Assert.InRange(picks[2] * 100.0 / n, 2, 3);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 冒險者排在最前面_就算別人比較近()
    {
        var player = 0;
        for (var i = 0; i < 40; i++)
        {
            var g = Field();
            var wolf = Put(g, "Wolf", 4, 0);
            Put(g, "Goat", 5, 1);
            g.Wait();
            if (wolf.GetPart<Brain>()!.Locked) player++;
        }
        // 兩個候選：第一個 85%
        Assert.InRange(player, 26, 40);
    }

    [Fact]
    public void 追殺中惹到別人排進等候名單_目標死了就換下一個()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 1, 0);
        var goat = Put(g, "Goat", 2, 0);
        var brain = wolf.GetPart<Brain>()!;
        brain.Locked = true;
        goat.GetPart<Brain>()!.AddOpinion(wolf, OpinionKind.Attack, g.TurnsSurvived);
        for (var i = 0; i < 10 && brain.Waiting == ""; i++) g.Wait();
        Assert.True(brain.Locked);
        Assert.Equal(goat.Id.ToString(), brain.Waiting);
        var back = ConditionTests.Reload(g);
        Assert.Equal(brain.Waiting, back.Zone.Creatures.Single(o => o.Blueprint == "Wolf").GetPart<Brain>()!.Waiting);
        // 冒險者不再是敵人：換山羊
        g.Reputations["Beasts"] = 0;
        g.Wait();
        g.Wait();
        Assert.Equal(goat.Id, brain.TargetId);
    }

    [Fact]
    public void 追殺別的生物存檔讀檔後接著追()
    {
        var g = Field();
        Hide(g);
        var wolf = ConditionTestsAt(g, "Wolf", 40, 12);
        var goat = ConditionTestsAt(g, "Goat", 45, 12);
        for (var i = 0; i < 10 && wolf.GetPart<Brain>()!.TargetId == 0; i++) g.Wait();
        Assert.Equal(goat.Id, wolf.GetPart<Brain>()!.TargetId);
        var back = ConditionTests.Reload(g);
        var (w, t) = (back.Zone.Creatures.Single(o => o.Blueprint == "Wolf"), back.Zone.Creatures.Single(o => o.Blueprint == "Goat"));
        Assert.Equal(t.Id, w.GetPart<Brain>()!.TargetId);
        for (var i = 0; i < 20; i++) back.Wait();
        Assert.True(t.GetStat(Stats.Hitpoints)!.Penalty > 0);
    }

    [Fact]
    public void 走不到目標就打身邊的敵人()
    {
        var g = Field();
        Hide(g);
        var wolf = ConditionTestsAt(g, "Wolf", 40, 12);
        var goat = ConditionTestsAt(g, "Goat", 40, 13);
        wolf.GetPart<Brain>()!.Locked = true;
        g.Wait();
        Assert.Equal(goat.Id, wolf.GetPart<Brain>()!.TargetId);
        Assert.Equal(Brain.PlayerTarget.ToString(), wolf.GetPart<Brain>()!.Waiting);
    }

    [Theory]
    [InlineData("Wolf", true)] // 對哥布林是中立
    [InlineData("Goat", false)] // 哥布林敵視的，擋在中間照樣射
    public void 不敵對的擋在中間就不射(string between, bool holds)
    {
        var g = Field();
        var goblin = Put(g, "Goblin", 6, 0);
        goblin.GetPart<Inventory>()!.Objects.Add(GameObjectFactory.Create("ShortBow"));
        goblin.GetPart<Inventory>()!.Objects.Add(TestData.Arrows(20));
        goblin.GetPart<Brain>()!.Locked = true;
        var other = Put(g, between, 3, 0);
        other.RemovePart(other.GetPart<MeleeWeapon>()!);
        other.ApplyEffect(new ParalyzedEffect { Duration = 50 });
        g.Wait();
        Assert.Equal(holds ? 20 : 19, goblin.GetPart<Inventory>()!.Objects.Where(o => o.HasPart<Ammo>()).Sum(o => o.Count));
    }

    [Fact]
    public void 生物打死生物_留屍體_冒險者沒有經驗_看得到的訊息是灰的()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 5, 0);
        var goat = Put(g, "Goat", 6, 0);
        goat.GetPart<Corpse>()!.Chance = 100;
        goat.GetStat(Stats.Hitpoints)!.BaseValue = 1;
        g.Reputations["Beasts"] = 0;
        var xp = g.Xp;
        for (var i = 0; i < 60 && !goat.IsDead; i++) g.Wait();
        Assert.True(goat.IsDead);
        Assert.Equal(xp, g.Xp);
        Assert.Contains(g.Zone.AllObjects(), o => o.HasTag("Corpse"));
        var line = g.Log.IndexOf("山羊死了。");
        Assert.True(line >= 0);
        Assert.All(Enumerable.Range(0, g.Log.Count).Where(i => g.Log[i].StartsWith("狼")), i => Assert.All(g.ColorsOf(i), c => Assert.Equal('y', c)));
        Assert.All(g.ColorsOf(line), c => Assert.Equal('y', c));
    }

    [Fact]
    public void 旁邊互打不打斷自動動作()
    {
        var g = Field();
        Put(g, "Wolf", 8, 0);
        Put(g, "Goat", 9, 0);
        g.Reputations["Beasts"] = 0;
        Assert.True(g.StartWait(30));
        while (g.TickAuto()) { }
        Assert.Equal("你結束等待。", g.Log[^1]);
    }
}
