using System.Runtime.InteropServices;
using FantasyExploration.Engine;
using FantasyExploration.Game;
using SadConsole;
using SadConsole.Configuration;

// 遊戲入口：載入地圖字型（CP437 8×8）與中文介面字型，照螢幕實際像素挑放大倍數（見 Layout）
SadConsole.Settings.WindowTitle = "Fantasy Exploration";

var baseDir = AppContext.BaseDirectory;
var fontDir = Path.Combine(baseDir, "assets", "fonts", "sadconsole");
UiText.Load(Path.Combine(fontDir, "ui_zh_wide.txt"));
Cp437.Load(Path.Combine(baseDir, "assets", "glyphs", "cp437", "cp437.txt"));
GameObjectFactory.LoadDirectory(Path.Combine(baseDir, "data", "blueprints"));
Factions.LoadDirectory(Path.Combine(baseDir, "data", "factions"));
Races.LoadDirectory(Path.Combine(baseDir, "data", "races"));
Names.LoadDirectory(Path.Combine(baseDir, "data", "names"));
Speech.LoadDirectory(Path.Combine(baseDir, "data", "dialogue"));
Populations.LoadDirectory(Path.Combine(baseDir, "data", "populations"));
Liquid.LoadDirectory(Path.Combine(baseDir, "data", "liquids"));
WorldCards.LoadDirectory(Path.Combine(baseDir, "data", "world"));
Recipes.LoadDirectory(Path.Combine(baseDir, "data", "recipes"));
CookbookRecipes.LoadDirectory(Path.Combine(baseDir, "data", "recipes"));

// 存檔放在 exe 旁邊的 saves 資料夾，設定放在 settings.json
var settings = FantasyExploration.Engine.Settings.Load(FantasyExploration.Engine.Settings.DefaultPath);
TextInput.Prepare();
var layout = Layout.Pick(Screen.Metric(16) - 2 * Screen.Border, Screen.Metric(17) - 2 * Screen.Border);
App? app = null;

Builder config = new Builder()
    .ConfigureFonts((f, _) =>
    {
        f.UseCustomFont(Path.Combine(fontDir, "cp437_8x8.font"));
        f.AddExtraFonts(Path.Combine(fontDir, "ui_zh_9x22.font"), Path.Combine(fontDir, "cp437_18x22.font"),
            Path.Combine(fontDir, "cp437_20x30.font"), Path.Combine(fontDir, "buttons_36x44.font"));
    })
    .SetWindowSizeInPixels(layout.Window.X, layout.Window.Y)
    .SetStartingScreen(host =>
    {
        // 左右置中、標題列貼著桌面上緣，下緣才不會被工作列蓋住
        SadConsole.Game.Instance.MonoGameInstance.Window.Position =
            new Microsoft.Xna.Framework.Point((Screen.Metric(0) - layout.Window.X) / 2, Screen.Metric(4) + Screen.Border);
        TextInput.Attach(SadConsole.Game.Instance.MonoGameInstance.Window);
        app = new App(new Fonts(host.Fonts["cp437_18x22"], host.Fonts[layout.MapFont], host.Fonts["ui_zh_9x22"], host.Fonts["buttons_36x44"], host.Fonts["cp437_20x30"]),
            layout, settings, FantasyExploration.Engine.Settings.DefaultPath, SaveGame.DefaultFolder);
        return app.Title();
    })
    .IsStartingScreenFocused(true);

SadConsole.Game.Create(config);
SadConsole.Game.Instance.Run();
SadConsole.Game.Instance.Dispose();
// 玩到一半關視窗也存檔
app?.SaveCurrent();
// 正常結束會卡在收掉圖形與音效套件的時候，視窗關了程式還留在背景（Environment.Exit 也一樣）；存好檔就直接停掉
System.Diagnostics.Process.GetCurrentProcess().Kill();

internal static class Screen
{
    // 16、17＝扣掉工作列與標題列之後，視窗裡面最大能有多寬、多高；程式宣告了自己處理顯示縮放（app.manifest），拿到的是實際像素
    [DllImport("user32.dll", EntryPoint = "GetSystemMetrics")]
    public static extern int Metric(int index);

    // 視窗外框有多寬（外框加內襯）
    public static int Border => Metric(32) + Metric(92);
}
