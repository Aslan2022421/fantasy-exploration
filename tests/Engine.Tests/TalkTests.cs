using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T11 說話的條件（D8-12）：CanTalkEvent 送給對方與冒險者、可拒絕並給原因；
// 對方或冒險者不能行動時預設拒絕；敵對照舊不能說；檢查時不觸發回血等副作用
public class TalkTests
{
    public TalkTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    public sealed class RefuseTalk : Part, IHandle<CanTalkEvent>
    {
        public bool HandleEvent(CanTalkEvent e) => e.Reject("我正在忙。");
    }

    public sealed class RefusePlayerTalk : Effect, IHandle<CanTalkEvent>
    {
        public override string Name => "沒心情";
        public override bool CountsDown => false;
        public bool HandleEvent(CanTalkEvent e) => e.Reject("你現在沒心情說話。");
    }

    public sealed class Paralyzed : Effect, IHandle<BeginTakeActionEvent>
    {
        public override string Name => "動不了";
        public override bool CountsDown => false;
        public bool HandleEvent(BeginTakeActionEvent e) => false;
    }

    private static GameObject VillagerAtPlayer(GameState g)
    {
        var (dx, dy) = TestData.FreeDir(g);
        int x = g.Player.X + dx, y = g.Player.Y + dy;
        foreach (var o in g.Zone.ObjectsAt(x, y).ToList()) g.Zone.Remove(o);
        var v = GameObjectFactory.Create("Villager");
        g.Zone.Add(v, x, y);
        return v;
    }

    [Fact]
    public void 一般人可以說話_敵對不行()
    {
        var g = Quiet(2);
        var v = VillagerAtPlayer(g);
        Assert.True(GameState.CanTalk(v));
        Assert.True(g.CanTalk(v, out var reason));
        Assert.Equal("", reason);
        v.GetPart<Brain>()!.Hostile = true;
        Assert.False(GameState.CanTalk(v));
        Assert.False(g.CanTalk(v, out reason));
        Assert.NotEqual("", reason);
    }

    [Fact]
    public void CanTalkEvent送給對方與冒險者_可以拒絕並給原因()
    {
        var g = Quiet(3);
        var v = VillagerAtPlayer(g);
        var spyOther = new TalkSpy();
        var spySelf = new TalkSpy();
        v.AddPart(spyOther);
        g.Player.AddPart(spySelf);
        Assert.True(g.CanTalk(v, out _));
        Assert.Equal((1, 1), (spyOther.Heard, spySelf.Heard));
        v.AddPart(new RefuseTalk());
        Assert.False(g.CanTalk(v, out var reason));
        Assert.Equal("我正在忙。", reason);
        // 冒險者身上的效果也可以拒絕
        var g2 = Quiet(4);
        var v2 = VillagerAtPlayer(g2);
        g2.Player.ApplyEffect(new RefusePlayerTalk { Duration = Effect.Indefinite });
        Assert.False(g2.CanTalk(v2, out reason));
        Assert.Equal("你現在沒心情說話。", reason);
    }

    public sealed class TalkSpy : Part, IHandle<CanTalkEvent>
    {
        public int Heard { get; private set; }
        public bool HandleEvent(CanTalkEvent e) { Heard++; return true; }
    }

    [Fact]
    public void 對方不能行動時預設拒絕_且不會觸發回血或改到狀態()
    {
        var g = Quiet(5);
        var v = VillagerAtPlayer(g);
        var heal = v.GetPart<NaturalHealing>()!;
        (heal.HitCounter, heal.RegenCounter) = (5, 50);
        v.ApplyEffect(new Paralyzed { Duration = Effect.Indefinite });
        Assert.False(g.CanTalk(v, out var reason));
        Assert.Contains("不能說話", reason);
        Assert.Equal((5, 50), (heal.HitCounter, heal.RegenCounter));
    }

    [Fact]
    public void 冒險者不能行動時預設拒絕_且不會觸發回血()
    {
        var g = Quiet(6);
        var v = VillagerAtPlayer(g);
        var heal = g.Player.GetPart<NaturalHealing>()!;
        (heal.HitCounter, heal.RegenCounter) = (3, 40);
        g.Player.ApplyEffect(new Paralyzed { Duration = Effect.Indefinite });
        Assert.False(g.CanTalk(v, out var reason));
        Assert.Equal("你現在不能說話。", reason);
        Assert.Equal((3, 40), (heal.HitCounter, heal.RegenCounter));
    }
}
