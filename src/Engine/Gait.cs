namespace FantasyExploration.Engine;

// 步態（照 DF「你要怎麼移動？」的六種）：起步與最高的移動速度，以行走＝100 為準（Qud 的寫法），
// 冒險者的移動速度＝MoveSpeed 數值 × 步態 ÷ 100。有最高速度的，朝同一方向連續走會逐步加速。
// 數字由 DF 截圖的速度換算：衝刺 1.3/2.6、奔 1.3/1.7、跑 1.302、行走 0.926、漫步 0.481、躡行 0.324，各除以行走
public sealed record Gait(char Key, string Name, int Start, int Max)
{
    public static readonly Gait[] All =
    {
        new('a', "衝刺", 140, 281),
        new('b', "奔", 140, 184),
        new('c', "跑", 141, 141),
        new('d', "行走", 100, 100),
        new('e', "漫步", 52, 52),
        new('f', "躡行", 35, 35),
    };

    public static Gait Walk => All[3];

    public bool Accelerates => Max > Start;

    // 連續直走幾步後到最高速度（自己定的，DF 的加速曲線本機沒查到）
    public const int StepsToMax = 5;

    public string SpeedText => Accelerates ? $"{Start}→{Max}" : $"{Start}";

    public static Gait? Find(string name) => All.FirstOrDefault(g => g.Name == name);
}
