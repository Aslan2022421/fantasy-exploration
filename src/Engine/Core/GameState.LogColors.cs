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

// 飄字（R7）：要害、格擋、狀態名；誰、在哪一格、寫什麼、Qud 色碼
public readonly record struct FloatMark(GameObject Who, int X, int Y, string Text, char Color);

public sealed partial class GameState
{
    // 每一行每個字的顏色，跟 Log 同一個順序；空字串、或比 Log 短沒記到的，整行都是一般的灰
    private readonly List<string> colors = new();

    // 這個動作裡誰受了傷；畫面拿走就清掉
    public List<HurtMark> Hurts { get; } = new();

    // 這個動作裡要飄的字；畫面拿走就清掉
    public List<FloatMark> Floats { get; } = new();

    // 飄字的顏色（照 Qud 實玩看到的）：盾擋下綠、壞的狀態橘紅；要害打在冒險者身上橘紅、打在別人身上灰白
    public const char BlockFloat = 'G', BadFloat = 'R', CriticalFloat = 'y';

    internal void FloatCritical(GameObject target) => FloatAt(target, "要害", target == Player ? BadFloat : CriticalFloat);

    // 看得到的格子才飄字（R7）
    internal void FloatAt(GameObject who, string text, char color)
    {
        if (who.Zone is { } zone && zone == Zone && Visible[who.X, who.Y]) Floats.Add(new FloatMark(who, who.X, who.Y, text, color));
    }

    // 剛掛上一個效果（R7）：暈眩、昏迷、倒地、卡住、麻痺那一刻飄它們的名字
    internal void EffectApplied(GameObject who, Effect effect)
    {
        var text = effect switch
        {
            DazedEffect => "暈眩",
            StunEffect => "昏迷",
            ProneEffect prone when !prone.Voluntary => "倒地",
            StuckEffect => "卡住",
            ParalyzedEffect => "麻痺",
            _ => "",
        };
        if (text != "") FloatAt(who, text, BadFloat);
    }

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

        int? Side(GameObject o) => o == Player ? 0 : AttitudeOf(o, Player) switch
        {
            Attitude.Friendly => 1,
            Attitude.Hostile => o.GetPart<Brain>()!.Locked ? 2 : 3,
            _ => null,
        };
    }
}
