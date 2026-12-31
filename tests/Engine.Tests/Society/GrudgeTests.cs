using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W2 個人恩怨與求援：分數與累加上限、到期、旁觀者幫不幫、死後報仇、意外打到
public class GrudgeTests
{
    public GrudgeTests() => TestData.Load();

    private const string Home = "Village:1.1";

    // 空曠的草原中間，只有冒險者
    private static GameState Field()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        return g;
    }

    private static GameObject Villager(GameState g, int dx, int dy, string faction = Home, bool calm = true)
    {
        var o = ConditionTests.Put(g, "Villager", dx, dy, hostile: false);
        (o.GetPart<Brain>()!.Faction, o.GetPart<Brain>()!.Calm) = (faction, calm);
        return o;
    }

    [Theory]
    [InlineData(OpinionKind.Attack, -75, -375)]
    [InlineData(OpinionKind.AttackAlly, -75, -375)]
    [InlineData(OpinionKind.KilledAlly, -200, -1000)]
    [InlineData(OpinionKind.Theft, -20, -200)]
    [InlineData(OpinionKind.Trespass, -25, -25)]
    [InlineData(OpinionKind.FriendlyFire, -5, -5)]
    public void 每種恩怨的分數與累加上限(OpinionKind kind, int once, int most)
    {
        var g = Field();
        var goat = ConditionTests.Put(g, "Goat", 5, 0, hostile: false);
        var brain = goat.GetPart<Brain>()!;
        brain.AddOpinion(g.Player, kind, 0);
        Assert.Equal(once, g.FeelingOf(goat, g.Player));
        for (var i = 0; i < 20; i++) brain.AddOpinion(g.Player, kind, 1);
        Assert.Equal(most, g.FeelingOf(goat, g.Player));
        // 隔 1200 回合再發生，也不會超過上限
        brain.AddOpinion(g.Player, kind, 1300);
        Assert.Equal(most, brain.OpinionOf(g.Player, 1300));
    }

    [Fact]
    public void 十四天後消掉_再發生就重新算()
    {
        var g = Field();
        var brain = ConditionTests.Put(g, "Goat", 5, 0, hostile: false).GetPart<Brain>()!;
        brain.AddOpinion(g.Player, OpinionKind.Attack, 100);
        Assert.Equal(-75, brain.OpinionOf(g.Player, 100 + 16799));
        Assert.Equal(0, brain.OpinionOf(g.Player, 100 + 16800));
        brain.AddOpinion(g.Player, OpinionKind.Attack, 10_000);
        Assert.Equal(-150, brain.OpinionOf(g.Player, 100 + 16800));
        brain.AddOpinion(g.Player, OpinionKind.Attack, 40_000);
        Assert.Equal(-75, brain.OpinionOf(g.Player, 40_000));
    }

    [Fact]
    public void 已經敵對就不再累加()
    {
        var g = Field();
        var v = Villager(g, 1, 0);
        for (var i = 0; i < 5; i++) g.ForceAttack(1, 0);
        Assert.Equal(-75, v.GetPart<Brain>()!.OpinionOf(g.Player, g.TurnsSurvived));
        Assert.Single(g.Log, l => l == "村民被激怒了。");
    }

    // 旁觀者：同村的、別村但喜歡他的、無所謂的、跟求援者同派卻更喜歡冒險者的
    [Fact]
    public void 被打時誰會來幫()
    {
        var g = Field();
        var target = Villager(g, 1, 0);
        var same = Villager(g, 3, 1);
        var stranger = Villager(g, 3, -1, "Village:2.2");
        var goat = ConditionTests.Put(g, "Goat", 0, 3, hostile: false);
        var far = Villager(g, 25, 0);
        g.ForceAttack(1, 0);
        Assert.True(same.GetPart<Brain>()!.HasOpinion(g.Player, OpinionKind.AttackAlly));
        Assert.True(g.IsHostile(same));
        Assert.All(new[] { stranger, goat, far }, o => Assert.Equal(0, o.GetPart<Brain>()!.OpinionOf(g.Player, g.TurnsSurvived)));
        Assert.Contains("村民的同伴也把你當成敵人了。", g.Log);
        Assert.True(g.IsHostile(target));
    }

    [Fact]
    public void 更喜歡攻擊者的不幫_睡著的先醒來這次不幫()
    {
        var g = Field();
        // 狼咬村民：跟村民同派的來幫；睡著的先醒
        var wolf = ConditionTests.Put(g, "Wolf", 1, 0, hostile: false);
        var target = Villager(g, 2, 0);
        var helper = Villager(g, 4, 1);
        var sleeper = Villager(g, 4, -1);
        sleeper.ApplyEffect(new AsleepEffect { Duration = 100 });
        var fond = Villager(g, 5, 0);
        // 這一個對狼的好感比對同村的高
        fond.GetPart<Brain>()!.Faction = "";
        var attacked = typeof(GameState).GetMethod("Attacked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        attacked.Invoke(g, new object[] { target, wolf });
        Assert.Equal(Attitude.Hostile, g.AttitudeOf(target, wolf));
        Assert.Equal(Attitude.Hostile, g.AttitudeOf(helper, wolf));
        Assert.Equal(Attitude.Neutral, g.AttitudeOf(sleeper, wolf));
        Assert.False(sleeper.HasEffect<AsleepEffect>());
        Assert.Equal(Attitude.Neutral, g.AttitudeOf(fond, wolf));
        // 跟攻擊者同派的不幫
        var pack = ConditionTests.Put(g, "Wolf", 3, 3, hostile: false);
        pack.GetPart<Brain>()!.Faction = wolf.GetPart<Brain>()!.Faction = "Beasts";
        attacked.Invoke(g, new object[] { target, wolf });
        Assert.False(pack.GetPart<Brain>()!.HasOpinion(wolf, OpinionKind.AttackAlly));
    }

    [Fact]
    public void 一下打死的_只有同派來報仇()
    {
        var g = Field();
        var target = Villager(g, 1, 0);
        var same = Villager(g, 3, 1);
        // 喜歡那一派的外人：好感 50，被激怒過才會來報仇
        var fan = ConditionTests.Put(g, "Goat", 3, -1, hostile: false);
        Factions.LoadXml("""<factions><faction Name="FansOfHome"><feeling Faction="Village:1.1" Value="50" /></faction></factions>""");
        fan.GetPart<Brain>()!.Faction = "FansOfHome";
        Damage.Deal(target, 1_000_000, g.Player);
        Assert.Equal(-200, same.GetPart<Brain>()!.OpinionOf(g.Player, g.TurnsSurvived));
        Assert.Equal(0, fan.GetPart<Brain>()!.OpinionOf(g.Player, g.TurnsSurvived));

        var second = Villager(g, 1, 0);
        second.GetPart<Brain>()!.AddOpinion(g.Player, OpinionKind.Attack, 0);
        Damage.Deal(second, 1_000_000, g.Player);
        Assert.Equal(-200, fan.GetPart<Brain>()!.OpinionOf(g.Player, g.TurnsSurvived));
    }

    [Theory]
    [InlineData(100, 5)] // 友好：第 5 次必翻
    [InlineData(0, 3)] // 中立：第 3 次必翻
    public void 意外打到的次數(int reputationLevel, int sure)
    {
        var g = Field();
        var v = Villager(g, 5, 0);
        g.Reputations[Home] = reputationLevel == 100 ? 600 : 0;
        var early = 0;
        const int runs = 4000;
        for (var i = 0; i < runs; i++)
        {
            v.GetPart<Brain>()!.Mishaps = "";
            for (var n = 1; n < sure; n++)
                if (g.Mishap(v, g.Player, hurt: true)) early++;
            Assert.True(g.Mishap(v, g.Player, hurt: true));
        }
        // 還沒到次數的：每次（次數＋1）÷ 401，中立 ÷ 201
        var expected = Enumerable.Range(1, sure - 1).Sum(n => (n + 1.0) / (reputationLevel == 100 ? 401 : 201)) * runs;
        Assert.InRange(early, expected * 0.7, expected * 1.3);
    }

    [Fact]
    public void 意外打到_智力不到七的直接翻臉_已經敵對的也是()
    {
        var g = Field();
        Assert.True(g.Mishap(ConditionTests.Put(g, "Goat", 5, 0, hostile: false), g.Player, hurt: true));
        Assert.True(g.Mishap(ConditionTests.Put(g, "Goblin", 6, 0), g.Player, hurt: true));
    }

    [Fact]
    public void 瞄準不敵對的人射箭_沒中也記一小筆()
    {
        var g = Field();
        var v = Villager(g, 10, 0);
        g.Fire(v.X, v.Y);
        Assert.True(v.GetPart<Brain>()!.HasOpinion(g.Player, OpinionKind.FriendlyFire));
    }

    [Fact]
    public void 恩怨與意外次數存檔讀檔()
    {
        var g = Field();
        var v = Villager(g, 5, 0);
        v.GetPart<Brain>()!.AddOpinion(g.Player, OpinionKind.Theft, 3, 2.5);
        g.Mishap(v, g.Player, hurt: true);
        var back = ConditionTests.Reload(g);
        var again = back.Zone.Creatures.Single(o => o.Blueprint == "Villager").GetPart<Brain>()!;
        Assert.Equal(v.GetPart<Brain>()!.Opinions, again.Opinions);
        Assert.Equal(-50, again.OpinionOf(back.Player, 10));
        Assert.Equal(1, again.CountMishap(back.Player, hurt: false));
    }

    [Fact]
    public void 恩怨消了就不再追()
    {
        var g = Field();
        var v = Villager(g, 6, 0);
        v.GetPart<Brain>()!.AddOpinion(g.Player, OpinionKind.Attack, g.TurnsSurvived);
        g.Wait();
        Assert.True(v.GetPart<Brain>()!.Locked);
        v.GetPart<Brain>()!.Opinions = "";
        g.Wait();
        g.Wait();
        Assert.False(v.GetPart<Brain>()!.Locked);
    }
}
