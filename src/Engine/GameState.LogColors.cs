using System.Text;

namespace FantasyExploration.Engine;

// 訊息的顏色（照 Qud 的色碼與 ColorCoding.ConsequentialColorChar）：y 灰（一般）、g／G 暗綠與綠、r／R 暗紅與紅、
// w／W 棕與金、C 青、M 洋紅。寫訊息時用「{{g|這一段}}」標顏色，可以一層包一層；Log 裡存的是去掉標記的文字，顏色另外記
public static class LogColor
{
    public const char Default = 'y';

    public static string Mark(char color, string text) => color == Default ? text : $"{{{{{color}|{text}}}}}";

    // 穿透幾次用什麼顏色（照 Qud 的 Stat.GetResultColorChar）
    public static char OfPenetrations(int n) => n switch { <= 0 => 'r', 1 => 'w', 2 => 'W', 3 => 'r', 4 => 'R', _ => 'M' };

    // 拆成文字與每個字的顏色
    public static (string Text, string Colors) Parse(string markup)
    {
        var (text, colors) = (new StringBuilder(), new StringBuilder());
        var stack = new Stack<char>();
        stack.Push(Default);
        for (var i = 0; i < markup.Length; i++)
        {
            if (i + 3 < markup.Length && markup[i] == '{' && markup[i + 1] == '{' && markup[i + 3] == '|')
            {
                stack.Push(markup[i + 2]);
                i += 3;
                continue;
            }
            if (stack.Count > 1 && i + 1 < markup.Length && markup[i] == '}' && markup[i + 1] == '}')
            {
                stack.Pop();
                i++;
                continue;
            }
            text.Append(markup[i]);
            colors.Append(stack.Peek());
        }
        return (text.ToString(), colors.ToString());
    }
}

// 受傷時飄的數字：誰、在哪一格、多少、牠的生命上限（傷害佔得越多字越大）
public readonly record struct HurtMark(GameObject Who, int X, int Y, int Amount, int MaxHp);

public sealed partial class GameState
{
    // 每一行每個字的顏色，跟 Log 同一個順序；空字串、或比 Log 短沒記到的，整行都是一般的灰
    private readonly List<string> colors = new();

    // 這個動作裡誰受了傷；畫面拿走就清掉
    public List<HurtMark> Hurts { get; } = new();

    // 第幾行每個字的顏色，長度跟那一行一樣
    public string ColorsOf(int line) => line < colors.Count && colors[line].Length == Log[line].Length ? colors[line] : new string(LogColor.Default, Log[line].Length);

    // 寫一行有顏色標記的訊息；沒有顏色的照舊用 Log.Add
    public void AddLine(string markup)
    {
        var (text, marks) = LogColor.Parse(markup);
        if (marks.Any(c => c != LogColor.Default))
        {
            if (colors.Count > Log.Count) colors.RemoveRange(Log.Count, colors.Count - Log.Count);
            while (colors.Count < Log.Count) colors.Add("");
            colors.Add(marks);
        }
        Log.Add(text);
    }

    // 讀檔：放回每一行的顏色
    internal void RestoreColors(IEnumerable<string> saved)
    {
        colors.Clear();
        colors.AddRange(saved);
    }

    // 一件事對誰好、對誰壞用什麼顏色（照 Qud）：冒險者最亮，友好的暗一階；正盯著他打的敵人亮，其他敵人暗；無關的是灰
    public char ColorFor(GameObject? goodFor, GameObject? badFor)
    {
        if (goodFor != null && Side(goodFor) is { } good) return good switch { 0 => 'G', 1 => 'g', 2 => 'R', _ => 'r' };
        if (badFor != null && Side(badFor) is { } bad) return bad switch { 0 => 'R', 1 => 'r', 2 => 'G', _ => 'g' };
        return LogColor.Default;

        int? Side(GameObject o) => o == Player ? 0 : o.GetPart<Brain>() switch
        {
            { Friendly: true } => 1,
            { Hostile: true, Locked: true } => 2,
            { Hostile: true } => 3,
            _ => null,
        };
    }
}
