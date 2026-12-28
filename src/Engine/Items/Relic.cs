namespace FantasyExploration.Engine;

// 遺物（照 Qud 的 RelicGenerator）：哪座遺跡出的、有什麼來歷、穿戴時加多少屬性與抗性、專門對付哪一種怪。怎麼做出來在 Relics
public sealed class Relic : Part
{
    public string Ruin { get; set; } = "";
    public string Story { get; set; } = "";

    public int Strength { get; set; }
    public int Agility { get; set; }
    public int Constitution { get; set; }
    public int Intelligence { get; set; }
    public int Perception { get; set; }
    public int Charisma { get; set; }
    public int HeatResist { get; set; }
    public int ColdResist { get; set; }
    public int AcidResist { get; set; }
    public int ElectricResist { get; set; }

    // 那項普通加成改的是武器、護甲、盾自己的數字時寫在這裡，例如「命中率 +10%」；加在屬性與抗性上的不用寫
    public string Extra { get; set; } = "";

    // 專門對付哪一種（藍圖名），打中時直接砍下頭的機率（%）
    public string Prey { get; set; } = "";
    public int SlayPercent { get; set; }

    public static readonly (string Stat, string Name, Func<Relic, int> Of)[] StatBonuses =
    {
        (Stats.Strength, "力量", r => r.Strength), (Stats.Agility, "敏捷", r => r.Agility), (Stats.Constitution, "體質", r => r.Constitution),
        (Stats.Intelligence, "智力", r => r.Intelligence), (Stats.Perception, "感知", r => r.Perception), (Stats.Charisma, "魅力", r => r.Charisma),
        (Stats.HeatResistance, "抗熱", r => r.HeatResist), (Stats.ColdResistance, "抗寒", r => r.ColdResist),
        (Stats.AcidResistance, "抗酸", r => r.AcidResist), (Stats.ElectricResistance, "抗電", r => r.ElectricResist),
    };

    // 查看時一項一行
    public IEnumerable<string> Lines
    {
        get
        {
            if (Extra != "") yield return Extra;
            foreach (var (_, name, of) in StatBonuses)
                if (of(this) != 0) yield return $"{name} {of(this):+0;-0}";
            if (Prey != "") yield return $"打中{GameObjectFactory.NameOf(Prey)}時，{SlayPercent}% 機率砍下頭";
        }
    }
}

// 穿戴的東西加在屬性、抗性與移動速度上的：護甲本身的，加上遺物的
public static class GearStats
{
    public static readonly (string Stat, string Name)[] All = Relic.StatBonuses.Select(b => (b.Stat, b.Name)).Append((Stats.MoveSpeed, "移動速度")).ToArray();

    public static int Of(GameObject o, string stat) =>
        (o.GetPart<Armor>() is { } a ? Armor.StatBonuses.Where(b => b.Stat == stat).Sum(b => b.Of(a)) : 0)
        + (o.GetPart<Relic>() is { } r ? Relic.StatBonuses.Where(b => b.Stat == stat).Sum(b => b.Of(r)) : 0);
}
