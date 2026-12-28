using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 問一個數字：1～Max，一開始是 Start。打數字直接改，上下鍵加減 1，Enter 或空白鍵確定，Esc 取消
internal sealed record NumberSpec(string Title, int Max, int Start, Action<int> Done, Action? Back = null);

internal sealed class NumberWindow : Console
{
    public const int Cols = 44, Rows = 7;

    private readonly NumberSpec spec;
    private readonly Action cancel;
    private int value;
    // 還沒打過數字：第一個數字取代原本的，不是接在後面
    private bool fresh = true;

    public NumberWindow(IFont font, Point cell, NumberSpec spec, Action cancel) : base(Cols, Rows)
    {
        this.spec = spec;
        this.cancel = cancel;
        Font = font;
        FontSize = cell;
        Surface.DefaultBackground = Color.Black;
        value = Math.Clamp(spec.Start, 1, spec.Max);
        Draw();
    }

    private void Draw()
    {
        this.Clear();
        UiText.Box(this, 0, 0, Cols, Rows, Palette.Of(DfColor.Yellow));
        UiText.Print(this, 2, 1, spec.Title, Color.White, Cols - 4);
        var x = 2 + UiText.Print(this, 2, 3, value.ToString(), Palette.Of(DfColor.LightGreen));
        UiText.Print(this, x, 3, $" / {spec.Max}", Palette.Of(DfColor.LightGray));
        UiText.Print(this, 2, 5, "[Enter]確定　[Esc]取消", Palette.Of(DfColor.DarkGray));
    }

    private void Set(long next)
    {
        value = (int)Math.Clamp(next, 0, spec.Max);
        Draw();
    }

    public void Press(Keyboard k)
    {
        if (k.IsKeyPressed(Keys.Escape)) { cancel(); return; }
        if (k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Space))
        {
            if (value > 0) spec.Done(value);
            return;
        }
        if (k.IsKeyPressed(Keys.Up)) { fresh = true; Set(value + 1L); return; }
        if (k.IsKeyPressed(Keys.Down)) { fresh = true; Set(Math.Max(1, value - 1)); return; }
        if (k.IsKeyPressed(Keys.Back)) { fresh = false; Set(value / 10); return; }
        for (var d = 0; d <= 9; d++)
        {
            if (!k.IsKeyPressed(Keys.D0 + d) && !NumPadKeys.Pressed(k, Keys.NumPad0 + d)) continue;
            Set(fresh ? d : value * 10L + d);
            fresh = false;
            return;
        }
    }
}
