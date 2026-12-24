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
            Compare("力量加成", Signed(old.GetPart<MeleeWeapon>()?.MaxStrengthBonus ?? 0), Signed(now.GetPart<MeleeWeapon>()?.MaxStrengthBonus ?? 0));
            // 準度：每發最多偏幾度，越小越準
            Compare("每發多偏", (old.GetPart<MissileWeapon>()?.WeaponAccuracy ?? 0).ToString(), (now.GetPart<MissileWeapon>()?.WeaponAccuracy ?? 0).ToString(), " 度");
            Compare("護甲值", Signed(old.WornArmorValue), Signed(now.WornArmorValue));
            Compare("格擋時護甲值", Signed(old.GetPart<Shield>()?.AV ?? 0), Signed(now.GetPart<Shield>()?.AV ?? 0));
            Compare("閃避值", Signed(Dodge(old)), Signed(Dodge(now)));
            foreach (var (_, name, of) in Armor.StatBonuses) Compare(name, Signed(Bonus(old, of)), Signed(Bonus(now, of)));
        }
        return changes;
    }

    private static string Melee(GameObject o) => o.GetPart<MeleeWeapon>() is { } w ? $"{w.MinDamage}～{w.MaxDamage}" : "無";

    private static string Thrown(GameObject o)
    {
        var p = ThrowCombat.Profile(o);
        return $"{p.MinDamage}～{p.MaxDamage}";
    }

    private static int Dodge(GameObject o) => (o.GetPart<Armor>()?.DV ?? 0) + (o.GetPart<Shield>()?.DV ?? 0);
    private static int Bonus(GameObject o, Func<Armor, int> of) => o.GetPart<Armor>() is { } a ? of(a) : 0;
    private static string Signed(int v) => v.ToString("+0;-0;0");
}
