using System.Globalization;

namespace FantasyExploration.Engine;

// 擲骰字串（格式照 Qud 的資料檔）：「5」固定、「3d6」、「2d6+3」、「1d65-1」、「5-15」是範圍內平均挑一個
public static class Dice
{
    public static int Roll(string text, Random rng)
    {
        text = text.Trim();
        var d = text.IndexOf('d');
        if (d < 0)
        {
            var dash = text.IndexOf('-', 1);
            return dash < 0 ? Int(text) : rng.Next(Int(text[..dash]), Int(text[(dash + 1)..]) + 1);
        }
        var sign = text.IndexOfAny(new[] { '+', '-' }, d);
        var sides = Int(sign < 0 ? text[(d + 1)..] : text[(d + 1)..sign]);
        var total = sign < 0 ? 0 : Int(text[sign..]);
        for (var i = Int(text[..d]); i > 0; i--) total += rng.Next(1, sides + 1);
        return total;
    }

    // 擲得出來的最小與最大
    public static (int Min, int Max) Range(string text)
    {
        text = text.Trim();
        var d = text.IndexOf('d');
        if (d < 0)
        {
            var dash = text.IndexOf('-', 1);
            return dash < 0 ? (Int(text), Int(text)) : (Int(text[..dash]), Int(text[(dash + 1)..]));
        }
        var sign = text.IndexOfAny(new[] { '+', '-' }, d);
        int count = Int(text[..d]), sides = Int(sign < 0 ? text[(d + 1)..] : text[(d + 1)..sign]), more = sign < 0 ? 0 : Int(text[sign..]);
        return (count + more, count * sides + more);
    }

    private static int Int(string s) => int.Parse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
}
