namespace FantasyExploration.Engine;

// 拿會發熱的東西打中人：近戰打中時，對方體溫不到 MaxTemp 時有 Percent% 機率加 Heat 度，算外來的加熱。
// RequiresLit 是只有點著的東西才算（火把）；拿去撞的人、武器都收得到 AttackHitEvent
public sealed class TemperatureOnHit : Part, IHandle<AttackHitEvent>
{
    public int Percent { get; set; } = 25;
    public int Heat { get; set; } = 400;
    public int MaxTemp { get; set; } = 400;
    public bool RequiresLit { get; set; }

    public bool HandleEvent(AttackHitEvent e)
    {
        if (!e.Target.IsCreature || e.Target.IsDead) return true;
        if (RequiresLit && Parent.GetPart<Torch>()?.Lit != true) return true;
        if (Thermal.Of(e.Target) >= MaxTemp) return true;
        if (e.Rng.Next(100) < Percent) Thermal.Heat(e.Target, Heat);
        return true;
    }
}
