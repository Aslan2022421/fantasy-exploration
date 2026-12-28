namespace FantasyExploration.Engine;

// 流血、中毒、生病（U2，出處：本機 Qud 2.0.213 的 Effects.Bleeding、Poisoned、Ill）

// 會慢慢受傷的：記得是誰弄的，死因與經驗算他的。讀檔後只認得出是不是冒險者
public abstract class WoundEffect : Effect
{
    private GameObject? owner;

    public GameObject? Owner
    {
        get => owner ?? (ByPlayer ? Parent.FindGame()?.Player : null);
        set => (owner, ByPlayer) = (value, value?.HasTag("Player") == true);
    }

    public bool ByPlayer { get; set; }

    // 又中了一次：時間與是誰弄的照新的算
    internal void Renew(WoundEffect again) => (Duration, Owner) = (again.Duration, again.Owner);

    // 同一回合前一個傷口已經要了牠的命就不再算
    protected void Hurt(int amount, string how, params string[] tags)
    {
        if (Parent.IsDead) return;
        Damage.Deal(Parent, amount, Owner, tags.Append(DamageTags.Unavoidable), null,
            dealt => { if (dealt > 0) Parent.Say($"{Parent.Name}{how}，受到 {dealt} 點傷害。", badFor: Parent.HasTag("Player")); });
    }
}

// 流血（Bleeding）：每回合結束先擲體質，過了就停；沒過難度少 1，再受這次的傷害。沒有回合上限。
// 能合併的傷口碰到能合併的，只留較高的難度與傷害；不能合併的各自存在。沒有血的不會中。
// 一個傷口只能包紮一次（Bandaged），疊上更重的傷口又能再包
public sealed class BleedingEffect : WoundEffect, IHandle<EndTurnEvent>
{
    public string DamageDice { get; set; } = "1";
    public int SaveTarget { get; set; } = 20;
    public bool Stacks { get; set; } = true;
    public bool Bandaged { get; set; }

    public override string Name => "流血";
    public override string Details => $"每回合受 {DamageDice} 點傷害，直到止住。{(Bandaged ? "已經包紮過。" : "")}";
    public override string StartText => "流血了！";
    public override string EndText => "止住血了。";
    public override EffectKind Kind => EffectKind.Circulatory | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("♥", DfColor.Red);
    public override bool CountsDown => false;

    public override bool Merge(GameObject target)
    {
        if (!Stacks || target.Effects.OfType<BleedingEffect>().FirstOrDefault(b => b.Stacks) is not { } old) return true;
        if (SaveTarget > old.SaveTarget) (old.SaveTarget, old.Bandaged) = (SaveTarget, false);
        if (Severity > old.Severity) (old.DamageDice, old.Bandaged) = (DamageDice, false);
        return false;
    }

    // 平均傷害的兩倍，比誰比較重用
    internal int Severity => Dice.Range(DamageDice).Min + Dice.Range(DamageDice).Max;

    // 包紮：難度先降 easier，當場再擲一次，過了就止住
    internal void Staunch(int easier, Random rng)
    {
        Bandaged = true;
        SaveTarget -= easier;
        if (SavingThrow.Make(Parent, Stats.Constitution, SaveTarget, rng, vs: "Bleeding")) Parent.RemoveEffect(this);
    }

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.IsDead) return true;
        if (SavingThrow.Make(Parent, Stats.Constitution, SaveTarget, e.Rng, vs: "Bleeding"))
        {
            Parent.RemoveEffect(this);
            return true;
        }
        SaveTarget--;
        Hurt(Dice.Roll(DamageDice, e.Rng), "流血", DamageTags.Bleeding);
        if (!Parent.IsDead) Parent.FindGame()?.Bled(Parent);
        return true;
    }
}

// 中毒（Poisoned）：每次輪到自己受「擲骰 ÷ 2，無條件進位」，然後少 1 回合；時間到變成生病，
// 長度 35＋等級 × 4.5 ×（0.8～1.2）。又中毒不另外掛，回合、傷害、等級各取大的
public sealed class PoisonedEffect : WoundEffect, IHandle<TurnStartingEvent>
{
    public string DamageDice { get; set; } = "1";
    public int Level { get; set; } = 1;

    public override string Name => "中毒";
    public override string Details => $"每回合受 {DamageDice} 的一半那麼多傷害。不會自然回血，治療只有一半。毒退了會生病。";
    public override string StartText => "中毒了！";
    public override EffectKind Kind => EffectKind.Metabolic | EffectKind.Negative | EffectKind.Removable;
    public override EffectMark? Mark => new("♥", DfColor.LightGreen);
    public override bool CountsDown => false;
    public override bool StopsHealing => true;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<PoisonedEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        old.Level = Math.Max(old.Level, Level);
        if (Dice.Range(DamageDice).Max > Dice.Range(old.DamageDice).Max) old.DamageDice = DamageDice;
        return false;
    }

    public bool HandleEvent(TurnStartingEvent e)
    {
        Hurt((Dice.Roll(DamageDice, e.Rng) + 1) / 2, "中毒", DamageTags.Poison);
        if (Parent.IsDead || Duration == Indefinite || --Duration > 0) return true;
        var ill = new IllEffect { Duration = e.Rng.Next((int)(35 + 0.8 * Level * 4.5), (int)(35 + 1.2 * Level * 4.5) + 1) };
        Parent.RemoveEffect(this);
        Parent.ApplyEffect(ill);
        return true;
    }
}

// 生病（Ill）：又中取較久的
public sealed class IllEffect : Effect
{
    public override string Name => "生病";
    public override string Details => "不會自然回血，治療只有一半。";
    public override string StartText => "生病了。";
    public override string EndText => "的病好了。";
    public override EffectKind Kind => EffectKind.Metabolic | EffectKind.Negative | EffectKind.Removable;
    public override bool StopsHealing => true;

    public override bool Merge(GameObject target)
    {
        if (target.GetEffect<IllEffect>() is not { } old) return true;
        old.Duration = Math.Max(old.Duration, Duration);
        return false;
    }
}
