using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 動作選單的一項：固定的字母（沒有就是空白）、動作名稱、選了做什麼
internal sealed record ActionItem(char Key, string Text, Action Choose);

// 動作選單的內容。At 是目標那一格，選單開在它旁邊；Selected 是一開始亮著的那一項；
// Text 是名字下面的一句話（問題、做不到的原因）；Back 是按 Esc 要做的事（null 就關掉）
internal sealed record ActionSpec(string Title, Render? Icon, List<ActionItem> Items, (int x, int y) At)
{
    public string Text { get; init; } = "";
    public int Selected { get; init; }
    public Action? Back { get; init; }
}

// 目標旁邊的小選單（照 Qud 的 EquipmentAPI.ShowInventoryActionMenu）：上面是目標的圖示和名字，下面一行一個動作。
// 按字母直接做；上下鍵移動、Enter 或空白鍵做亮著的那一項；滑鼠指到就亮、點了就做；Esc 關掉
internal sealed class ActionMenu : Console
{
    private const int MinCols = 18, MaxCols = 44;
    public static readonly Color SelectedBg = new(0, 70, 110);

    private readonly ActionSpec spec;
    private readonly Action close;
    private readonly List<string> text;
    private readonly int itemTop;
    private int selected;

    public ActionMenu(IFont uiFont, IFont mapFont, Point cell, ActionSpec spec, Action close)
        : base(ColsFor(spec), RowsFor(spec))
    {
        this.spec = spec;
        this.close = close;
        Font = uiFont;
        FontSize = cell;
        Surface.DefaultBackground = Color.Black;
        text = TextLines(spec);
        itemTop = 2 + (text.Count > 0 ? text.Count + 1 : 0) + 1;
        selected = Math.Clamp(spec.Selected, 0, Math.Max(0, spec.Items.Count - 1));
        if (spec.Icon is { } r)
        {
            // 圖示用地圖字型，佔兩個半格寬
            var icon = new Console(1, 1) { Font = mapFont, FontSize = new Point(cell.X * 2, cell.Y), UseMouse = false };
            icon.UsePixelPositioning = true;
            icon.Position = new Point(2 * cell.X, cell.Y);
            icon.SetGlyph(0, 0, Cp437.Of(r), Palette.OfMap(r.ShownColor));
            Children.Add(icon);
        }
        Draw();
    }

    private static int TitleX(ActionSpec s) => s.Icon != null ? 5 : 2;

    private static int ColsFor(ActionSpec s) => Math.Clamp(
        new[] { TitleX(s) + UiText.Width(s.Title) + 2, UiText.Width(s.Text) + 4 }
            .Concat(s.Items.Select(i => 4 + UiText.Width(i.Text) + 2)).Max(), MinCols, MaxCols);

    private static List<string> TextLines(ActionSpec s) => s.Text.Length == 0 ? new() : UiText.Wrap(s.Text, ColsFor(s) - 4);

    private static int RowsFor(ActionSpec s)
    {
        var lines = TextLines(s).Count;
        return 2 + (lines > 0 ? lines + 1 : 0) + 1 + s.Items.Count + 1;
    }

    private void Draw()
    {
        this.Clear();
        UiText.Box(this, 0, 0, Width, Height, Palette.Of(DfColor.Yellow));
        UiText.Print(this, TitleX(spec), 1, spec.Title, Color.White, Width - TitleX(spec) - 1);
        for (var i = 0; i < text.Count; i++) UiText.Print(this, 2, 3 + i, text[i], Color.White);
        for (var i = 0; i < spec.Items.Count; i++)
        {
            var y = itemTop + i;
            if (i == selected) UiText.FillRow(this, y, 1, Width - 1, SelectedBg);
            UiText.Print(this, 2, y, spec.Items[i].Key.ToString(), Palette.Of(DfColor.LightGreen));
            UiText.Print(this, 4, y, spec.Items[i].Text, Color.White);
        }
    }

    private void Select(int index)
    {
        if (index == selected || spec.Items.Count == 0) return;
        selected = (index + spec.Items.Count) % spec.Items.Count;
        Draw();
    }

    public void Press(Keyboard k)
    {
        if (k.IsKeyPressed(Keys.Escape)) { close(); return; }
        if (spec.Items.Count == 0) return;
        if (k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Space)) { spec.Items[selected].Choose(); return; }
        if (k.IsKeyPressed(Keys.Up) || NumPadKeys.Pressed(k, Keys.NumPad8)) { Select(selected - 1); return; }
        if (k.IsKeyPressed(Keys.Down) || NumPadKeys.Pressed(k, Keys.NumPad2)) { Select(selected + 1); return; }
        foreach (var item in spec.Items)
            if (char.IsAsciiLetterUpper(item.Key) && k.IsKeyPressed(Keys.A + (item.Key - 'A'))) { item.Choose(); return; }
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (!state.IsOnScreenObject) return base.ProcessMouse(state);
        var line = state.CellPosition.Y - itemTop;
        if (line < 0 || line >= spec.Items.Count) return true;
        Select(line);
        if (state.Mouse.LeftClicked) spec.Items[line].Choose();
        return true;
    }
}
