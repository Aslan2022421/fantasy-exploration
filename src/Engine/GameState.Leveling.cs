namespace FantasyExploration.Engine;

// 升了一級：現在幾級、得到什麼（畫面跳視窗用）
public sealed record LevelUpNote(int Level, List<string> Gains);

// 經驗值與升級（照 Qud 的 Experience、Leveler 與 Genotypes.xml 的 progression）
public sealed partial class GameState
{
    public const int QuestXp = 100;
    public const int VillageXp = 250;
    public const int MaxAttribute = 100;

    public static readonly (string Stat, string Name)[] Attributes =
    {
        (Stats.Strength, "力量"), (Stats.Agility, "敏捷"), (Stats.Toughness, "堅韌"),
        (Stats.Intelligence, "智力"), (Stats.Willpower, "意志力"), (Stats.Ego, "自我"),
    };

    // 還沒給玩家看的升級；畫面顯示完就清掉
    public List<LevelUpNote> LevelUps { get; } = new();

    public int Level => Player.Stat(Stats.Level, 1);
    public int Xp => Player.Stat(Stats.XP);
    public int AttributePoints => Player.Stat(Stats.AP);

    // 升到這一級累計要多少經驗
    public static int XpForLevel(int level) => level <= 1 ? 0 : 15 * level * level * level + 100;

    // 打倒這個生物值多少經驗：等級 ÷ 2 × 倍數，倍數看標籤 Role；雜兵變成的英雄只有一半（HeroMaker）
    public static int XpValue(GameObject o) => o.Stat(Stats.Level, 1) * o.Tags.GetValueOrDefault("Role") switch
    {
        "Minion" => 20,
        "Leader" => 100,
        "Hero" => o.Tags.GetValueOrDefault(Heroes.Tag) == "Minion" ? 100 : 200,
        _ => 50,
    } / 2;

    // 打倒生物的經驗：每 5 級一階，冒險者比牠高 1 階剩一半、2 階剩十分之一、3 階以上沒有
    private void AwardKillXp(GameObject dead)
    {
        var xp = XpValue(dead);
        AwardXp((Level / 5 - dead.Stat(Stats.Level, 1) / 5) switch { > 2 => 0, 2 => xp / 10, 1 => xp / 2, _ => xp });
    }

    private void AwardXp(int amount)
    {
        if (amount <= 0 || Player.GetStat(Stats.XP) is not { } xp) return;
        xp.BaseValue += amount;
        AddLine($"你得到 {LogColor.Mark('C', amount.ToString())} 點經驗。");
        while (Xp >= XpForLevel(Level + 1)) LevelUp();
    }

    private void LevelUp()
    {
        var level = ++Player.GetStat(Stats.Level)!.BaseValue;
        var gains = new List<string>();
        var hp = Math.Max(1, rng.Next(1, 5) + Player.StatMod(Stats.Toughness));
        Player.GetStat(Stats.Hitpoints)!.BaseValue += hp;
        gains.Add($"生命 +{hp}");
        if (level % 6 == 3)
        {
            Player.GetStat(Stats.AP)!.BaseValue++;
            gains.Add("屬性點 +1");
        }
        if (level % 6 == 0)
        {
            foreach (var (stat, _) in Attributes) Player.ChangeBase(stat, 1);
            gains.Add("每項屬性 +1");
        }
        AddLine(LogColor.Mark('G', $"你升到 {level} 級了！{string.Join("、", gains)}。"));
        LevelUps.Add(new LevelUpNote(level, gains));
    }

    public bool CanRaise(string stat) => !PlayerDead && AttributePoints > 0 && Player.GetStat(stat) is { BaseValue: < MaxAttribute };

    // 花 1 點屬性點，把一項屬性加 1；不花時間
    public bool RaiseAttribute(string stat)
    {
        if (!CanRaise(stat)) return false;
        Player.GetStat(Stats.AP)!.BaseValue--;
        Player.ChangeBase(stat, 1);
        Log.Add($"你把{Attributes.First(a => a.Stat == stat).Name}提高到 {Player.Stat(stat)}。");
        return true;
    }

    // 第一次走進某個村莊的地表；冒險者在的區一定有看過的格子，所以整區都沒看過就是第一次
    private bool IsNewVillage(Zone next) =>
        next.Z == Zone.SurfaceZ && World.IsVillage(next.WX, next.WY) && !next.Seen.Cast<bool>().Any(seen => seen);
}
