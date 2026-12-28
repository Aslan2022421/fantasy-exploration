namespace FantasyExploration.Engine;

// 抵抗判定（照 Qud 的 Stat.RollSave、MakeSave）：1d20＋自己的屬性修正，要大於等於
// 基本難度＋攻擊者的屬性修正（沒寫 attackerStat 就用同一項）；擲出 20 一定過、擲出 1 一定不過。
// 種類（vs，例如 "Poison"）給零件判斷要不要加減
public static class SavingThrow
{
    public static bool Make(GameObject defender, string stat, int difficulty, Random rng,
        GameObject? attacker = null, string? attackerStat = null, string vs = "")
    {
        var e = SavingThrowEvent.FromPool();
        e.Defender = defender;
        e.Attacker = attacker;
        e.Stat = stat;
        e.Vs = vs;
        var natural = rng.Next(1, 21);
        e.Roll = natural + defender.StatMod(stat);
        e.Difficulty = difficulty + (attacker?.StatMod(attackerStat ?? stat) ?? 0);
        attacker?.FireEvent(e);
        defender.FireEvent(e);
        var made = natural == 20 || (natural != 1 && e.Roll >= e.Difficulty);
        e.Return();
        return made;
    }
}

// 抵抗判定算出結果之前：先送攻擊者、再送抵抗的人，零件可以改 Roll 與 Difficulty
public sealed class SavingThrowEvent : MinEvent<SavingThrowEvent>
{
    public GameObject Defender { get; set; } = null!;
    public GameObject? Attacker { get; set; }
    public string Stat { get; set; } = "";
    public string Vs { get; set; } = "";
    public int Roll { get; set; }
    public int Difficulty { get; set; }

    public override void Reset()
    {
        Defender = null!;
        Attacker = null;
        Stat = Vs = "";
        Roll = Difficulty = 0;
    }
}
