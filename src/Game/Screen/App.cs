using FantasyExploration.Engine;
using SadConsole;
using Settings = FantasyExploration.Engine.Settings;

namespace FantasyExploration.Game;

// 畫面用的字型：Icons 給圖示與小地圖，Map 給主地圖，Ui 是中文介面，Buttons 是按鈕的圖示，Title 是主選單的大字
internal sealed record Fonts(IFont Icons, IFont Map, IFont Ui, IFont Buttons, IFont Title);

// 主選單與遊戲畫面之間怎麼換；玩的是哪一局、存在哪裡
internal sealed class App(Fonts fonts, Layout layout, Settings settings, string settingsPath, string saves)
{
    // 正在玩的那一局；在主選單時是 null
    private GameScreen? playing;

    public Fonts Fonts => fonts;
    public Layout Layout => layout;
    public Settings Settings => settings;
    public string SettingsPath => settingsPath;
    public string Saves => saves;
    // 測試模式的存檔另外放，不跟平常的混在一起
    public string TestSaves => Path.Combine(saves, "test");

    public IScreenObject Title() => Show(new TitleScreen(this));

    // 開新的世界，先配點；另開一份存檔，不動別的角色
    public void NewGame()
    {
        playing = new GameScreen(this, new GameState(Environment.TickCount) { SavePath = SaveGame.NewSlot(saves, DateTime.Now) }, fresh: true);
        Show(playing);
    }

    // 開新的測試世界：用預設配點，直接開始
    public void NewTest()
    {
        var game = new GameState(Environment.TickCount);
        game.Begin(new AttributeBuild());
        Test(game);
    }

    // 把一份存檔複製成測試用的，原本那一份不動；讀不了就回傳原因
    public string? CopyToTest(string path)
    {
        if (Read(path) is not { } game) return Unreadable;
        Test(game);
        return null;
    }

    private void Test(GameState game)
    {
        game.StartTesting();
        game.SavePath = SaveGame.NewSlot(TestSaves, DateTime.Now);
        playing = new GameScreen(this, game, fresh: false);
        Show(playing);
        // 一開始就存一份，死了也回得到主選單的清單裡
        SaveCurrent();
    }

    // 測試模式的存取點：把現在另存一份
    public void KeepPoint()
    {
        if (playing?.Game is not { PlayerDead: false, SavePath: { } path } game) return;
        try { SaveGame.Save(game, SaveGame.NewPoint(path, DateTime.Now)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { game.SaveFailed = true; }
    }

    // 回到那一刻，之後照樣存在同一份存檔；讀不了就回傳原因
    public string? BackTo(string point)
    {
        if (playing?.Game.SavePath is not { } path || Read(point) is not { } game) return Unreadable;
        game.SavePath = path;
        game.TestShuffle(Environment.TickCount);
        playing = new GameScreen(this, game, fresh: false);
        Show(playing);
        return null;
    }

    private const string Unreadable = "這份存檔讀不了。檔案還在，沒有動它。";

    private static GameState? Read(string path)
    {
        try { return SaveGame.Load(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or KeyNotFoundException or FormatException or InvalidOperationException) { return null; }
    }

    // 接著玩那一份；讀不了就回傳原因
    public string? Continue(string path)
    {
        if (Read(path) is not { } game) return Unreadable;
        game.SavePath = path;
        // 先留備份；備份不成（磁碟滿了、檔案被佔住）照樣開始玩
        try { SaveGame.RollBackups(path, settings.Options.Backups); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { game.SaveFailed = true; }
        playing = new GameScreen(this, game, fresh: false);
        Show(playing);
        return null;
    }

    // 離開這一局，回主選單。死了的、還沒配好點的不存；存不成就留在遊戲裡（畫面會跳存檔失敗）
    public void Leave()
    {
        if (!SaveCurrent()) return;
        playing = null;
        Title();
    }

    public bool SaveCurrent()
    {
        if (playing is not { Building: false, Game: { PlayerDead: false, SavePath: { } path } game } || playing.Ended) return true;
        try
        {
            SaveGame.Save(game, path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            game.SaveFailed = true;
            return false;
        }
    }

    public static void Quit() => GameHost.Instance.Stop();

    private static IScreenObject Show(IScreenObject screen)
    {
        GameHost.Instance.Screen = screen;
        screen.IsFocused = true;
        return screen;
    }
}
