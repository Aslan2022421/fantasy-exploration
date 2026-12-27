using FantasyExploration.Engine;
using SadConsole;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 飄在地圖上的傷害數字與文字（照 Qud 的 CombatJuice.floatingText、CombatJuiceEntryText、Physics.ProcessTakeDamage）：
// 紅色的「-5」，從那一格的上緣 1.5 秒內往上飄一格，到了就消失；同一個生物的下一個隔 0.6 秒才出來；傷害佔生命上限越多字越大。
// 要害、格擋、狀態名（R7）用同一套，不隔 0.6 秒；同一格同一時間有兩個以上時往上一層層疊開，照每一個的高度算，不疊在同一個位置。
// 用介面的字（比地圖一格窄），站在隔壁的兩個數字才不會疊在一起
internal sealed class FloatingNumbers : ScreenObject
{
    private const long FloatTime = 1500, Spacing = 600;

    private sealed record Number(Console Text, int X, int Y, Point Size, long From, int Lift);

    private readonly IFont font;
    private readonly Layout layout;
    private readonly MapView map;
    private readonly List<Number> numbers = new();
    private readonly Dictionary<GameObject, long> last = new();

    public FloatingNumbers(IFont font, Layout layout, MapView map)
    {
        this.font = font;
        this.layout = layout;
        this.map = map;
    }

    public void Add(HurtMark h) => AddText(h.Who, h.X, h.Y, $"-{h.Amount}", Palette.OfQud('R'), ScaleOf(h), delay: true);

    // 要害、格擋、狀態名：照傳進來的 Qud 色碼上色，字的大小跟小傷害一樣
    public void AddFloat(FloatMark f) => AddText(f.Who, f.X, f.Y, f.Text, Palette.OfQud(f.Color), 1, delay: false);

    private void AddText(GameObject who, int x, int y, string text, Color color, double scale, bool delay)
    {
        var now = Environment.TickCount64;
        var from = delay && last.TryGetValue(who, out var before) ? Math.Max(now, before + Spacing) : now;
        if (delay) last[who] = from;
        var cell = new Point((int)(layout.TextCell.X * scale), (int)(layout.TextCell.Y * scale));
        // 同一格還有飄著的，就疊在最高那一個的上面；先飄的已經往上走了一段，也算進去
        var lift = 0;
        foreach (var n in numbers.Where(n => n.X == x && n.Y == y && from < n.From + FloatTime && n.From < from + FloatTime))
            lift = Math.Max(lift, n.Lift + (n.Size.Y + cell.Y + 1) / 2 + (int)(map.Cell.Y * Math.Max(0, from - n.From) / FloatTime));
        var c = new Console(UiText.Width(text), 1) { Font = font, FontSize = cell, UsePixelPositioning = true, UseMouse = false, IsVisible = false };
        UiText.Print(c, 0, 0, text, color);
        numbers.Add(new Number(c, x, y, cell, from, lift));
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

    // 現在還飄著的數量（測試用不到，畫面自己看）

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
            // 字的正中央對著那一格上緣的正中央
            var at = map.PixelOf(n.X, n.Y);
            n.Text.Position = new Point(at.X + (map.Cell.X - n.Size.X * n.Text.Width) / 2, at.Y - n.Size.Y / 2 - n.Lift - (int)(map.Cell.Y * t));
            n.Text.IsVisible = map.Shows(n.X, n.Y) && n.Text.Position.X >= layout.MapX && n.Text.Position.X + n.Size.X * n.Text.Width <= layout.MapX + layout.MapW;
        }
        if (numbers.Count == 0) last.Clear();
    }
}
