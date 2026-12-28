namespace FantasyExploration.Engine;

// 打中就可能讓對方流血（照 Qud 的 BleedingOnHit）：沒穿透護甲也算，沒有另外的抵抗；掛上的傷口每回合 1 點、難度 20（Qud 的 Bleeding）。
// Chance 是每次打中的機率（%），各種生物照紫色晶石的 Bleeding_Chance（出處寫在 data/blueprints/Creatures.xml 開頭）
public sealed class BleedingOnHit : Part, IHandle<AttackHitEvent>
{
    public int Chance { get; set; } = 100;
    public int SaveTarget { get; set; } = 20;
    public string DamageDice { get; set; } = "1";

    public bool HandleEvent(AttackHitEvent e)
    {
        if (e.Target.IsCreature && e.Rng.Next(100) < Chance)
            e.Target.ApplyEffect(new BleedingEffect { DamageDice = DamageDice, SaveTarget = SaveTarget, Owner = e.Attacker });
        return true;
    }
}
