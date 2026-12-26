namespace FantasyExploration.Engine;

// 市集攤商叫賣（G9）：偶爾喊一聲自己背包裡真的有的東西，冒險者在附近（同一區 12 格內）才聽得到。
// NextTurn 是下次可以喊的回合，-1 是還沒排時間
public sealed class Hawker : Part
{
    public int NextTurn { get; set; } = -1;

    public const int HearRadius = 12;
    public const int MinGap = 120, MaxGap = 360;
}
