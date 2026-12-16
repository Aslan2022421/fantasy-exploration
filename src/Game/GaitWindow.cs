using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 「你要怎麼移動？」：六種步態一列一個框，按 a～f 或點選切換，按完成（或 Enter、Esc、G）關掉
internal sealed class GaitWindow : Console
{
    public const int Cols = 72;
    private const int OptionTop = 4;
    public static readonly int Rows = OptionTop + Gait.All.Length * 3 + 1;
    private const int DoneX = Cols - 11, DoneW = 9;

    private readonly Action<Gait> onSelect;
    private readonly Action onClose;

    public GaitWindow(IFont font, Point fontSize, Action<Gait> onSelect, Action onClose) : base(Cols, Rows)
    {
        Font = font;
        FontSize = fontSize;
        this.onSelect = onSelect;
        this.onClose = onClose;
        Surface.DefaultBackground = Color.Black;
    }

    public void Draw(Gait current)
    {
        this.Clear();
        UiText.Box(this, 0, 0, Cols, Rows, Palette.Of(DfColor.Yellow));
        UiText.Print(this, 2, 2, "你要怎麼移動？", Color.White);
        UiText.Box(this, DoneX, 1, DoneW, 3, Palette.Of(DfColor.LightGreen));
        UiText.Print(this, DoneX + 2, 2, "完成", Color.White);
        for (var i = 0; i < Gait.All.Length; i++)
        {
            var g = Gait.All[i];
            var y = OptionTop + i * 3;
            var chosen = g == current;
            UiText.Box(this, 2, y, Cols - 4, 3, chosen ? Palette.Of(DfColor.LightGreen) : Palette.Of(DfColor.LightGray));
            UiText.Print(this, 4, y + 1, g.Key.ToString(), Palette.Of(DfColor.LightGreen));
            UiText.Print(this, 6, y + 1, g.Name, chosen ? Palette.Of(DfColor.LightGreen) : Color.White);
            UiText.Print(this, 30, y + 1, $"移動速度：{g.SpeedText}", Color.White);
        }
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (!state.IsOnScreenObject || !state.Mouse.LeftClicked) return base.ProcessMouse(state);
        var (x, y) = (state.CellPosition.X, state.CellPosition.Y);
        if (x >= DoneX && x < DoneX + DoneW && y >= 1 && y <= 3) { onClose(); return true; }
        var i = (y - OptionTop) / 3;
        if (y >= OptionTop && i < Gait.All.Length && x >= 2 && x < Cols - 2) onSelect(Gait.All[i]);
        return true;
    }
}
