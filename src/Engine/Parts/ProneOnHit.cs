namespace FantasyExploration.Engine;

// 打中就可能把對方撲倒：每次打中有 Chance %，對方擲力量抵抗，沒過就倒地。
// 難度照 Qud 的撲擊（Acrobatics_Pounce）：10＋攻擊者的力量修正；機率是使用者定的，Qud 沒有
public sealed class ProneOnHit : Part, IHandle<AttackHitEvent>
{
    public int Chance { get; set; } = 20;
    public int SaveTarget { get; set; } = 10;

    public bool HandleEvent(AttackHitEvent e)
    {
        if (!e.Target.IsCreature || e.Target.HasEffect<ProneEffect>() || e.Rng.Next(100) >= Chance) return true;
        if (SavingThrow.Make(e.Target, Stats.Strength, SaveTarget, e.Rng, e.Attacker, vs: "Knockdown"))
            e.Target.Say($"{e.Target.Name}站穩了，沒被{e.Attacker.Name}撲倒。", goodFor: true);
        else e.Target.ApplyEffect(new ProneEffect());
        return true;
    }
}
