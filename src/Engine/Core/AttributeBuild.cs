namespace FantasyExploration.Engine;

// 開局配點（規則照 Qud 的純種人）：六項從 12 起、共 38 點、每項最高 24；目前值 17 以下加 1 花 1 點，18 以上花 2 點；
// 可以退，最低退到 12。種族、職業的加成以後另外疊
public sealed class AttributeBuild
{
    public const int Base = 12, Max = 24, Points = 38;

    // 近戰、弓箭都能用的預設配點（自訂），剛好用完 38 點
    private static readonly Dictionary<string, int> General = new()
    {
        [Stats.Strength] = 18, [Stats.Agility] = 20, [Stats.Constitution] = 20,
        [Stats.Intelligence] = 16, [Stats.Perception] = 18, [Stats.Charisma] = 14,
    };

    private readonly Dictionary<string, int> values = new(General);

    public int this[string stat] => values[stat];
    public int Left => Points - values.Values.Sum(CostOf);

    // 從 value 再加 1 要幾點
    public static int NextCost(int value) => value < 18 ? 1 : 2;
    private static int CostOf(int value) => Enumerable.Range(Base, value - Base).Sum(NextCost);

    public bool CanAdd(string stat) => values[stat] < Max && NextCost(values[stat]) <= Left;
    public bool CanTake(string stat) => values[stat] > Base;

    public void Add(string stat)
    {
        if (CanAdd(stat)) values[stat]++;
    }

    public void Take(string stat)
    {
        if (CanTake(stat)) values[stat]--;
    }

    // 回到六項底值，點數都沒用
    public void Reset()
    {
        foreach (var stat in values.Keys.ToList()) values[stat] = Base;
    }

    // 隨機配：每次隨機挑一項加得起的加 1，加到都加不起為止
    public void Randomize(Random rng)
    {
        Reset();
        while (values.Keys.Where(CanAdd).ToList() is { Count: > 0 } open) Add(open[rng.Next(open.Count)]);
    }
}

public sealed partial class GameState
{
    // 把配好的屬性套到剛開局的冒險者身上，開局生命跟著體質（GameObject.ChangeBase）
    public void Begin(AttributeBuild build)
    {
        foreach (var (stat, _) in Attributes) Player.ChangeBase(stat, build[stat] - Player.GetStat(stat)!.BaseValue);
        SyncLowHpState();
    }
}
