namespace FantasyExploration.Engine;

// 拿會發熱的東西打中人：近戰打中時，對方體溫不到 MaxTemp 就加 Amount（擲骰），算外來的加熱。
// RequiresLit 是只有點著的東西才算（火把）；拿去撞的人、武器都收得到 AttackHitEvent
public sealed class TemperatureOnHit : Part, IHandle<AttackHitEvent>
{
    public string Amount { get; set; } = "3d20";
    public int MaxTemp { get; set; } = 400;
    public bool RequiresLit { get; set; }

    public bool HandleEvent(AttackHitEvent e)
    {
        if (!e.Target.IsCreature || e.Target.IsDead) return true;
        if (RequiresLit && Parent.GetPart<Torch>()?.Lit != true) return true;
        if (Thermal.Of(e.Target) >= MaxTemp) return true;
        Thermal.Heat(e.Target, Dice.Roll(Amount, e.Rng));
        return true;
    }
}
