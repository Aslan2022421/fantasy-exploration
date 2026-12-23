namespace FantasyExploration.Engine;

// 訊息的語氣（V6）：畫面照這個上色。Good 是對冒險者有利（打中、打倒、經驗、回復），FoeFailed 是敵人沒打中他或沒穿透，
// Bad 是他受傷、中負面效果，Missed 是他沒打中或沒穿透
public enum LogTone { Normal, Good, FoeFailed, Bad, Missed }

// 受傷時飄在身上的數字：在哪一格、多少、是不是冒險者受傷
public readonly record struct HurtMark(int X, int Y, int Amount, bool OnPlayer);

public sealed partial class GameState
{
    // 每一行的語氣，跟 Log 同一個順序；比 Log 短的時候，後面沒記到的都是 Normal
    private readonly List<LogTone> tones = new();

    // 這個動作裡誰受了傷；畫面拿走就清掉
    public List<HurtMark> Hurts { get; } = new();

    public LogTone ToneOf(int line) => line < tones.Count ? tones[line] : LogTone.Normal;

    // 寫一行有語氣的訊息；沒有語氣的照舊用 Log.Add
    public void AddLine(string line, LogTone tone)
    {
        if (tone != LogTone.Normal)
        {
            if (tones.Count > Log.Count) tones.RemoveRange(Log.Count, tones.Count - Log.Count);
            while (tones.Count < Log.Count) tones.Add(LogTone.Normal);
            tones.Add(tone);
        }
        Log.Add(line);
    }

    // 讀檔：放回每一行的語氣
    internal void RestoreTones(IEnumerable<LogTone> saved)
    {
        tones.Clear();
        tones.AddRange(saved);
    }

    // 打一下的語氣：看是誰打、打在誰身上、有沒有造成傷害（穿透了但傷害是 0 也算沒有）。跟冒險者無關的是 Normal
    private LogTone BlowTone(GameObject attacker, GameObject target, bool hurt) =>
        target == Player ? hurt ? LogTone.Bad : LogTone.FoeFailed
        : attacker == Player ? hurt ? LogTone.Good : LogTone.Missed
        : LogTone.Normal;
}
