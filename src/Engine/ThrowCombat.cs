namespace FantasyExploration.Engine;

// 丟出去的東西的傷害與穿透（S9、D6-1）：專門的投擲物照零件 ThrownWeapon；
// 其他東西 1d2、穿透上限 2、算鈍擊
public readonly record struct ThrowProfile(int MinDamage, int MaxDamage, int MaxPenetration, bool IsBlunt);

// 投擲的數字（照 Qud 2-4-b 與 PLAN D6-1）；只算結果，不扣生命
public static class ThrowCombat
{
    public const int BaseRange = 4;
    public const int RangeRollMax = 6;
    public const int AngleSpread = 10;
    public const int AccurateRoll = 3;

    // 射程：4＋力量修正＋隨機 1～6 格（至少 1 格）
    public static int Range(int strengthMod, int roll) => Math.Max(1, BaseRange + strengthMod + roll);

    // 偏移角度：隨機 −10～+10 度，敏捷修正每 1 點往 0 靠 1 度
    public static int Offset(int raw, int agilityMod) =>
        raw > 0 ? Math.Max(0, raw - agilityMod) : raw < 0 ? Math.Min(0, raw + agilityMod) : 0;

    // 準度：擲 1d（敏捷值），3 以上才算準；沒準的會從所有生物身邊飛過去
    public static bool Accurate(int roll) => roll >= AccurateRoll;

    // 丟這個東西的傷害與穿透上限
    public static ThrowProfile Profile(GameObject item)
    {
        if (item.GetPart<ThrownWeapon>() is { } w) return new(w.MinDamage, w.MaxDamage, w.Penetration, false);
        return new(1, 2, 2, true);
    }

    // 瞄準時顯示的命中率：只看丟得準的機率（1d 敏捷值 ≥3）；目標超出生最大射程就是 0
    public static int AimPercent(GameObject shooter, GameObject? target, int distance)
    {
        if (target == null) return 0;
        var maxRange = Range(shooter.StatMod(Stats.Strength), RangeRollMax);
        if (distance > maxRange) return 0;
        var agility = Math.Max(1, shooter.Stat(Stats.Agility));
        return (int)Math.Round(100.0 * Math.Max(0, agility - (AccurateRoll - 1)) / agility);
    }
}
