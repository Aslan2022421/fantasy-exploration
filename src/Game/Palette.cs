using FantasyExploration.Engine;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// DF 的 16 色：數值照本機 DF（Steam 53.x）的 data/init/colors.txt，順序照 DF 的色號
internal static class Palette
{
    private static readonly Color[] Colors =
    {
        new(0, 0, 0), new(32, 125, 241), new(162, 220, 52), new(113, 187, 176),
        new(255, 17, 58), new(167, 60, 213), new(215, 155, 45), new(192, 192, 192),
        new(160, 160, 160), new(140, 102, 255), new(19, 253, 101), new(18, 254, 207),
        new(255, 113, 17), new(232, 17, 255), new(255, 225, 17), new(255, 255, 255),
    };

    // 去過但現在看不到的地形用的暗色（DF 沒有記憶地圖，這是自己定的）
    public static readonly Color Remembered = new(70, 70, 70);

    // 訊息的顏色：Qud 的色碼（見 LogColor）
    public static Color OfQud(char code) => code switch
    {
        'g' => new(0, 148, 3),
        'G' => new(0, 196, 32),
        'r' => new(166, 74, 46),
        'R' => new(215, 66, 0),
        'w' => new(152, 135, 95),
        'W' => new(207, 192, 65),
        'C' => new(119, 191, 207),
        'M' => new(218, 91, 214),
        _ => new(177, 201, 195),
    };

    public static Color Of(DfColor c) => Colors[(int)c];
}
