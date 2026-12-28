namespace FantasyExploration.Engine;

// 自然回復（照 Qud 的 NaturalHealing）：每次輪到自己動，累積 20＋2×體質修正＋2×感知修正 點，
// 累積超過 100 時，每 100 點回 1 點生命，餘數留著。受傷後計數設為 10，每次輪到自己動減 1，減到 0 才又開始累積。
// 中毒、生病、脫水時不累積
public sealed class NaturalHealing : Part, IHandle<BeginTakeActionEvent>, IHandle<TookDamageEvent>
{
    public const int PauseAfterHit = 10;

    public int HitCounter { get; set; }
    public int RegenCounter { get; set; }

    public bool HandleEvent(TookDamageEvent e)
    {
        HitCounter = PauseAfterHit;
        return true;
    }

    public bool HandleEvent(BeginTakeActionEvent e)
    {
        if (e.DryRun) return true;
        if (HitCounter > 0) HitCounter--;
        if (HitCounter > 0 || !Parent.HealsNaturally || Parent.GetPart<Stomach>() is { Dehydrated: true }) return true;
        var gain = Math.Max(0, 20 + 2 * Parent.StatMod(Stats.Constitution) + 2 * Parent.StatMod(Stats.Perception));
        foreach (var meal in Parent.Effects.OfType<CookedEffect>()) gain = meal.Healed(gain);
        RegenCounter += gain;
        if (RegenCounter <= 100) return true;
        var heal = RegenCounter / 100;
        RegenCounter %= 100;
        if (Parent.GetStat(Stats.Hitpoints) is { } hp) hp.Penalty = Math.Max(0, hp.Penalty - heal);
        return true;
    }
}
