namespace FantasyExploration.Engine;

// 挨打時把 Percent % 的傷害彈回給攻擊的人（照 Qud 的 ReflectDamage）：捨去小數、至少 1 點，遠近都彈。
// 掛在裝備上的，穿戴著的時候彈（Body 轉過來，Qud 的 ModGlassArmor）。
// 彈回的傷害帶原來的標記，再加上 Reflected；有這個標記的不再彈
public sealed class ReflectDamage : Part, IHandle<BeforeApplyDamageEvent>
{
    public int Percent { get; set; } = 100;

    public bool HandleEvent(BeforeApplyDamageEvent e) => Reflect(Parent, e);

    // who 是挨打的那個：自己，或穿戴著它的人
    internal bool Reflect(GameObject who, BeforeApplyDamageEvent e)
    {
        if (e.Attacker is not { IsDead: false } attacker || attacker == who || e.Damage <= 0 || Percent <= 0 || e.Tags.Contains(DamageTags.Reflected)) return true;
        var amount = Math.Max(1, e.Damage * Percent / 100);
        Damage.Deal(attacker, amount, who, e.Tags.Append(DamageTags.Reflected),
            report: dealt => { if (dealt > 0) attacker.Say($"{who.Name}把 {dealt} 點傷害彈回給{attacker.Name}。", badFor: true); });
        return true;
    }
}
