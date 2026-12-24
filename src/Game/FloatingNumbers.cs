using FantasyExploration.Engine;
using SadConsole;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 飄在地圖上的傷害數字（照 Qud 的 CombatJuice.floatingText、CombatJuiceEntryText、Physics.ProcessTakeDamage）：
// 紅色的「-5」，從那一格的上緣1.5 秒內往上飄一格，到了就消失；同一個生物的下一個隔 0.6 秒才出來；傷害佔生命上限越多字越大。
// 用介面的字（比地圖一格窄），站在隔壁的兩個數字才不會疊在一起
internal sealed class FloatingNumbers : ScreenObject
{
    private const long FloatTime = 1500, Spacing = 600;

    private sealed record Number(Console Text, Point Start, Point Size, long From);

    private readonly IFont font;
    private readonly Layout layout;
    private readonly Func<int> offset;
    private readonly List<Number> numbers = new();
    private readonly Dictionary<GameObject, long> last = new();

    public FloatingNumbers(IFont font, Layout layout, Func<int> offset)
    {
        this.font = font;
        this.layout = layout;
        this.offset = offset;
    }

    public void Add(HurtMark h)
    {
        var now = Environment.TickCount64;
        var from = last.TryGetValue(h.Who, out var before) ? Math.Max(now, before + Spacing) : now;
        last[h.Who] = from;
        var text = $"-{h.Amount}";
        var scale = ScaleOf(h);
        var cell = new Point((int)(layout.TextCell.X * scale), (int)(layout.TextCell.Y * scale));
        var c = new Console(text.Length, 1) { Font = font, FontSize = cell, UsePixelPositioning = true, UseMouse = false, IsVisible = false };
        for (var i = 0; i < text.Length; i++) c.SetGlyph(i, 0, text[i], Palette.OfQud('R'));
        // 字的正中央對著那一格上緣的正中央
        var start = new Point(layout.MapX + h.X * layout.MapCell.X + (layout.MapCell.X - cell.X * text.Length) / 2, layout.MapY + h.Y * layout.MapCell.Y - cell.Y / 2);
        numbers.Add(new Number(c, start, cell, from));
        Children.Add(c);
    }

    private static double ScaleOf(HurtMark h) => (h.MaxHp <= 0 ? 0 : (double)h.Amount / h.MaxHp) switch
    {
        >= 0.5 => 1.8, >= 0.4 => 1.6, >= 0.3 => 1.4, >= 0.2 => 1.2, >= 0.1 => 1.1, _ => 1,
    };

    public void Clear()
    {
        Children.Clear();
        numbers.Clear();
        last.Clear();
    }

    public override void Update(TimeSpan delta)
    {
        base.Update(delta);
        var now = Environment.TickCount64;
        foreach (var n in numbers.ToList())
        {
            if (now < n.From) continue;
            var t = (now - n.From) / (double)FloatTime;
            if (t >= 1)
            {
                Children.Remove(n.Text);
                numbers.Remove(n);
                continue;
            }
            n.Text.Position = n.Start - new Point(offset() * layout.MapCell.X, (int)(layout.MapCell.Y * t));
            n.Text.IsVisible = n.Text.Position.X >= layout.MapX && n.Text.Position.X + n.Size.X * n.Text.Width <= layout.MapX + layout.MapW;
        }
        if (numbers.Count == 0) last.Clear();
    }
}
