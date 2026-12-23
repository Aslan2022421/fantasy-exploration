namespace FantasyExploration.Engine;

// 自然回復（照 Qud 的 NaturalHealing）：每次輪到自己動，累積 20＋2×堅韌修正＋2×意志力修正 點，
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
        var gain = Math.Max(0, 20 + 2 * Parent.StatMod(Stats.Toughness) + 2 * Parent.StatMod(Stats.Willpower));
        // 好吃的一餐
        RegenCounter += Parent.GetEffect<MealEffect>()?.Which == MealBonus.Healing ? (int)Math.Round(gain * 1.1) : gain;
        if (RegenCounter <= 100) return true;
        var heal = RegenCounter / 100;
        RegenCounter %= 100;
        if (Parent.GetStat(Stats.Hitpoints) is { } hp) hp.Penalty = Math.Max(0, hp.Penalty - heal);
        return true;
    }
}
