using FantasyExploration.Engine;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// Qud 的 16 色（R8）：數值照 Qud 的 Display.txt，順序照 DfColor 的色號。
// DarkGray 在介面變暗的字用 K（21, 83, 82）；地圖上的東西與圖示改用 OfMap，當作 Qud 的 y。
// 色號：Blue b、LightBlue B、Green g、LightGreen G、Cyan c、LightCyan C、Red r、LightRed R、
// Magenta m、LightMagenta M、Brown w、Yellow W、LightGray y、White Y、DarkGray K
internal static class Palette
{
    private static readonly Color[] Colors =
    {
        new(0, 0, 0), new(0, 72, 189), new(0, 148, 3), new(64, 164, 185),
        new(166, 74, 46), new(177, 84, 207), new(152, 135, 95), new(177, 201, 195),
        new(21, 83, 82), new(0, 150, 255), new(0, 196, 32), new(119, 191, 207),
        new(215, 66, 0), new(218, 91, 214), new(207, 192, 65), new(255, 255, 255),
    };

    // 去過但現在看不到的格子：原本的字色與底色都調暗，認得出是什麼，又分得出現在看不到
    public static Color RememberedText(Color c) => Darker(c, 0.6);
    public static Color RememberedGround(Color c) => Darker(c, 0.5);

    private static Color Darker(Color c, double by) => new((int)(c.R * by), (int)(c.G * by), (int)(c.B * by));

    // Qud 的色碼（訊息、飄字與色盤共用）
    public static Color OfQud(char code) => code switch
    {
        'b' => new(0, 72, 189),
        'B' => new(0, 150, 255),
        'g' => new(0, 148, 3),
        'G' => new(0, 196, 32),
        'c' => new(64, 164, 185),
        'C' => new(119, 191, 207),
        'r' => new(166, 74, 46),
        'R' => new(215, 66, 0),
        'm' => new(177, 84, 207),
        'M' => new(218, 91, 214),
        'w' => new(152, 135, 95),
        'W' => new(207, 192, 65),
        'K' => new(21, 83, 82),
        _ => new(177, 201, 195),
    };

    // 介面用：DarkGray 是變暗的字（K）
    public static Color Of(DfColor c) => Colors[(int)c];

    // 變暗的字：亮著的那一列底色是藍的，K 會看不見，改用灰（y），還是比沒變暗的白字暗
    public static Color Dimmed(bool selected) => selected ? OfQud('y') : Of(DfColor.DarkGray);

    // 地圖上的東西與各視窗的圖示用：DarkGray 當 Qud 的 y，不然鐵器、石塊在暗的底色上看不見
    public static Color OfMap(DfColor c) => c == DfColor.DarkGray ? OfQud('y') : Colors[(int)c];
}
