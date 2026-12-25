using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;

namespace FantasyExploration.Game;

// 角色面板最上面一排分頁：畫在哪、點到哪一頁、翻頁鍵
internal static class SheetTabs
{
    private const int Left = 2, Row = 2, Gap = 2;

    // 回傳畫到第幾欄
    public static int Draw(ISurface s, string[] tabs, int now, int row = Row)
    {
        var x = Left;
        for (var i = 0; i < tabs.Length; i++)
            x += UiText.Print(s, x, row, tabs[i], Palette.Of(i == now ? DfColor.Yellow : DfColor.DarkGray)) + Gap;
        return x;
    }

    public static int? At(string[] tabs, int x)
    {
        var left = Left;
        for (var i = 0; i < tabs.Length; i++)
        {
            var w = UiText.Width(tabs[i]);
            if (x >= left && x < left + w) return i;
            left += w + Gap;
        }
        return null;
    }

    // 照 Qud 的 Page Left、Page Right：Q、Num 7、Home 往前，E、Num 9、End 往後
    public static int Flip(Keyboard k)
    {
        if (k.IsKeyDown(Keys.LeftControl) || k.IsKeyDown(Keys.RightControl)) return 0;
        if (k.IsKeyPressed(Keys.Q) || k.IsKeyPressed(Keys.Home) || NumPadKeys.Pressed(k, Keys.NumPad7)) return -1;
        return k.IsKeyPressed(Keys.E) || k.IsKeyPressed(Keys.End) || NumPadKeys.Pressed(k, Keys.NumPad9) ? 1 : 0;
    }
}
