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

        // 投擲武器格看的是丟出去的傷害
        if (slot.Id == Body.ThrownSlot) Compare("投擲傷害", Thrown(old), Thrown(now));
        else
        {
            Compare("傷害", Melee(old), Melee(now));
            Compare("穿透", Signed(old.GetPart<MeleeWeapon>()?.PenBonus ?? 0), Signed(now.GetPart<MeleeWeapon>()?.PenBonus ?? 0));
            Compare("命中率", Signed(Hit(old)), Signed(Hit(now)), "%");
            Compare("暴擊率", Crit(old), Crit(now), "%");
            Compare("力量加成", Signed(old.GetPart<MeleeWeapon>()?.MaxStrengthBonus ?? 0), Signed(now.GetPart<MeleeWeapon>()?.MaxStrengthBonus ?? 0));
            // 準度：每發最多偏幾度，越小越準
            Compare("每發多偏", (old.GetPart<MissileWeapon>()?.WeaponAccuracy ?? 0).ToString(), (now.GetPart<MissileWeapon>()?.WeaponAccuracy ?? 0).ToString(), " 度");
            Compare("護甲值", Signed(old.WornArmorValue), Signed(now.WornArmorValue));
            Compare("格擋時護甲值", Signed(old.GetPart<Shield>()?.AV ?? 0), Signed(now.GetPart<Shield>()?.AV ?? 0));
            Compare("閃避值", Signed(Dodge(old)), Signed(Dodge(now)));
            foreach (var (stat, name) in GearStats.All) Compare(name, Signed(GearStats.Of(old, stat)), Signed(GearStats.Of(now, stat)));
            Compare("負重上限", Signed(old.GetPart<Armor>()?.CarryBonus ?? 0), Signed(now.GetPart<Armor>()?.CarryBonus ?? 0), "%");
            Compare("箭的穿透", Signed(old.GetPart<MissileWeapon>()?.PenetrationBonus ?? 0), Signed(now.GetPart<MissileWeapon>()?.PenetrationBonus ?? 0));
            Compare("箭的最大傷害", Signed(old.GetPart<MissileWeapon>()?.MaxDamageBonus ?? 0), Signed(now.GetPart<MissileWeapon>()?.MaxDamageBonus ?? 0));
            Compare("照亮", (old.GetPart<LightSource>()?.Radius ?? 0).ToString(), (now.GetPart<LightSource>()?.Radius ?? 0).ToString(), " 格");
        }
        Compare("重量", One(old), One(now));
        return changes;
    }

    private static string Melee(GameObject o) => o.GetPart<MeleeWeapon>() is { } w ? $"{w.MinDamage}～{w.MaxDamage}" : "無";

    private static int Hit(GameObject o) => 5 * ((o.GetPart<MeleeWeapon>()?.HitBonus ?? 0) + (o.GetPart<Armor>()?.ToHit ?? 0));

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
