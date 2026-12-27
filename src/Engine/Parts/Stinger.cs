namespace FantasyExploration.Engine;

// 尾針（照 Qud 的 Stinger）：每次近戰攻擊之外，有 Chance % 再用 Weapon 那一種天生武器打一下（GameState.Swing）。
// 命中與穿透另外判定
public sealed class Stinger : Part
{
    public string Weapon { get; set; } = "";
    public int Chance { get; set; } = 20;

    private GameObject? weapon;
    internal GameObject WeaponObject => weapon ??= GameObjectFactory.Create(Weapon);
}

// 刺進去就讓對方麻痺（照 Qud 的 StingerParalysisProperties）：掛在尾針上，要穿透護甲才算。
// 擲體質，難度是 14＋2×Level，再加螫的人的體質修正；沒過麻痺 Duration 回合
public sealed class ParalyzeOnSting : Part, IHandle<AttackHitEvent>
{
    public int Level { get; set; } = 1;
    public string Duration { get; set; } = "1d3+1";

    public int SaveTarget => 14 + 2 * Level;

    public bool HandleEvent(AttackHitEvent e)
    {
        if (!e.Target.IsCreature || e.Penetrations <= 0) return true;
        if (SavingThrow.Make(e.Target, Stats.Constitution, SaveTarget, e.Rng, e.Attacker, vs: "Poison"))
            e.Target.Say($"{e.Target.Name}抵抗住{e.Attacker.Name}的毒。", goodFor: true);
        else e.Target.ApplyEffect(new ParalyzedEffect { Duration = Dice.Roll(Duration, e.Rng) });
        return true;
    }
}
