using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 清單的一列：圖示（沒有就是 null）、左邊的字、右邊的灰字、選了做什麼（null 是不能選的說明列）
internal sealed record ListRow(Render? Icon, string Text, string Detail, Action? Choose);

// 黃框的清單視窗（撿東西、物品欄、裝備、對一樣東西做什麼都用它）：按字母或點選一列，按關閉或 Esc 回上一層
internal sealed class ListWindow : Console
{
    public const int Cols = 72;
    private const int RowTop = 4;
    private const int CloseX = Cols - 11, CloseW = 9;

    private readonly IReadOnlyList<ListRow> rows;
    private readonly Action onClose;

    public ListWindow(IFont uiFont, IFont mapFont, Point cell, string title, IReadOnlyList<ListRow> rows, Action onClose)
        : base(Cols, RowTop + Math.Max(1, rows.Count) + 2)
    {
        this.rows = rows;
        this.onClose = onClose;
        Font = uiFont;
        FontSize = cell;
        Surface.DefaultBackground = Color.Black;
        this.Clear();
        UiText.Box(this, 0, 0, Cols, Height, Palette.Of(DfColor.Yellow));
        UiText.Print(this, 2, 2, title, Color.White, CloseX - 3);
        UiText.Box(this, CloseX, 1, CloseW, 3, Palette.Of(DfColor.LightGreen));
        UiText.Print(this, CloseX + 2, 2, "關閉", Color.White);

        // 圖示用地圖字型，一個圖示佔兩個半格寬
        var icons = new Console(1, Math.Max(1, rows.Count)) { Font = mapFont, FontSize = new Point(cell.X * 2, cell.Y) };
        icons.UsePixelPositioning = true;
        icons.Position = new Point(4 * cell.X, RowTop * cell.Y);
        Children.Add(icons);

        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var y = RowTop + i;
            if (r.Choose != null) UiText.Print(this, 2, y, ((char)('a' + i)).ToString(), Palette.Of(DfColor.LightGreen));
            if (r.Icon != null) icons.SetGlyph(0, i, Cp437.Of(r.Icon), Palette.Of(r.Icon.Color));
            var detailX = Cols - 2 - UiText.Width(r.Detail);
            UiText.Print(this, 7, y, r.Text, r.Choose != null ? Color.White : Palette.Of(DfColor.DarkGray), detailX - 8);
            UiText.Print(this, detailX, y, r.Detail, Palette.Of(DfColor.LightGray));
        }
    }

    public void Press(char letter)
    {
        var i = letter - 'a';
        if (i >= 0 && i < rows.Count) rows[i].Choose?.Invoke();
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (!state.IsOnScreenObject || !state.Mouse.LeftClicked) return base.ProcessMouse(state);
        var (x, y) = (state.CellPosition.X, state.CellPosition.Y);
        if (x >= CloseX && x < CloseX + CloseW && y >= 1 && y <= 3) onClose();
        else if (y >= RowTop && y < RowTop + rows.Count && x > 0 && x < Cols - 1) rows[y - RowTop].Choose?.Invoke();
        return true;
    }
}
