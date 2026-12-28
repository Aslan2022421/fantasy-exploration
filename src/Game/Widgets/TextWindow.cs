using System.Runtime.InteropServices;
using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 問一段文字（寫筆記用，T6）：可以用中文輸入法，Ctrl＋V 貼上（只留畫得出來的字），Enter 確定，Esc 取消
internal sealed record TextSpec(string Title, string Start, int MaxLength, Action<string> Done, Action? Back = null);

internal sealed class TextWindow : Console
{
    public const int Cols = 60, Rows = 8;

    private readonly TextSpec spec;
    private readonly Action cancel;
    private string value;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);
    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();
    [DllImport("user32.dll")]
    private static extern IntPtr GetClipboardData(uint uFormat);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalLock(IntPtr hMem);
    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(IntPtr hMem);
    private const uint CF_UNICODETEXT = 13;

    public TextWindow(IFont font, Point cell, TextSpec spec, Action cancel) : base(Cols, Rows)
    {
        this.spec = spec;
        this.cancel = cancel;
        Font = font;
        FontSize = cell;
        Surface.DefaultBackground = Color.Black;
        value = spec.Start.Length > spec.MaxLength ? spec.Start[..spec.MaxLength] : spec.Start;
        Draw();
    }

    private void Draw()
    {
        this.Clear();
        UiText.Box(this, 0, 0, Cols, Rows, Palette.Of(DfColor.Yellow));
        UiText.Print(this, 2, 1, spec.Title, Color.White, Cols - 4);
        var lines = UiText.Wrap(value + "|", Cols - 4);
        for (var i = 0; i < lines.Count; i++) UiText.Print(this, 2, 3 + i, lines[i], Palette.Of(DfColor.LightGreen));
        UiText.Print(this, 2, Rows - 1, "[Enter]確定　[Esc]取消　[Ctrl+V]貼上", Palette.Of(DfColor.DarkGray));
    }

    private void Append(string text)
    {
        value += UiText.Printable(text);
        if (value.Length > spec.MaxLength) value = value[..spec.MaxLength];
        Draw();
    }

    private static string ClipboardText()
    {
        try
        {
            if (!OpenClipboard(IntPtr.Zero)) return "";
            try
            {
                var handle = GetClipboardData(CF_UNICODETEXT);
                if (handle == IntPtr.Zero) return "";
                var ptr = GlobalLock(handle);
                if (ptr == IntPtr.Zero) return "";
                try { return Marshal.PtrToStringUni(ptr) ?? ""; }
                finally { GlobalUnlock(handle); }
            }
            finally { CloseClipboard(); }
        }
        catch { return ""; }
    }

    // 放好位置之後叫：候選字開在輸入框下面
    public void Begin() => TextInput.Start(Position.X + 2 * FontSize.X, Position.Y + 3 * FontSize.Y, FontSize.Y);

    public void Press(Keyboard k)
    {
        var typed = TextInput.Take(out var busy);
        if (typed != "") Append(typed);
        if (busy) return;
        if (k.IsKeyPressed(Keys.Escape)) { cancel(); return; }
        if (k.IsKeyPressed(Keys.Enter)) { spec.Done(value.Trim()); return; }
        if (k.IsKeyPressed(Keys.Back) && value.Length > 0)
        {
            value = value[..^1];
            Draw();
            return;
        }
        var ctrl = k.IsKeyDown(Keys.LeftControl) || k.IsKeyDown(Keys.RightControl);
        if (ctrl && k.IsKeyPressed(Keys.V)) Append(ClipboardText());
    }
}
