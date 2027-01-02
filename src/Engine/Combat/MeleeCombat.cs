namespace FantasyExploration.Engine;

// 一次近戰攻擊的結果；Blocked 是盾擋住時加上的護甲值（沒擋是 0），BlockedByShield 是有沒有被盾擋下，兩個百分比給訊息用
public readonly record struct MeleeResult(
    bool Hit, bool Critical, int Blocked, int Penetrations, int Damage, int HitPercent, int PenetrationPercent, bool BlockedByShield = false);

// 近戰判定：數值與算式照 Qud（Combat.MeleeAttackWithWeaponInternal、Stat.RollDamagePenetrations），
// 但不擲骰子，先把 Qud 的擲骰換算成機率，再照機率判定，所以畫面上寫的百分比就是實際的機率
public static class MeleeCombat
{
    // 暴擊率（Qud 的 d20 擲出 20）：必中，穿透加值 +1，冒險者至少穿透 1 次
    public const int CriticalPercent = 5;

    // 武器的 CritBonus 每 1 點多 5%（Qud 的 GetCriticalThresholdEvent，門檻少 1）
    public static int CriticalPercentOf(int critBonus) => CriticalPercent + 5 * critBonus;

    // 主手以外每隻手再打一次的機率（Qud 的 BASE_SECONDARY_ATTACK_CHANCE）
    public const int OffhandPercent = 15;

    // 命中率：Qud 是 1d20＋敏捷修正＋武器加值 大於閃避值，擲出 20 必中
    public static int HitPercent(int toHit, int dodgeValue) => 5 * Math.Clamp(20 - dodgeValue + toHit, 1, 20);

    // 一次穿透判定的機率：Qud 是 1d10−2，擲到最大的 8 就記 8 再擲一次累加，總和＋加值 大於護甲值算中
    public static double SingleChance(int bonus, int armorValue)
    {
        var need = armorValue - bonus;
        double chance = 0, weight = 1;
        for (var total = 0; weight > 1e-12; total += 8, weight /= 10)
            chance += weight * Math.Clamp(8 - (need - total + 1), 0, 9) / 10;
        return Math.Min(1, chance);
    }

    // 至少穿透 1 次的百分比：第一組的三次判定中一次以上
    public static int PenetrationPercent(int bonus, int maxBonus, int armorValue)
    {
        var chance = 1 - Math.Pow(1 - SingleChance(Math.Min(bonus, maxBonus), armorValue), 3);
        return chance >= 1 ? 100 : Math.Min(99, (int)Math.Round(chance * 100));
    }

    // 穿透次數：一組判定三次，中一次以上算穿透 1 次；三次全中就加值 −2 再判定一組
    public static int RollPenetrations(int bonus, int maxBonus, int armorValue, Random rng)
    {
        for (var penetrations = 0; ; bonus -= 2)
        {
            var chance = SingleChance(Math.Min(bonus, maxBonus), armorValue);
            var successes = 0;
            for (var i = 0; i < 3; i++)
                if (rng.NextDouble() < chance) successes++;
            if (successes > 0) penetrations++;
            if (successes < 3) return penetrations;
        }
    }

    // 判定一次攻擊，只算結果，不扣生命；打中時對方的盾有機會擋，擋過會記在盾上
    public static MeleeResult Resolve(GameObject attacker, GameObject target, MeleeWeapon weapon, Random rng)
    {
        // 挖掘工具打牆（Drill 的 GetWeaponHitDice、WeaponDealDamage）
        var drill = target.HasTag("Wall") ? weapon.Parent?.GetPart<DiggingTool>() : null;
        var swarm = attacker.GetPart<Swarmer>()?.BonusAgainst(target) ?? 0;
        var hitPercent = HitPercent(attacker.StatMod(Stats.Agility) + weapon.HitBonus + attacker.ToHitFromEffects + (attacker.GetPart<Body>()?.ToHitBonus ?? 0) + swarm, target.DodgeValue);
        // 暴擊必中，所以命中率不會比暴擊率低
        hitPercent = Math.Max(hitPercent, CriticalPercentOf(weapon.CritBonus));
        var roll = rng.Next(100);
        var critical = roll < CriticalPercentOf(weapon.CritBonus);
        // 長刃的暴擊穿透更多
        var extra = (critical ? 1 + (weapon.Kind == WeaponKind.LongBlade ? WeaponKinds.LongBladeCriticalPenetration : 0) : 0) + target.PenetrationTaken + swarm;
        var bonus = weapon.StatModOf(attacker) + weapon.PenBonus + extra + (drill?.PenetrationBonus ?? 0);
        var maxBonus = weapon.MaxStrengthBonus + weapon.PenBonus + extra + (drill?.PenetrationBonus ?? 0);
        if (roll >= hitPercent) return new MeleeResult(false, false, 0, 0, 0, hitPercent, 0);

        var blocked = 0;
        var blockedByShield = false;
        if (target.GetPart<Body>()?.ReadyShield is { } shield && rng.Next(100) < Shield.BlockPercent)
        {
            shield.Blocked = true;
            blocked = shield.AV;
            blockedByShield = true;
        }
        var armor = target.ArmorValue + blocked;
        var penPercent = PenetrationPercent(bonus, maxBonus, armor);
        var penetrations = RollPenetrations(bonus, maxBonus, armor, rng);
        if (critical && attacker.HasTag("Player")) penetrations = Math.Max(1, penetrations);
        if (weapon.MaxPenetrations > 0) penetrations = Math.Min(penetrations, weapon.MaxPenetrations);
        var damage = 0;
        for (var i = 0; i < penetrations; i++) damage += weapon.RollDamage(rng);
        if (drill != null && penetrations > 0) damage = Math.Max(damage, ((target.GetStat(Stats.Hitpoints)?.BaseValue ?? 0) + drill.HitsRequired - 1) / drill.HitsRequired);
        return new MeleeResult(true, critical, blocked, penetrations, damage, hitPercent, penPercent, blockedByShield);
    }
}
