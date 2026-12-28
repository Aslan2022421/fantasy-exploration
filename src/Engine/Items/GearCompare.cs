namespace FantasyExploration.Engine;

// 換裝前後差在哪（V7）：只寫有變的，例如「傷害 1～3 → 1～4」。沒有的項目，數字當 0，傷害寫「無」
public static class GearCompare
{
    public static List<string> Changes(GameObject old, GameObject now, BodySlot slot)
    {
        var changes = new List<string>();
        void Compare(string label, string before, string after, string unit = "")
        {
            if (before != after) changes.Add($"{label} {before} → {after}{unit}");
        }

        // 只是拿著的護甲、盾、弓沒有作用，當成什麼都沒加
        var (oldWorn, nowWorn) = (Body.OnlyHeld(old, slot.Id) ? Nothing : old, Body.OnlyHeld(now, slot.Id) ? Nothing : now);

        // 投擲武器格看的是丟出去的傷害
        if (slot.Id == Body.ThrownSlot) Compare("投擲傷害", Thrown(old), Thrown(now));
        else
        {
            Compare("傷害", Melee(old, slot), Melee(now, slot));
            Compare("穿透", Signed(old.GetPart<MeleeWeapon>()?.PenBonus ?? 0), Signed(now.GetPart<MeleeWeapon>()?.PenBonus ?? 0));
            Compare("命中率", Signed(Hit(old, oldWorn)), Signed(Hit(now, nowWorn)), "%");
            Compare("暴擊率", Crit(old), Crit(now), "%");
            Compare("力量加成", Signed(old.GetPart<MeleeWeapon>()?.MaxStrengthBonus ?? 0), Signed(now.GetPart<MeleeWeapon>()?.MaxStrengthBonus ?? 0));
            // 準度：每發最多偏幾度，越小越準
            Compare("每發多偏", (oldWorn.GetPart<MissileWeapon>()?.WeaponAccuracy ?? 0).ToString(), (nowWorn.GetPart<MissileWeapon>()?.WeaponAccuracy ?? 0).ToString(), " 度");
            Compare("護甲值", Signed(oldWorn.WornArmorValue), Signed(nowWorn.WornArmorValue));
            Compare("格擋時護甲值", Signed(oldWorn.GetPart<Shield>()?.AV ?? 0), Signed(nowWorn.GetPart<Shield>()?.AV ?? 0));
            Compare("閃避值", Signed(Dodge(oldWorn)), Signed(Dodge(nowWorn)));
            foreach (var (stat, name) in GearStats.All) Compare(name, Signed(GearStats.Of(oldWorn, stat)), Signed(GearStats.Of(nowWorn, stat)));
            Compare("負重上限", Signed(oldWorn.GetPart<Armor>()?.CarryBonus ?? 0), Signed(nowWorn.GetPart<Armor>()?.CarryBonus ?? 0), "%");
            Compare("箭的穿透", Signed(oldWorn.GetPart<MissileWeapon>()?.PenetrationBonus ?? 0), Signed(nowWorn.GetPart<MissileWeapon>()?.PenetrationBonus ?? 0));
            Compare("箭的最大傷害", Signed(oldWorn.GetPart<MissileWeapon>()?.MaxDamageBonus ?? 0), Signed(nowWorn.GetPart<MissileWeapon>()?.MaxDamageBonus ?? 0));
            Compare("彈回傷害", (oldWorn.GetPart<ReflectDamage>()?.Percent ?? 0).ToString(), (nowWorn.GetPart<ReflectDamage>()?.Percent ?? 0).ToString(), "%");
            Compare("照亮", (old.GetPart<LightSource>()?.Radius ?? 0).ToString(), (now.GetPart<LightSource>()?.Radius ?? 0).ToString(), " 格");
        }
        Compare("重量", One(old), One(now));
        return changes;
    }

    private static readonly GameObject Nothing = new();

    private static string Melee(GameObject o, BodySlot slot) => (o.GetPart<MeleeWeapon>() ?? (slot.Type == "Hand" ? MeleeWeapon.Improvised : null)) is { } w ? $"{w.MinDamage}～{w.MaxDamage}" : "無";

    private static int Hit(GameObject o, GameObject worn) => 5 * ((o.GetPart<MeleeWeapon>()?.HitBonus ?? 0) + (worn.GetPart<Armor>()?.ToHit ?? 0));

    private static string Crit(GameObject o) =>
        MeleeCombat.CriticalPercentOf(o.GetPart<MissileWeapon>()?.CritBonus ?? o.GetPart<MeleeWeapon>()?.CritBonus ?? 0).ToString();

    // 換上的只有一個，所以比一個的重量
    private static string One(GameObject o) => (o.Weight / Math.Max(1, o.Count)).ToString();

    private static string Thrown(GameObject o)
    {
        var p = ThrowCombat.Profile(o);
        return $"{p.MinDamage}～{p.MaxDamage}";
    }

    private static int Dodge(GameObject o) => (o.GetPart<Armor>()?.DV ?? 0) + (o.GetPart<Shield>()?.DV ?? 0);
    private static string Signed(int v) => v.ToString("+0;-0;0");
}
