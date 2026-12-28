using System.Runtime.InteropServices;

namespace FantasyExploration.Game;

// 打字：收 Windows 送來的字，中文輸入法選好的字也從這裡進來。只有輸入框開著時才開輸入法，
// 平常關著，切在中文輸入時一樣能用字母鍵走路
internal static class TextInput
{
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int X, Y, W, H; }

    [DllImport("SDL2.dll")] private static extern void SDL_StartTextInput();
    [DllImport("SDL2.dll")] private static extern void SDL_StopTextInput();
    [DllImport("SDL2.dll")] private static extern void SDL_SetTextInputRect(ref Rect rect);
    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    [DllImport("imm32.dll")] private static extern IntPtr ImmGetContext(IntPtr window);
    [DllImport("imm32.dll")] private static extern bool ImmReleaseContext(IntPtr window, IntPtr context);
    [DllImport("imm32.dll", CharSet = CharSet.Unicode)] private static extern int ImmGetCompositionStringW(IntPtr context, int index, IntPtr buffer, int length);
    private const int CompositionString = 8;

    private static string typed = "";
    private static bool on, wasComposing;

    // 開視窗之前叫：讓 Windows 自己畫正在組的字與候選字（SDL 預設不畫）
    public static void Prepare() => Environment.SetEnvironmentVariable("SDL_IME_SHOW_UI", "1");

    // 遊戲視窗開好之後叫一次
    public static void Attach(Microsoft.Xna.Framework.GameWindow window)
    {
        window.TextInput += (_, e) => Feed(e.Character.ToString());
        SDL_StopTextInput();
    }

    public static void Feed(string text)
    {
        if (on) typed += string.Concat(text.Where(c => !char.IsControl(c)));
    }

    // x、y 是輸入框在視窗裡的位置（點），候選字開在它下面
    public static void Start(int x, int y, int height)
    {
        (on, typed, wasComposing) = (true, "", false);
        var rect = new Rect { X = x, Y = y, W = 1, H = height };
        SDL_SetTextInputRect(ref rect);
        SDL_StartTextInput();
    }

    public static void Stop()
    {
        if (!on) return;
        on = false;
        SDL_StopTextInput();
    }

    // 這一幀打進來的字。busy 是輸入法正在組字或剛選好字，這時的 Enter、Backspace、Esc、方向鍵是給輸入法的，不要理會
    public static string Take(out bool busy)
    {
        var text = typed;
        typed = "";
        var composing = Composing();
        busy = composing || wasComposing;
        wasComposing = composing;
        return text;
    }

    private static bool Composing()
    {
        var window = GetActiveWindow();
        var context = ImmGetContext(window);
        if (context == IntPtr.Zero) return false;
        try { return ImmGetCompositionStringW(context, CompositionString, IntPtr.Zero, 0) > 0; }
        finally { ImmReleaseContext(window, context); }
    }
}
