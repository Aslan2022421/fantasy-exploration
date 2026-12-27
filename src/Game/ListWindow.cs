using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 清單的一列：圖示（沒有就是 null）、左邊的字、右邊的灰字、選了做什麼（null 是只看的資訊列）；Dim 畫成灰的，Tint 是左邊的字用別的顏色，
// Colors 是每個字各自的顏色（訊息用），Delete 是在這一列按 Delete 要做的事
internal sealed record ListRow(Render? Icon, string Text, string Detail, Action? Choose, bool Dim = false, Color? Tint = null, string? Colors = null)
{
    public Action? Delete { get; init; }
    // 亮著這一列時寫在右邊的說明（WindowSpec.HelpAt）；可以用「{{G|字}}」標顏色
    public string? Help { get; init; }
}

// 清單捲到第幾列、亮著第幾列（-1 是還沒選過）。開視窗的人留著它，重開同一頁時停在原本的地方
internal sealed class ListPlace
{
    public int Scroll, Selected = -1;
}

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
    public ListPlace Place { get; init; } = new();
    // 標題那一段字點了、或按 TitleKey 要做的事（物品欄切換排序）
    public Keys TitleKey { get; init; }
    public Action? TitleAction { get; init; }
    // 分頁底下再分的小頁：左右鍵或點它換（日誌）
    public string[]? SubTabs { get; init; }
    public int SubTab { get; init; }
    public Action<int>? OnSubTab { get; init; }
    // 另外幾個鍵各自要做的事
    public IReadOnlyList<(Keys Key, Action Do)> Keys { get; init; } = Array.Empty<(Keys, Action)>();
    // 按 Insert 要做的事（日誌新增一條）
    public Action? Insert { get; init; }
    public int MinRows { get; init; } = 1;
    // 固定的寬高（角色面板每一頁一樣大）；沒有就照內容
    public Point? Size { get; init; }
    // 清單佔到第幾欄，右邊留給說明；0 是不留
    public int HelpAt { get; init; }
    // 右邊除了說明再畫別的東西（表面、x、y、寬、高）；日誌地點頁的世界地圖用（R24）
    public Action<ISurface, int, int, int, int>? SidePaint { get; init; }
    public (int x, int y)? Away { get; init; }

    // 問是或否；做了救不回來的（no）一開始亮著「否」
    public static WindowSpec YesNo(string title, string text, Action yes, Action back, bool no = false) => new(title, new List<ListRow>
    {
        new(null, "是", "", yes),
        new(null, "否", "Esc", back),
    }) { Text = text, Back = back, Place = new ListPlace { Selected = no ? 1 : 0 } };
}

// 黃框的視窗（角色面板、撿東西、對話、查看都用它）：按字母或點選一列，或用上下鍵移到那一列按 Enter、空白鍵（照 Qud 的 FrameworkScroller）；
// 列太多時用 PageUp、PageDown 或滾輪捲動
internal sealed class ListWindow : Console
{
    public const int Cols = 72;
    private const int MaxRows = 17;
    private int CloseX => Width - 9;
    private const int CloseW = 8, SubRow = 4;
    private int ListCols => spec.HelpAt > 0 ? spec.HelpAt : Width;

    private readonly WindowSpec spec;
    private readonly Action close;
    private readonly Console icons;
    private readonly List<(string Text, string Colors)> text;
    private readonly int rowTop, capacity;
    // 一列一個字母；有分頁時 Q、E 是換頁，TitleKey 也有別的用，都跳過
    private readonly char[] letters;
    private readonly ListPlace place;
    private int titleX = 2;
    private int scroll { get => place.Scroll; set => place.Scroll = value; }

    public ListWindow(IFont uiFont, IFont mapFont, Point cell, WindowSpec spec, Action close)
        : base(spec.Size?.X ?? Cols, spec.Size?.Y ?? HeightFor(spec))
    {
        this.spec = spec;
        this.close = close;
        Font = uiFont;
        FontSize = cell;
        Surface.DefaultBackground = Color.Black;
        text = TextLines(spec);
        letters = Enumerable.Range('a', 26).Select(c => (char)c)
            .Where(c => !(spec.Tabs != null && c is 'q' or 'e') && !(spec.TitleAction != null && spec.TitleKey == Keys.A + (c - 'a'))).ToArray();
        rowTop = 4 + (spec.SubTabs != null ? 2 : 0) + (text.Count > 0 ? text.Count + 1 : 0);
        capacity = Height - rowTop - 1;
        // 圖示用地圖字型，一個圖示佔兩個半格寬
        icons = new Console(1, capacity) { Font = mapFont, FontSize = new Point(cell.X * 2, cell.Y) };
        icons.UsePixelPositioning = true;
        icons.Position = new Point(4 * cell.X, rowTop * cell.Y);
        icons.UseMouse = false;
        Children.Add(icons);
        place = spec.Place;
        scroll = spec.StartAtEnd ? Math.Max(0, spec.Rows.Count - capacity) : Math.Clamp(scroll, 0, Math.Max(0, spec.Rows.Count - capacity));
        // 原本亮著的還在就停在那裡，不然從畫面上第一個能選的開始；有 Confirm 的亮著跟它一樣的那一列
        if (!CanSelect(place.Selected)) place.Selected = spec.Confirm != null ? spec.Rows.FindIndex(r => r.Choose == spec.Confirm) : Next(Math.Min(place.Selected, spec.Rows.Count), -1);
        if (!CanSelect(place.Selected)) place.Selected = Next(scroll - 1, 1);
        if (CanSelect(place.Selected)) Show(place.Selected);
        Draw();
    }

    private static List<(string Text, string Colors)> TextLines(WindowSpec s) =>
        s.Text.Length == 0 ? new() : s.Text.Split('\n').Select(LogColor.Parse).SelectMany(l => UiText.WrapColored(l.Text, l.Colors, Cols - 4)).ToList();

    private static int HeightFor(WindowSpec s)
    {
        var lines = TextLines(s).Count;
        return 4 + (lines > 0 ? lines + 1 : 0) + Math.Clamp(s.Rows.Count, s.MinRows, MaxRows) + 1;
    }

    private bool CanSelect(int row) => row >= 0 && row < spec.Rows.Count && (spec.Rows[row].Choose != null || spec.Rows[row].Delete != null || spec.Rows[row].Help != null);

    // 從 from 往那個方向的下一個能選的，沒有就是 -1
    private int Next(int from, int step)
    {
        for (var i = from + step; i >= 0 && i < spec.Rows.Count; i += step) if (CanSelect(i)) return i;
        return -1;
    }

    // 捲到看得到那一列
    private void Show(int row)
    {
        if (row < scroll) scroll = row;
        else if (row >= scroll + capacity) scroll = row - capacity + 1;
    }

    // 往上、往下一個能選的；中間隔著只看的字，一次最多捲一頁
    private void Move(int step)
    {
        var next = Next(place.Selected < 0 ? scroll - 1 : place.Selected, step);
        // 一頁放得下的，過了頭尾就繞到另一端（照 Qud）
        if (next < 0 && spec.Rows.Count <= capacity) next = Next(step > 0 ? -1 : spec.Rows.Count, step);
        if (next < 0 || (step > 0 ? next >= scroll + 2 * capacity : next < scroll - capacity)) { Scroll(step); return; }
        place.Selected = next;
        Show(next);
        Draw();
    }

    private void Draw()
    {
        this.Clear();
        icons.Clear();
        UiText.Box(this, 0, 0, Width, Height, Palette.Of(DfColor.Yellow));
        if (spec.Tabs is { } tabs)
        {
            titleX = SheetTabs.Draw(this, tabs, spec.Tab) + 1;
            UiText.Print(this, titleX, 2, spec.Title, Color.White, CloseX - titleX - 1);
        }
        else UiText.Print(this, 2, 2, spec.Title, Color.White, CloseX - 3);
        UiText.Box(this, CloseX, 1, CloseW, 3, Palette.Of(DfColor.LightGreen));
        UiText.Print(this, CloseX + 2, 2, "關閉", Color.White);
        if (spec.SubTabs is { } pages) SheetTabs.Draw(this, pages, spec.SubTab, SubRow);
        for (var i = 0; i < text.Count; i++) UiText.PrintColored(this, 2, 4 + i, text[i].Text, text[i].Colors, Color.White);

        for (var i = 0; i < capacity && scroll + i < spec.Rows.Count; i++)
        {
            var r = spec.Rows[scroll + i];
            var y = rowTop + i;
            var lit = scroll + i == place.Selected && CanSelect(place.Selected);
            if (lit) UiText.FillRow(this, y, 1, ListCols - 1, ActionMenu.SelectedBg);
            if (r.Choose != null && i < letters.Length) UiText.Print(this, 2, y, letters[i].ToString(), Palette.Of(DfColor.LightGreen));
            if (r.Icon != null) icons.SetGlyph(0, i, Cp437.Of(r.Icon), Palette.OfMap(r.Icon.ShownColor));
            var textX = r.Icon != null ? 7 : r.Choose != null ? 4 : 2;
            var detailX = ListCols - 2 - UiText.Width(r.Detail);
            if (r.Colors is { } colors) UiText.PrintColored(this, textX, y, r.Text, colors, r.Dim ? Palette.Dimmed(lit) : r.Tint ?? Color.White);
            else UiText.Print(this, textX, y, r.Text, r.Dim ? Palette.Dimmed(lit) : r.Tint ?? Color.White, detailX - textX - (r.Detail == "" ? 0 : 1));
            UiText.Print(this, detailX, y, r.Detail, Palette.Of(DfColor.LightGray));
        }
        if (spec.HelpAt > 0)
        {
            DrawHelp();
            spec.SidePaint?.Invoke(this, spec.HelpAt + 1, rowTop, Width - spec.HelpAt - 3, Height - rowTop - 2);
        }
        int above = scroll, below = spec.Rows.Count - scroll - capacity;
        if (above > 0 || below > 0)
            UiText.Print(this, 3, Height - 1, $" {(above > 0 ? $"↑{above} " : "")}{(below > 0 ? $"↓{below} " : "")}", Palette.Of(DfColor.Yellow));
        var hint = (spec.Insert != null ? " [Insert]新增" : "") + (CanSelect(place.Selected) && spec.Rows[place.Selected].Delete != null ? " [Delete]刪除" : "");
        if (hint != "") UiText.Print(this, Width - UiText.Width(hint) - 3, Height - 1, hint + " ", Palette.Of(DfColor.LightGray));
    }

    private void DrawHelp()
    {
        for (var y = rowTop; y < Height - 1; y++) UiText.VLine(this, spec.HelpAt, y, Palette.Of(DfColor.DarkGray));
        if (!CanSelect(place.Selected) || spec.Rows[place.Selected].Help is not { } help) return;
        var at = rowTop;
        foreach (var (line, colors) in help.Split('\n').Select(LogColor.Parse).SelectMany(l => UiText.WrapColored(l.Text, l.Colors, Width - spec.HelpAt - 4)))
            if (at < Height - 1) UiText.PrintColored(this, spec.HelpAt + 2, at++, line, colors, Color.White);
    }

    private void Scroll(int by)
    {
        var next = Math.Clamp(scroll + by, 0, Math.Max(0, spec.Rows.Count - capacity));
        if (next == scroll) return;
        scroll = next;
        // 亮著的那一列捲出畫面了：換成畫面上最近的
        if (place.Selected < scroll && Next(scroll - 1, 1) is var down and >= 0 && down < scroll + capacity) place.Selected = down;
        if (place.Selected >= scroll + capacity && Next(scroll + capacity, -1) is var up and >= 0 && up >= scroll) place.Selected = up;
        Draw();
    }

    public void Press(Keyboard k)
    {
        if (k.IsKeyPressed(Keys.Escape)) { close(); return; }
        if (k.IsKeyPressed(Keys.Space) || k.IsKeyPressed(Keys.Enter))
        {
            if (Showing(place.Selected) && spec.Rows[place.Selected].Choose is { } choose) choose();
            else spec.Confirm?.Invoke();
            return;
        }
        if (k.IsKeyPressed(Keys.Up) || NumPadKeys.Pressed(k, Keys.NumPad8)) { Move(-1); return; }
        if (k.IsKeyPressed(Keys.Down) || NumPadKeys.Pressed(k, Keys.NumPad2)) { Move(1); return; }
        if ((k.IsKeyPressed(Keys.Delete) || k.IsKeyPressed(Keys.Back)) && Showing(place.Selected) && spec.Rows[place.Selected].Delete is { } delete) { delete(); return; }
        if (k.IsKeyPressed(Keys.PageUp)) { Scroll(-capacity); return; }
        if (k.IsKeyPressed(Keys.PageDown)) { Scroll(capacity); return; }
        if (spec is { Tabs: { } tabs, OnTab: { } onTab } && SheetTabs.Flip(k) is var flip and not 0) { onTab((spec.Tab + tabs.Length + flip) % tabs.Length); return; }
        if (spec is { SubTabs: { } pages, OnSubTab: { } onPage })
        {
            var side = k.IsKeyPressed(Keys.Left) || NumPadKeys.Pressed(k, Keys.NumPad4) ? -1 : k.IsKeyPressed(Keys.Right) || NumPadKeys.Pressed(k, Keys.NumPad6) ? 1 : 0;
            if (side != 0) { onPage((spec.SubTab + pages.Length + side) % pages.Length); return; }
        }
        foreach (var (key, act) in spec.Keys) if (k.IsKeyPressed(key)) { act(); return; }
        if (spec.Insert is { } insert && k.IsKeyPressed(Keys.Insert)) { insert(); return; }
        if (spec.TitleAction is { } titled && k.IsKeyPressed(spec.TitleKey)) { titled(); return; }
        for (var i = 0; i < Math.Min(letters.Length, capacity); i++)
            if (k.IsKeyPressed(Keys.A + (letters[i] - 'a'))) { Choose(i); return; }
    }

    private bool Showing(int row) => CanSelect(row) && row >= scroll && row < scroll + capacity;

    private void Choose(int line)
    {
        if (line < 0 || line >= capacity || scroll + line >= spec.Rows.Count || spec.Rows[scroll + line].Choose is not { } choose) return;
        place.Selected = scroll + line;
        choose();
    }

    // 滑鼠動了才跟著亮，停著不動時由上下鍵決定
    private Point? mouse;

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (!state.IsOnScreenObject) return base.ProcessMouse(state);
        if (state.Mouse.ScrollWheelValueChange != 0) Scroll(state.Mouse.ScrollWheelValueChange > 0 ? 3 : -3);
        var (x, y) = (state.CellPosition.X, state.CellPosition.Y);
        var over = scroll + y - rowTop;
        if (mouse != null && state.Mouse.ScreenPosition != mouse && x < ListCols - 1 && y >= rowTop && over != place.Selected && Showing(over)) { place.Selected = over; Draw(); }
        mouse = state.Mouse.ScreenPosition;
        if (!state.Mouse.LeftClicked) return true;
        if (x >= CloseX && x < CloseX + CloseW && y >= 1 && y <= 3) close();
        else if (y == 2 && spec.Tabs is { } tabs)
        {
            if (SheetTabs.At(tabs, x) is { } tab) spec.OnTab?.Invoke(tab);
            else if (x >= titleX && x < titleX + UiText.Width(spec.Title)) spec.TitleAction?.Invoke();
        }
        else if (spec.SubTabs is { } pages && y == SubRow) { if (SheetTabs.At(pages, x) is { } page) spec.OnSubTab?.Invoke(page); }
        else if (x > 0 && x < ListCols - 1) Choose(y - rowTop);
        return true;
    }
}
