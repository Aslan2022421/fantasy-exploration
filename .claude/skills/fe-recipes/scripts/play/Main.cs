using FantasyExploration.Engine;
using FantasyExploration.Game;
using SadConsole;
using SadConsole.Configuration;

// 用法：Play.exe <種子> <圖片資料夾>。載入的東西跟 src/Game/Program.cs 一樣，那邊加了新的資料夾這裡也要加
System.Console.OutputEncoding = System.Text.Encoding.UTF8;
var (seed, output) = (int.Parse(args[0]), args[1]);
var root = new DirectoryInfo(AppContext.BaseDirectory);
while (!File.Exists(Path.Combine(root!.FullName, "FantasyExploration.sln"))) root = root.Parent;
string Data(string name) => Path.Combine(root.FullName, "data", name);
var fonts = Path.Combine(root.FullName, "assets", "fonts", "sadconsole");
UiText.Load(Path.Combine(fonts, "ui_zh_wide.txt"));
Cp437.Load(Path.Combine(root.FullName, "assets", "glyphs", "cp437", "cp437.txt"));
GameObjectFactory.LoadDirectory(Data("blueprints"));
Factions.LoadDirectory(Data("factions"));
Races.LoadDirectory(Data("races"));
Names.LoadDirectory(Data("names"));
Speech.LoadDirectory(Data("dialogue"));
Populations.LoadDirectory(Data("populations"));
Liquid.LoadDirectory(Data("liquids"));
WorldCards.LoadDirectory(Data("world"));
Recipes.LoadDirectory(Data("recipes"));
CookbookRecipes.LoadDirectory(Data("recipes"));

// 設定與存檔都放在圖片資料夾，不碰使用者的
var layout = Layout.Pick(1920, 1000);
IEnumerator<int>? play = null;
var wait = 5;
SadConsole.Game.Create(new Builder()
    .ConfigureFonts((f, _) =>
    {
        f.UseCustomFont(Path.Combine(fonts, "cp437_8x8.font"));
        f.AddExtraFonts(Path.Combine(fonts, "ui_zh_9x22.font"), Path.Combine(fonts, "cp437_18x22.font"), Path.Combine(fonts, "cp437_20x30.font"), Path.Combine(fonts, "buttons_36x44.font"));
    })
    .SetWindowSizeInPixels(layout.Window.X, layout.Window.Y)
    .SetStartingScreen(host =>
    {
        SadConsole.Game.Instance.MonoGameInstance.Window.Position = new Microsoft.Xna.Framework.Point(-6000, -6000);
        var app = new App(new Fonts(host.Fonts["cp437_18x22"], host.Fonts[layout.MapFont], host.Fonts["ui_zh_9x22"], host.Fonts["buttons_36x44"], host.Fonts["cp437_20x30"]),
            layout, new FantasyExploration.Engine.Settings(), Path.Combine(output, "settings.json"), Path.Combine(output, "saves"));
        play = Scenario.Run(new Driver(app, layout, output), seed).GetEnumerator();
        return new ScreenObject();
    }));
SadConsole.Game.Instance.FrameRender += (_, _) =>
{
    if (--wait > 0) return;
    try
    {
        if (play!.MoveNext()) { wait = play.Current; return; }
        Driver.Say("走完了");
    }
    catch (Exception e) { Driver.Say((e.InnerException ?? e).ToString()); }
    System.Console.Out.Flush();
    System.Diagnostics.Process.GetCurrentProcess().Kill();
};
SadConsole.Game.Instance.Run();
