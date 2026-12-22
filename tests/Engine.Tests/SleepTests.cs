using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// U4 扶起與叫醒
public class HelpUpTests
{
    public HelpUpTests() => TestData.Load();

    private static GameState Field() => ConditionTests.Field();

    [Fact]
    public void 倒地又動不了的可以扶起_花一個動作_站得起來的沒有這一項()
    {
        var g = Field();
        var villager = ConditionTests.Put(g, "Villager", 1, 0, hostile: false);
        villager.ApplyEffect(new ProneEffect());
        Assert.DoesNotContain(g.ActionsFor(villager), a => a.Command == ProneEffect.StandUp);
        villager.ApplyEffect(new ImmobilizedEffect { SaveTarget = 99 });
        g.Wait();
        g.Wait();
        Assert.True(villager.HasEffect<ProneEffect>());
        var start = g.TurnsSurvived;
        g.Perform(villager, ProneEffect.StandUp);
        Assert.Empty(villager.Effects);
        Assert.Equal(1, g.TurnsSurvived - start);
    }

    [Fact]
    public void 太遠扶不到_自己沒有扶起()
    {
        var g = Field();
        var villager = ConditionTests.Put(g, "Villager", 3, 0, hostile: false);
        foreach (var o in new[] { villager, g.Player })
        {
            o.ApplyEffect(new ImmobilizedEffect { SaveTarget = 99 });
            o.ApplyEffect(new ProneEffect());
        }
        g.Perform(villager, ProneEffect.StandUp);
        Assert.True(villager.HasEffect<ProneEffect>());
        Assert.DoesNotContain(g.ActionsFor(g.Player), a => a.Command == ProneEffect.StandUp);
    }

    [Fact]
    public void 叫醒睡著的人_花一個動作_不暈眩_一陣子不會再睡著()
    {
        var g = Field();
        var villager = ConditionTests.Put(g, "Villager", 1, 0, hostile: false);
        var before = ConditionTests.Numbers(villager);
        villager.ApplyEffect(new AsleepEffect { Duration = 100 });
        Assert.Equal(-6, villager.DodgeValue);
        Assert.False(g.CanTalk(villager, out _));
        var start = g.TurnsSurvived;
        g.Perform(villager, AsleepEffect.Wake);
        Assert.False(villager.HasEffect<AsleepEffect>());
        Assert.False(villager.HasEffect<DazedEffect>());
        Assert.Equal(before, ConditionTests.Numbers(villager));
        Assert.Equal(1, g.TurnsSurvived - start);
        Assert.False(villager.ApplyEffect(new AsleepEffect { Duration = 100 }));
        for (var i = 0; i < 6; i++) g.Wait();
        Assert.True(villager.ApplyEffect(new AsleepEffect { Duration = 100 }));
    }

    [Fact]
    public void 打睡著的_受傷就醒並暈眩_穿透多四()
    {
        var g = Field();
        var goblin = ConditionTests.Put(g, "Goblin", 1, 0);
        var sword = g.Body.In("RightHand")!.GetPart<MeleeWeapon>()!;
        int Pen(GameObject o)
        {
            var rng = new Random(1);
            for (;;) if (MeleeCombat.Resolve(g.Player, o, sword, rng) is { Hit: true, Critical: false } r) return r.PenetrationPercent;
        }
        goblin.GetStat(Stats.AV)!.BaseValue = 6;
        var awake = Pen(goblin);
        goblin.ApplyEffect(new AsleepEffect { Duration = 100 });
        Assert.Equal(MeleeCombat.PenetrationPercent(4 + sword.PenBonus, 4 + sword.PenBonus + sword.MaxStrengthBonus, 6), Pen(goblin));
        Assert.True(Pen(goblin) > awake);
        Damage.Deal(goblin, 1, g.Player);
        Assert.False(goblin.HasEffect<AsleepEffect>());
        Assert.InRange(goblin.GetEffect<DazedEffect>()!.Duration, 3, 4);
    }
}
