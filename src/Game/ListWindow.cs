using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 清單的一列：圖示（沒有就是 null）、左邊的字、右邊的灰字、選了做什麼（null 是只看的資訊列）；Dim 畫成灰的，Tint 是左邊的字用別的顏色，
// Colors 是每個字各自的顏色（訊息用）
internal sealed record ListRow(Render? Icon, string Text, string Detail, Action? Choose, bool Dim = false, Color? Tint = null, string? Colors = null);

// 一個視窗要畫什麼。Tabs 有值時最上面是分頁而不是標題；Text 是清單上方的一段話，可以用「{{G|字}}」標顏色（LogColor）；
// Back 是按關閉或 Esc 要做的事（null 就關掉）；Away 是要讓開的地圖格子（視窗放到另外半邊）
internal sealed record WindowSpec(string Title, List<ListRow> Rows)
{
    public string Text { get; init; } = "";
    public string[]? Tabs { get; init; }
    public int Tab { get; init; }
    public Action<int>? OnTab { get; init; }
    public Action? Back { get; init; }
    // 按空白鍵或 Enter 要做的事（null 就沒反應）
    public Action? Confirm { get; init; }
    public bool StartAtEnd { get; init; }
    // 一打開捲到第幾列，以及捲動時告訴開視窗的人（重開同一頁時停在原本的地方）
    public int StartScroll { get; init; }
    public Action<int>? OnScroll { get; init; }
    // 標題那一段字點了、或按 TitleKey 要做的事（物品欄切換排序）
    public Keys TitleKey { get; init; }
    public Action? TitleAction { get; init; }
    public int MinRows { get; init; } = 1;
    public (int x, int y)? Away { get; init; }
}

// 黃框的視窗（角色面板、撿東西、對話、查看都用它）：按字母或點選一列；列太多時用 PageUp、PageDown 或滾輪捲動
internal sealed class ListWindow : Console
{
    public const int Cols = 72;
    private const int MaxRows = 17;
    private const int CloseX = Cols - 9, CloseW = 8;
    // 分頁之間空幾格：六頁加上標題剛好放得下
    private const int TabGap = 2;

    private readonly WindowSpec spec;
    private readonly Action close;
    private readonly Console icons;
    private readonly List<(string Text, string Colors)> text;
    private readonly int rowTop, capacity;
    // 一列一個字母；有分頁時 Q、E 是換頁，TitleKey 也有別的用，都跳過
    private readonly char[] letters;
    private int scroll, titleX = 2;

    public ListWindow(IFont uiFont, IFont mapFont, Point cell, WindowSpec spec, Action close)
        : base(Cols, HeightFor(spec))
    {
        this.spec = spec;
        this.close = close;
        Font = uiFont;
        FontSize = cell;
        Surface.DefaultBackground = Color.Black;
        text = TextLines(spec);
        letters = Enumerable.Range('a', 26).Select(c => (char)c)
            .Where(c => !(spec.Tabs != null && c is 'q' or 'e') && !(spec.TitleAction != null && spec.TitleKey == Keys.A + (c - 'a'))).ToArray();
        rowTop = 4 + (text.Count > 0 ? text.Count + 1 : 0);
        capacity = Height - rowTop - 1;
        // 圖示用地圖字型，一個圖示佔兩個半格寬
        icons = new Console(1, capacity) { Font = mapFont, FontSize = new Point(cell.X * 2, cell.Y) };
        icons.UsePixelPositioning = true;
        icons.Position = new Point(4 * cell.X, rowTop * cell.Y);
        icons.UseMouse = false;
        Children.Add(icons);
        scroll = spec.StartAtEnd ? Math.Max(0, spec.Rows.Count - capacity) : Math.Clamp(spec.StartScroll, 0, Math.Max(0, spec.Rows.Count - capacity));
        Draw();
    }

    private static List<(string Text, string Colors)> TextLines(WindowSpec s) =>
        s.Text.Length == 0 ? new() : s.Text.Split('\n').Select(LogColor.Parse).SelectMany(l => UiText.WrapColored(l.Text, l.Colors, Cols - 4)).ToList();

    private static int HeightFor(WindowSpec s)
    {
        var lines = TextLines(s).Count;
        return 4 + (lines > 0 ? lines + 1 : 0) + Math.Clamp(s.Rows.Count, s.MinRows, MaxRows) + 1;
    }

    private void Draw()
    {
        this.Clear();
        icons.Clear();
        UiText.Box(this, 0, 0, Cols, Height, Palette.Of(DfColor.Yellow));
        if (spec.Tabs is { } tabs)
        {
            var x = 2;
            for (var i = 0; i < tabs.Length; i++)
                x += UiText.Print(this, x, 2, tabs[i], i == spec.Tab ? Palette.Of(DfColor.Yellow) : Palette.Of(DfColor.DarkGray)) + TabGap;
            titleX = x + 1;
            UiText.Print(this, titleX, 2, spec.Title, Color.White, CloseX - titleX - 1);
        }
        else UiText.Print(this, 2, 2, spec.Title, Color.White, CloseX - 3);
        UiText.Box(this, CloseX, 1, CloseW, 3, Palette.Of(DfColor.LightGreen));
        UiText.Print(this, CloseX + 2, 2, "關閉", Color.White);
        for (var i = 0; i < text.Count; i++) UiText.PrintColored(this, 2, 4 + i, text[i].Text, text[i].Colors, Color.White);

        for (var i = 0; i < capacity && scroll + i < spec.Rows.Count; i++)
        {
            var r = spec.Rows[scroll + i];
            var y = rowTop + i;
            if (r.Choose != null && i < letters.Length) UiText.Print(this, 2, y, letters[i].ToString(), Palette.Of(DfColor.LightGreen));
            if (r.Icon != null) icons.SetGlyph(0, i, Cp437.Of(r.Icon), Palette.Of(r.Icon.ShownColor));
            var textX = r.Icon != null ? 7 : r.Choose != null ? 4 : 2;
            var detailX = Cols - 2 - UiText.Width(r.Detail);
            if (r.Colors is { } colors) UiText.PrintColored(this, textX, y, r.Text, colors);
            else UiText.Print(this, textX, y, r.Text, r.Dim ? Palette.Of(DfColor.DarkGray) : r.Tint ?? Color.White, detailX - textX - 1);
            UiText.Print(this, detailX, y, r.Detail, Palette.Of(DfColor.LightGray));
        }
        int above = scroll, below = spec.Rows.Count - scroll - capacity;
        if (above > 0 || below > 0)
            UiText.Print(this, 3, Height - 1, $" {(above > 0 ? $"↑{above} " : "")}{(below > 0 ? $"↓{below} " : "")}", Palette.Of(DfColor.Yellow));
    }

    private void Scroll(int by)
    {
        var next = Math.Clamp(scroll + by, 0, Math.Max(0, spec.Rows.Count - capacity));
        if (next == scroll) return;
        scroll = next;
        spec.OnScroll?.Invoke(scroll);
        Draw();
    }

    public void Press(Keyboard k)
    {
        if (k.IsKeyPressed(Keys.Escape)) { close(); return; }
        if (spec.Confirm is { } confirm && (k.IsKeyPressed(Keys.Space) || k.IsKeyPressed(Keys.Enter))) { confirm(); return; }
        if (k.IsKeyPressed(Keys.PageUp)) { Scroll(-capacity); return; }
        if (k.IsKeyPressed(Keys.PageDown)) { Scroll(capacity); return; }
        // 翻頁照 Qud 的 Page Left、Page Right：Q、Num 7、Home 往前，E、Num 9、End 往後
        if (spec is { Tabs: { } tabs, OnTab: { } onTab })
        {
            if (k.IsKeyPressed(Keys.Q) || k.IsKeyPressed(Keys.Home) || NumPadKeys.Pressed(k, Keys.NumPad7)) { onTab((spec.Tab + tabs.Length - 1) % tabs.Length); return; }
            if (k.IsKeyPressed(Keys.E) || k.IsKeyPressed(Keys.End) || NumPadKeys.Pressed(k, Keys.NumPad9)) { onTab((spec.Tab + 1) % tabs.Length); return; }
        }
        if (spec.TitleAction is { } titled && k.IsKeyPressed(spec.TitleKey)) { titled(); return; }
        for (var i = 0; i < Math.Min(letters.Length, capacity); i++)
            if (k.IsKeyPressed(Keys.A + (letters[i] - 'a'))) { Choose(i); return; }
    }

    private void Choose(int line)
    {
        if (line >= 0 && line < capacity && scroll + line < spec.Rows.Count) spec.Rows[scroll + line].Choose?.Invoke();
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (!state.IsOnScreenObject) return base.ProcessMouse(state);
        if (state.Mouse.ScrollWheelValueChange != 0) Scroll(state.Mouse.ScrollWheelValueChange > 0 ? 3 : -3);
        if (!state.Mouse.LeftClicked) return true;
        var (x, y) = (state.CellPosition.X, state.CellPosition.Y);
        if (x >= CloseX && x < CloseX + CloseW && y >= 1 && y <= 3) close();
        else if (y == 2 && spec.Tabs is { } tabs)
        {
            var left = 2;
            for (var i = 0; i < tabs.Length; i++)
            {
                var w = UiText.Width(tabs[i]);
                if (x >= left && x < left + w) { spec.OnTab?.Invoke(i); return true; }
                left += w + TabGap;
            }
            if (x >= titleX && x < titleX + UiText.Width(spec.Title)) spec.TitleAction?.Invoke();
        }
        else if (x > 0 && x < Cols - 1) Choose(y - rowTop);
        return true;
    }
}
