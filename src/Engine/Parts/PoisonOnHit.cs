namespace FantasyExploration.Engine;

// 打中就讓對方中毒（照 Qud 的 PoisonOnHit）：掛在生物身上，或掛在武器上。預設值照 Qud：每次打中都觸發，
// 擲體質難度 15，沒過中 6～9 回合、每回合 3d3 的一半；毒的等級就是難度，決定毒退之後病多久
public sealed class PoisonOnHit : Part, IHandle<AttackHitEvent>
{
    public int Chance { get; set; } = 100;
    public int Strength { get; set; } = 15;
    public string DamageDice { get; set; } = "3d3";
    public string Duration { get; set; } = "6-9";

    public bool HandleEvent(AttackHitEvent e)
    {
        if (!e.Target.IsCreature || e.Rng.Next(100) >= Chance) return true;
        if (SavingThrow.Make(e.Target, Stats.Constitution, Strength, e.Rng, vs: "Poison")) return true;
        e.Target.ApplyEffect(new PoisonedEffect { Duration = Dice.Roll(Duration, e.Rng), DamageDice = DamageDice, Level = Strength, Owner = e.Attacker });
        return true;
    }
}
