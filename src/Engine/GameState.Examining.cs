namespace FantasyExploration.Engine;

// 檢查不認得的東西（照 Qud 的 Examiner）：智力擲一次，看得懂、沒進展、或失手弄壞；藥水失手有一半會喝到自己
public sealed partial class GameState
{
    // 失手時藥水不走弄壞、改成喝到自己的機率（%）
    public const int SipPercent = 50;

    // 檢查的結果（照 Qud 的 Stat.RollResult）：評分夾在 -5～35，n 是 1～100，由上往下第一個符合的。0 以下是失手
    public static int ExamineResult(int rating, int n)
    {
        double r = Math.Clamp(rating, -5, 35);
        if (n == 1) return -1;
        if (n >= 100 - 0.26 * r) return 10;
        if (n >= 99 - 0.27 * r) return 9;
        if (n >= 89 - r) return 8;
        if (n >= 86 - 1.31 * r) return 7;
        if (n >= 78 - 1.74 * r) return 6;
        if (n >= 74 - 1.92 * r) return 5;
        if (n >= 67 - 3.1 * r) return 4;
        if (n >= 55 - 1.5 * r) return 3;
        if (n >= 44 - 1.4 * r) return 2;
        return n >= 15 - 0.5 * r ? 1 : 0;
    }

    // 檢查一次，回傳花多少能量：結果是什麼都花一個動作，已經壞掉的看不了、不花時間
    internal int Examine(GameObject o)
    {
        if (o.IsBroken)
        {
            Log.Add("它壞了……");
            return 0;
        }
        var rating = Player.Stat(Stats.Intelligence) - (o.GetPart<Examiner>()?.Difficulty ?? 0) - Confusion;
        SettleExamine(o, ExamineResult(rating, rng.Next(1, 101)), rng.Next(100) < SipPercent);
        return ActionManager.ActionCost;
    }

    private int Confusion => Player.GetEffect<ConfusedEffect>()?.Level ?? 0;

    // 擲出 result 之後怎麼樣；sips 是藥水失手時會不會喝到自己
    public void SettleExamine(GameObject o, int result, bool sips)
    {
        if (o.GetPart<Examiner>() is not { } examiner) return;
        var before = o.PlainName;
        var level = Math.Min(result, examiner.Complexity);
        if (result <= 0 && o.BlueprintTag("CantBreakOnExamine") == null) Mishandle(o, sips);
        // 混亂時看什麼都像弄壞了，其實沒事，也沒看懂
        else if (Confusion > 0) Log.Add($"你以為把{before}弄壞了……");
        else if (level > UnderstandingOf(o.Blueprint))
        {
            Understand(o.Blueprint, level);
            Log.Add(!examiner.Understood ? $"你對{before}有了一點頭緒。" : before == o.PlainName ? $"你現在了解{before}了。" : $"你認出{before}是{o.PlainName}。");
        }
        else Log.Add($"{before}讓你摸不著頭緒。");
    }

    // 失手：藥水可能喝到自己；會壞的東西壞掉一個（別人的就惹到人）；不會壞的只是看不出來
    private void Mishandle(GameObject o, bool sips)
    {
        var name = o.PlainName;
        if (sips && o.HasPart<Tonic>())
        {
            Log.Add($"你不小心喝到了{name}。");
            UsePotion(o, Player, Player);
            return;
        }
        if (o.IsCreature || o.TakesNoDamage || o.GetStat(Stats.Hitpoints) == null)
        {
            Log.Add($"{name}讓你摸不著頭緒。");
            return;
        }
        Trespass(o);
        var one = o.Split(1);
        one.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite });
        Log.Add($"你把{name}弄壞了……");
        if (one == o) ItemBroke(o);
        else if (o.GroundSpot() is { } at && o.Zone != null) at.zone.Drop(one, at.x, at.y);
        else Bag.Add(one);
    }
}
