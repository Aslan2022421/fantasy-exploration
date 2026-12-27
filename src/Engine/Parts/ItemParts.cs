namespace FantasyExploration.Engine;

// 護甲（照 Qud 的 Armor）：穿在 WornOn 那個部位時，加上護甲值與閃避值（可以是負的），以及六項屬性、四種抗性、
// 移動速度（Body.RefreshGear）、近戰命中（1 點是 5%）、負重上限的百分比
public sealed class Armor : Part
{
    public string WornOn { get; set; } = "Body";
    public int AV { get; set; }
    public int DV { get; set; }
    public int Strength { get; set; }
    public int Agility { get; set; }
    public int Constitution { get; set; }
    public int Intelligence { get; set; }
    public int Perception { get; set; }
    public int Charisma { get; set; }
    // Qud 寫在另一個零件 MoveCostMultiplier，正負相反（−5 是快 5）
    public int MoveSpeed { get; set; }
    public int ToHit { get; set; }
    public int CarryBonus { get; set; }
    public int HeatResist { get; set; }
    public int ColdResist { get; set; }
    public int AcidResist { get; set; }
    public int ElectricResist { get; set; }

    // 改哪些數值、各多少
    internal static readonly (string Stat, string Name, Func<Armor, int> Of)[] StatBonuses =
    {
        (Stats.Strength, "力量", a => a.Strength), (Stats.Agility, "敏捷", a => a.Agility), (Stats.Constitution, "體質", a => a.Constitution),
        (Stats.Intelligence, "智力", a => a.Intelligence), (Stats.Perception, "感知", a => a.Perception), (Stats.Charisma, "魅力", a => a.Charisma),
        (Stats.MoveSpeed, "移動速度", a => a.MoveSpeed), (Stats.HeatResistance, "抗熱", a => a.HeatResist), (Stats.ColdResistance, "抗寒", a => a.ColdResist),
        (Stats.AcidResistance, "抗酸", a => a.AcidResist), (Stats.ElectricResistance, "抗電", a => a.ElectricResist),
    };

    // 有加的才寫：「抗熱 +12」
    public IEnumerable<string> BonusTexts => StatBonuses.Where(b => b.Of(this) != 0).Select(b => $"{b.Name} {b.Of(this):+0;-0}")
        .Concat(ToHit == 0 ? Array.Empty<string>() : new[] { $"近戰命中率 {5 * ToHit:+0;-0}%" })
        .Concat(CarryBonus == 0 ? Array.Empty<string>() : new[] { $"負重上限 {CarryBonus:+0;-0}%" });
}

// 盾（照 Qud 的 Shield）：戴著時只影響閃避值；護甲值在格擋成功的那次攻擊才加上去。
// Blocked：這次行動之後已經擋過一次，要等自己再行動才能再擋
public sealed class Shield : Part
{
    public const int BlockPercent = 25;

    public string WornOn { get; set; } = "Arm";
    public int AV { get; set; }
    public int DV { get; set; }
    public bool Blocked { get; set; }
}

// 背包：帶在身上、沒有裝備的東西。死掉時全部掉在原地
public sealed class Inventory : Part, IHandle<DeathEvent>
{
    public List<GameObject> Objects { get; } = new();

    // 放進來；裡面有完全一樣的就併成一疊。回傳現在的那一疊
    public GameObject Add(GameObject o)
    {
        // 收起來的火把熄掉，先熄才能跟沒點過的比
        o.GetPart<Torch>()?.Set(false);
        if (o.MergeInto(Objects) is { } pile) return pile;
        o.Holder = Parent;
        Objects.Add(o);
        return o;
    }

    public bool HandleEvent(DeathEvent e)
    {
        if (Parent.Zone is not { } zone) return true;
        foreach (var o in Objects) zone.Drop(o, Parent.X, Parent.Y);
        Objects.Clear();
        return true;
    }
}

// 生出來時，照那一區的階級擲一次生成表（「Loot」加階級），東西放進背包
public sealed class RandomItem : Part, IHandle<ObjectCreatedEvent>
{
    public string Table { get; set; } = "Loot";

    public bool HandleEvent(ObjectCreatedEvent e)
    {
        if (Parent.GetPart<Inventory>() is { } bag)
            foreach (var o in Populations.Create(Table, e.Tier, e.Rng)) bag.Add(o);
        return true;
    }
}

// 一疊（照 Qud 的 Stacker）：有這個零件的東西，完全一樣的會合成一疊。家具沒有，所以不堆
public sealed class Stacker : Part
{
    public int Count { get; set; } = 1;
}

// 挖掘工具（照 Qud 的 Drill）：對牆的穿透多 PenetrationBonus（加值與上限都加），每次打穿至少扣牆生命的 1/HitsRequired
public sealed class DiggingTool : Part, IHandle<GetActionsEvent>
{
    public const string DigTo = "DigToSquare";

    public int PenetrationBonus { get; set; } = 20;
    public int HitsRequired { get; set; } = 8;

    // 挖到哪一格由畫面選
    public bool HandleEvent(GetActionsEvent e)
    {
        if (e.Game.DigTool == Parent) e.Add(new ObjectAction(DigTo, 'D', "挖到指定的格子"));
        return true;
    }
}

// 一個值多少（照 Qud 的 Commerce）
public sealed class Commerce : Part
{
    public double Value { get; set; } = 0.01;
}
