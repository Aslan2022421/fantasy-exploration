namespace FantasyExploration.Engine;

// 武器的種類（照 Qud 的 MeleeWeapon.Skill；矛是它的 DLC）。None 是沒寫：拿在手上的東西當棍算，生物天生的爪牙不算哪一種
public enum WeaponKind { None, Cudgel, ShortBlade, LongBlade, Axe, Spear }

// 各種類暴擊時的效果（照 Qud 的 Skill.LongBlades、ShortBlades、Axe、Cudgel 的 GetWeaponCriticalModifier 與 WeaponMadeCriticalHit）：
// 不用學技能，誰拿都有。長刃的在判定穿透時就加（MeleeCombat.Resolve），其他的要穿透護甲、對方還活著才有。矛沒有
public static class WeaponKinds
{
    // 長刃暴擊時穿透的加值與上限多多少，加在原本暴擊的 +1 之外
    public const int LongBladeCriticalPenetration = 2;
    public const int CleaveTurns = 300;

    public static WeaponKind Of(GameObject weapon) =>
        weapon.GetPart<MeleeWeapon>() is { Kind: not WeaponKind.None } w ? w.Kind
        : !weapon.IsCreature && weapon.GetPart<Physics>()?.Takeable == true ? WeaponKind.Cudgel : WeaponKind.None;

    // 查看時寫的種類與暴擊效果；沒有種類是空的
    public static string Text(WeaponKind kind) => kind switch
    {
        WeaponKind.Cudgel => "棍（暴擊時暈眩）",
        WeaponKind.ShortBlade => "短刃（暴擊時流血）",
        WeaponKind.LongBlade => $"長刃（暴擊時穿透 +{LongBladeCriticalPenetration}）",
        WeaponKind.Axe => "斧（暴擊時破甲）",
        WeaponKind.Spear => "矛",
        _ => "",
    };

    public static void CriticalHit(GameObject attacker, GameObject target, GameObject weapon, Random rng)
    {
        switch (Of(weapon))
        {
            case WeaponKind.ShortBlade:
                target.ApplyEffect(new BleedingEffect { DamageDice = "1d2-1", SaveTarget = 20 + attacker.StatMod(Stats.Agility), Stacks = false, Owner = attacker });
                break;
            case WeaponKind.Cudgel:
                target.ApplyEffect(new DazedEffect { Duration = rng.Next(1, 5), DontStunIfPlayer = true });
                break;
            // 劈開護甲：身上連同每件護甲已經破了 1 點就不再加（PerformCleave 的 MaxAVPenalty 1）
            case WeaponKind.Axe:
                var broken = (target.GetEffect<ShatterArmorEffect>()?.Penalty ?? 0)
                    + (target.GetPart<Body>()?.Equipped.Values.Distinct().Sum(o => o.GetEffect<ShatteredArmorEffect>()?.Amount ?? 0) ?? 0);
                if (broken < 1) target.ApplyEffect(new ShatterArmorEffect { Penalty = 1, Duration = CleaveTurns });
                break;
        }
    }
}
