namespace FantasyExploration.Engine;

// 數值（照 Qud 的 Statistic）：基礎值加上加成與裝備、減去減損，夾在上下限之間。
// 生命（Hitpoints）受傷時加 Penalty，所以 BaseValue 就是生命上限
public sealed class Statistic
{
    public string Name { get; init; } = "";
    public int BaseValue { get; set; }
    public int Bonus { get; set; }
    public int Penalty { get; set; }
    // 身上裝備給的（Body.RefreshGear 算的），不存檔，讀檔後重算
    public int Gear { get; internal set; }
    public int Min { get; set; } = int.MinValue;
    public int Max { get; set; } = int.MaxValue;

    public int Value => Math.Clamp(BaseValue + Bonus + Gear - Penalty, Min, Max);

    // 屬性修正（Qud 的 Stat.GetScoreModifier）：（屬性−16）÷2，往下取整
    public int Modifier => ModifierOf(Value);
    public static int ModifierOf(int value) => (int)Math.Floor((value - 16) * 0.5);

    public Statistic Clone() => new()
    {
        Name = Name, BaseValue = BaseValue, Bonus = Bonus, Gear = Gear, Penalty = Penalty, Min = Min, Max = Max,
    };
}

// 常用數值的名稱（照 Qud 藍圖的 stat 名稱）
public static class Stats
{
    public const string Hitpoints = "Hitpoints";
    public const string Energy = "Energy";
    public const string Speed = "Speed";
    public const string MoveSpeed = "MoveSpeed";
    public const string AV = "AV";
    public const string DV = "DV";
    public const string MA = "MA";

    // 四種抗性：少受百分之幾，-100～100
    public const string HeatResistance = "HeatResistance";
    public const string ColdResistance = "ColdResistance";
    public const string AcidResistance = "AcidResistance";
    public const string ElectricResistance = "ElectricResistance";

    // 等級；累計的經驗、還沒花的屬性點（只有冒險者有）
    public const string Level = "Level";
    public const string XP = "XP";
    public const string AP = "AP";

    // 六項屬性：一般人都是 16
    public const string Strength = "Strength";
    public const string Agility = "Agility";
    public const string Constitution = "Constitution";
    public const string Intelligence = "Intelligence";
    public const string Perception = "Perception";
    public const string Charisma = "Charisma";
}
