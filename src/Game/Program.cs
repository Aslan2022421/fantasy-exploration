using System.Runtime.InteropServices;
using FantasyExploration.Engine;
using FantasyExploration.Game;
using SadConsole;
using SadConsole.Configuration;

// 遊戲入口：載入地圖字型（CP437 8×8）與中文介面字型，照螢幕實際像素挑放大倍數（見 Layout）
Settings.WindowTitle = "Fantasy Exploration";

var baseDir = AppContext.BaseDirectory;
var fontDir = Path.Combine(baseDir, "assets", "fonts", "sadconsole");
UiText.Load(Path.Combine(fontDir, "ui_zh_wide.txt"));
Cp437.Load(Path.Combine(baseDir, "assets", "glyphs", "cp437", "cp437.txt"));
GameObjectFactory.LoadDirectory(Path.Combine(baseDir, "data", "blueprints"));

// 存檔放在 exe 旁邊的 saves 資料夾：開遊戲接著上次玩，關遊戲自動存；讀不了（版本不同、壞掉、上次已經死了）就開新的一局
var savePath = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath)!, "saves", "save.json");
GameState start;
try { start = SaveGame.Load(savePath) ?? new GameState(Environment.TickCount); }
catch (Exception e) when (e is IOException or System.Text.Json.JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
{
    start = new GameState(Environment.TickCount);
}

var layout = Layout.Pick(Screen.Metric(0), Screen.Metric(1));
GameScreen? screen = null;

Builder config = new Builder()
    .ConfigureFonts((f, _) =>
    {
        f.UseCustomFont(Path.Combine(fontDir, "cp437_8x8.font"));
        f.AddExtraFonts(Path.Combine(fontDir, "ui_zh_6x12.font"));
    })
    .SetWindowSizeInPixels(layout.Window.X, layout.Window.Y)
    .SetStartingScreen(host => screen = new GameScreen(host.Fonts["cp437_8x8"], host.Fonts["ui_zh_6x12"], layout, start))
    .IsStartingScreenFocused(true);

SadConsole.Game.Create(config);
SadConsole.Game.Instance.Run();
SadConsole.Game.Instance.Dispose();
if (screen != null) SaveGame.Save(screen.Game, savePath);

internal static class Screen
{
    // 0＝螢幕寬、1＝螢幕高；程式宣告了自己處理顯示縮放（app.manifest），拿到的是實際像素
    [DllImport("user32.dll", EntryPoint = "GetSystemMetrics")]
    public static extern int Metric(int index);
}
