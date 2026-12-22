namespace FantasyExploration.Engine;

// 遠程武器（照 Qud 的 MissileWeapon）：裝在右手遠程或左手遠程那一格，射出背包裡 AmmoKind 那一種彈藥。
// UsesTwoSlots 表示佔兩格（照 Qud 弓的 UsesTwoSlots）：裝上時兩格都算有東西，卸下時兩格一起空出來。
// WeaponAccuracy：每一發另外再偏 ±這麼多度；AimStat 的修正讓偏移變小；PenetrationStat 的修正加進穿透（複合弓用力量）
public sealed class MissileWeapon : Part
{
    public string Verb { get; set; } = "射";
    public bool UsesTwoSlots { get; set; }
    public int WeaponAccuracy { get; set; }
    public string AimStat { get; set; } = Stats.Agility;
    public string PenetrationStat { get; set; } = "";
    public string AmmoKind { get; set; } = "Arrow";
    public string AmmoName { get; set; } = "箭";
}

// 專門的投擲物（照 Qud 的 ThrownWeapon）：傷害 Min～Max，穿透上限 Penetration。
// 沒有這個零件的東西一樣可以丟，照 ThrowCombat.Profile：1d2、穿透上限 2、算鈍擊
public sealed class ThrownWeapon : Part
{
    public int MinDamage { get; set; } = 1;
    public int MaxDamage { get; set; } = 2;
    public int Penetration { get; set; } = 1;
}

// 彈藥（照 Qud 的 AmmoArrow 加上它射出去的 Projectile）：射一發少一支（一疊幾支記在 Stacker），射出去就沒了。
// 穿透加值是 BasePenetration，最多到 BasePenetration＋StrengthPenetration；每穿透一次 MinDamage～MaxDamage
public sealed class Ammo : Part
{
    public string Kind { get; set; } = "Arrow";
    public int BasePenetration { get; set; }
    public int StrengthPenetration { get; set; }
    public int MinDamage { get; set; } = 1;
    public int MaxDamage { get; set; } = 2;
}
