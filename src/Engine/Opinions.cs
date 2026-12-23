namespace FantasyExploration.Engine;

// 恩怨的種類（照 Qud 的 XRL.World.AI.Opinion*）
public enum OpinionKind { Attack }

// 一筆恩怨：對誰（物件編號）、哪一種、累加到幾倍、最後一次是第幾回合
public sealed record Opinion(int Target, OpinionKind Kind, double Magnitude, long Turn)
{
    // 負面的過多少回合就消掉：14 天（IOpinion.Duration）
    public const int Duration = 16800;

    // 每一種幾分、最多累加到幾倍、多少回合內只算一次（BaseValue、Limit、Cooldown）
    public static (int Points, double Limit, int Cooldown) Rule(OpinionKind kind) => kind switch
    {
        OpinionKind.Attack => (-75, 5, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public int Points => (int)Math.Round(Rule(Kind).Points * Magnitude);
    public bool Expired(long now) => now - Turn >= Duration;
}
