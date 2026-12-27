using FantasyExploration.Engine;
using SadConsole;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// 介面文字：用 ui_zh_9x22 字型，英數一格、全形字（中文、全形標點）兩格
internal static class UiText
{
    public const int Solid = 1;
    private static Dictionary<char, int> wide = new();

    public static void Load(string path)
    {
        var chars = File.ReadAllText(path);
        wide = new Dictionary<char, int>(chars.Length);
        for (var i = 0; i < chars.Length; i++) wide[chars[i]] = 256 + 2 * i;
    }

    // 畫一個框（字型裡 3～8 號是 ─│┌┐└┘）
    public static void Box(ISurface s, int x, int y, int w, int h, Color c)
    {
        for (var i = x + 1; i < x + w - 1; i++)
        {
            Put(s, i, y, 3, c);
            Put(s, i, y + h - 1, 3, c);
        }
        for (var j = y + 1; j < y + h - 1; j++)
        {
            Put(s, x, j, 4, c);
            Put(s, x + w - 1, j, 4, c);
        }
        Put(s, x, y, 5, c);
        Put(s, x + w - 1, y, 6, c);
        Put(s, x, y + h - 1, 7, c);
        Put(s, x + w - 1, y + h - 1, 8, c);
    }

    // （壞了）（生鏽）用紅字（R12）：回傳每個字的顏色（普通是 LogColor.Default，後綴是 R）；沒有後綴是 null
    private static readonly string[] BadSuffixes = { "（壞了）", "（生鏽）" };
    private static readonly Color BadColor = Palette.OfQud('R');

    public static string? BadSuffix(string text)
    {
        if (!BadSuffixes.Any(text.Contains)) return null;
        var colors = new string(LogColor.Default, text.Length).ToCharArray();
        foreach (var suffix in BadSuffixes)
            for (var at = text.IndexOf(suffix, StringComparison.Ordinal); at >= 0; at = text.IndexOf(suffix, at + suffix.Length, StringComparison.Ordinal))
                for (var i = at; i < at + suffix.Length; i++) colors[i] = 'R';
        return new string(colors);
    }

    // 畫名字，後綴用紅字；回傳寫了幾格
    public static int PrintName(ISurface s, int x, int y, string name, Color fg, int maxWidth = int.MaxValue)
    {
        if (!BadSuffixes.Any(name.Contains)) return Print(s, x, y, name, fg, maxWidth);
        var used = 0;
        var start = 0;
        foreach (var suffix in BadSuffixes.OrderBy(s => name.IndexOf(s, StringComparison.Ordinal)))
        {
            for (var at = name.IndexOf(suffix, start, StringComparison.Ordinal); at >= 0; at = name.IndexOf(suffix, start, StringComparison.Ordinal))
            {
                if (at > start) used += Print(s, x + used, y, name[start..at], fg, maxWidth - used);
                used += Print(s, x + used, y, suffix, BadColor, maxWidth - used);
                start = at + suffix.Length;
            }
        }
        if (start < name.Length) used += Print(s, x + used, y, name[start..], fg, maxWidth - used);
        return used;
    }

    // 只留畫得出來的字（打字用）
    public static string Printable(string s) => string.Concat(s.Where(c => c is >= ' ' and <= '~' || wide.ContainsKey(c)));

    public static int Width(string s) => s.Sum(c => wide.ContainsKey(c) ? 2 : 1);

    // 不能放在一行開頭的標點：會跑到行首時，連前一個字一起換到下一行
    private const string NotFirst = "。，、；：！？）」』】%])";

    // 照格數換行（中文兩格、英數一格）；續行前面空 indent 格
    public static List<string> Wrap(string s, int width, int indent = 0)
    {
        var lines = new List<string>();
        var cur = "";
        var used = 0;
        foreach (var c in s)
        {
            var w = wide.ContainsKey(c) ? 2 : 1;
            if (used + w > width)
            {
                var keep = cur.Length;
                while (NotFirst.Contains(keep < cur.Length ? cur[keep] : c) && keep > indent + 2 && cur.Length - keep < 4) keep--;
                var carried = cur[keep..];
                lines.Add(cur[..keep]);
                cur = new string(' ', indent) + carried;
                used = indent + Width(carried);
            }
            cur += c;
            used += w;
        }
        lines.Add(cur);
        return lines;
    }

    // 一行訊息換行，每個字帶著自己的顏色（colors 跟 text 一樣長）；開頭加「:: 」，續行縮排對齊
    public static List<(string Text, string Colors)> WrapLog(string text, string colors, int width)
    {
        const string bullet = ":: ";
        var all = LogColor.Default.ToString().PadLeft(bullet.Length, LogColor.Default) + colors;
        var (lines, used) = (new List<(string, string)>(), 0);
        foreach (var line in Wrap(bullet + text, width, bullet.Length))
        {
            var indent = lines.Count == 0 ? 0 : bullet.Length;
            var take = line.Length - indent;
            lines.Add((line, new string(LogColor.Default, indent) + all.Substring(used, take)));
            used += take;
        }
        return lines;
    }

    // 換行，每個字帶著自己的顏色
    public static IEnumerable<(string Text, string Colors)> WrapColored(string text, string colors, int width)
    {
        var used = 0;
        foreach (var line in Wrap(text, width))
        {
            yield return (line, colors.Substring(used, line.Length));
            used += line.Length;
        }
    }

    // 每個字各自的顏色；plain 是沒標顏色的字用什麼（不給就是訊息的灰）
    public static void PrintColored(ISurface surface, int x, int y, string s, string colors, Color? plain = null)
    {
        for (var i = 0; i < s.Length; i++) x += Print(surface, x, y, s[i].ToString(), colors[i] == LogColor.Default && plain is { } p ? p : Palette.OfQud(colors[i]));
    }

    // 一整列鋪底色（標題列、長條用）
    public static void FillRow(ISurface s, int y, int x0, int x1, Color bg)
    {
        for (var x = x0; x < x1; x++) s.SetBackground(x, y, bg);
    }

    // 從 (x, y) 寫起，超過 maxWidth 格就截掉；回傳寫了幾格
    public static int Print(ISurface surface, int x, int y, string s, Color fg, int maxWidth = int.MaxValue)
    {
        var used = 0;
        foreach (var c in s)
        {
            if (wide.TryGetValue(c, out var g))
            {
                if (used + 2 > maxWidth) break;
                Put(surface, x + used, y, g, fg);
                Put(surface, x + used + 1, y, g + 1, fg);
                used += 2;
            }
            else
            {
                if (used + 1 > maxWidth) break;
                Put(surface, x + used, y, c is >= ' ' and <= '~' ? c : '?', fg);
                used += 1;
            }
        }
        return used;
    }

    // 一格橫線（分隔用）
    public static void HLine(ISurface s, int x, int y, Color c) => Put(s, x, y, 3, c);

    // 一格直線（分隔用）
    public static void VLine(ISurface s, int x, int y, Color c) => Put(s, x, y, 4, c);

    // 只換字與前景色，底色留著（視窗自己鋪的黑底才不會被蓋成透明）
    private static void Put(ISurface s, int x, int y, int glyph, Color fg)
    {
        s.SetGlyph(x, y, glyph);
        s.SetForeground(x, y, fg);
    }
}
