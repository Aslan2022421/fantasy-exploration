using System.Runtime.InteropServices;

namespace FantasyExploration.Game;

// 寫進 Windows 的剪貼簿（讀的在 TextWindow）
internal static class Clipboard
{
    [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] private static extern bool EmptyClipboard();
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr data);
    private const uint UnicodeText = 13;

    public static bool Write(string text)
    {
        if (!OpenClipboard(IntPtr.Zero)) return false;
        try
        {
            EmptyClipboard();
            // 交給剪貼簿之後由 Windows 管，不用自己放掉；沒交成功才要
            var data = Marshal.StringToHGlobalUni(text);
            if (SetClipboardData(UnicodeText, data) != IntPtr.Zero) return true;
            Marshal.FreeHGlobal(data);
            return false;
        }
        finally { CloseClipboard(); }
    }
}
