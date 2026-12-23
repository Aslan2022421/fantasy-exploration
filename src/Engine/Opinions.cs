namespace FantasyExploration.Engine;

// 恩怨的種類（照 Qud 的 XRL.World.AI.Opinion*）
public enum OpinionKind
{
    Attack,         // 打牠
    AttackAlly,     // 打牠的同伴
    KilledAlly,     // 殺牠的同伴
    Trespass,       // 動、打壞那一派的東西
    Theft,          // 偷竊，倍數照東西的價值
    FriendlyFire,   // 意外打到
}

// 一筆恩怨：對誰（物件編號）、哪一種、累加到幾倍、最後一次是第幾回合
public sealed record Opinion(int Target, OpinionKind Kind, double Magnitude, long Turn)
{
    // 負面的過多少回合就消掉：14 天（IOpinion.Duration）
    public const int Duration = 16800;

    // 每一種幾分、最多累加到幾倍、多少回合內只算一次（BaseValue、Limit、Cooldown）
    public static (int Points, double Limit, int Cooldown) Rule(OpinionKind kind) => kind switch
    {
        OpinionKind.Attack => (-75, 5, 0),
        OpinionKind.AttackAlly => (-75, 5, 0),
        OpinionKind.KilledAlly => (-200, 5, 0),
        OpinionKind.Trespass => (-25, 1, 1200),
        OpinionKind.Theft => (-20, 10, 0),
        OpinionKind.FriendlyFire => (-5, 1, 1200),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public int Points => (int)Math.Round(Rule(Kind).Points * Magnitude);
    public bool Expired(long now) => now - Turn >= Duration;
}
