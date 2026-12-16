using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 藍圖寫的是畫面上的字（Unicode，例如 ♣ ↑），地圖字型照 CP437 字碼排；對照表從 assets/glyphs/cp437/cp437.txt 讀
// （每個字的標題行是「字 CP437 字碼」）。英數照 ASCII，對照表沒有的字畫成 ?
internal static class Cp437
{
    private static readonly Dictionary<char, int> Codes = new();

    public static void Load(string path)
    {
        foreach (var line in File.ReadLines(path))
        {
            if (line.StartsWith("//")) continue;
            var i = line.IndexOf(" CP437 ", StringComparison.Ordinal);
            if (i == 1) Codes[line[0]] = Convert.ToInt32(line[(i + 7)..].Trim(), 16);
        }
    }

    public static int Of(string renderString)
    {
        if (renderString.Length == 0) return ' ';
        var c = renderString[0];
        return Codes.TryGetValue(c, out var code) ? code : c < 128 ? c : '?';
    }

    public static int Of(Render r) => Of(r.RenderString);

    // 生命：目前／上限（上限是 Hitpoints 的基礎值）
    public static (int Current, int Max) Hp(GameObject o) =>
        o.GetStat(Stats.Hitpoints) is { } hp ? (Math.Max(0, hp.Value), hp.BaseValue) : (0, 0);
}
