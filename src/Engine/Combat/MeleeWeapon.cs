namespace FantasyExploration.Engine;

// 近戰武器（生物天生的爪牙也用這個，照 Qud 的 MeleeWeapon）：命中加值、穿透加值、力量修正最多算到多少、
// 每穿透一次的傷害範圍；兩顆骰以上的（戰鎚的 2d3）寫在 Damage，MinDamage、MaxDamage 跟著它走。
// 天生武器的力量上限是 1000，等於不限。判定見 MeleeCombat
public sealed class MeleeWeapon : Part
{
    // 不是武器的東西拿來打（Qud 的 PhysicalObject）：1d2、不吃力量加成，當棍算
    public static readonly MeleeWeapon Improvised = new() { Verb = "敲", MaxStrengthBonus = 0 };

    public string Verb { get; set; } = "打";
    // 種類（WeaponKinds）；直接問 WeaponKinds.Of，沒寫的它會補
    public WeaponKind Kind { get; set; }
    // 穿透用哪一項屬性；用逗號寫好幾項就取修正最高的。IgnoreStrength 是都不吃（Qud 的 Stat、WeaponIgnoreStrength）
    public string Stat { get; set; } = Stats.Strength;
    public bool IgnoreStrength { get; set; }

    // who 用它時的屬性修正，還沒跟上限比
    public int StatModOf(GameObject who) => IgnoreStrength ? 0
        : Stat.Split(',').Where(s => who.GetStat(s) != null).Select(s => (int?)who.StatMod(s)).Max() ?? 0;

    public int HitBonus { get; set; }
    public int PenBonus { get; set; }
    // 暴擊率多幾個 5%
    public int CritBonus { get; set; }
    public int MaxStrengthBonus { get; set; } = 1000;
    // 一下最多穿透幾次（Qud 的 MaxPenetration）；0 是不限
    public int MaxPenetrations { get; set; }
    // 要兩隻手拿（照 Qud 的 UsesTwoSlots，長矛）
    public bool UsesTwoSlots { get; set; }
    public int MinDamage { get; set; } = 1;
    public int MaxDamage { get; set; } = 2;

    private string damage = "";
    public string Damage
    {
        get => damage;
        set
        {
            damage = value;
            if (value != "") (MinDamage, MaxDamage) = Dice.Range(value);
        }
    }

    // 穿透一次的傷害
    public int RollDamage(Random rng) => damage != "" ? Dice.Roll(damage, rng) : rng.Next(MinDamage, MaxDamage + 1);
}
