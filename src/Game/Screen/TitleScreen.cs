using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 主選單（照 Qud 的 MainMenu）：繼續、新遊戲、紀錄、選項、離開；字母照 Qud（C、N、H、O），Esc 是離開。另外加了測試模式（T）。
// 繼續列出每個角色的存檔（SaveManagement），紀錄列出結束過的局（HighScoresScreen），都可以按 Delete 刪，刪前先問
internal sealed class TitleScreen : ScreenObject
{
    private const string Name = "Fantasy Exploration";
    private readonly App app;
    private readonly SettingsMenus menus;
    private readonly ListPlace savePlace = new(), recordPlace = new(), testPlace = new(), copyPlace = new();
    private ActionMenu? menu;
    private ListWindow? list;

    public TitleScreen(App app)
    {
        this.app = app;
        menus = new SettingsMenus(app.Settings, app.SettingsPath, Open, Main, () => { },
            () => Open(Notice("選項", "設定沒有存成。", Main)));
        var l = app.Layout;
        var cell = new Point(l.K * 40, l.K * 60);
        var title = new Console(Name.Length, 1) { Font = app.Fonts.Title, FontSize = cell, UseMouse = false, UsePixelPositioning = true };
        for (var i = 0; i < Name.Length; i++) title.SetGlyph(i, 0, Name[i], Palette.Of(DfColor.Yellow));
        title.Position = new Point((l.Window.X - Name.Length * cell.X) / 2, l.Window.Y / 5);
        Children.Add(title);
        UseKeyboard = true;
        Main();
    }

    private static WindowSpec Notice(string title, string text, Action back) =>
        new(title, new List<ListRow> { new(null, "我知道了", "空白鍵、Enter", back) }) { Text = text, Confirm = back, Back = back };

    private void Clear()
    {
        if (menu != null) Children.Remove(menu);
        if (list != null) Children.Remove(list);
        (menu, list) = (null, null);
    }

    private void Main()
    {
        Clear();
        var items = new List<ActionItem>
        {
            new('N', "新遊戲", app.NewGame), new('H', "紀錄", OpenRecords), new('O', "選項", menus.OpenOptions),
            new('T', "測試模式", OpenTests),
            new(' ', "離開", AskQuit),
        };
        // 沒有存檔就沒有「繼續」
        if (SaveGame.Slots(app.Saves).Count > 0) items.Insert(0, new('C', "繼續", OpenSaves));
        menu = new ActionMenu(app.Fonts.Ui, app.Fonts.Icons, app.Layout.TextCell, new ActionSpec("主選單", null, items, (0, 0)), AskQuit);
        Place(menu);
    }

    private void Open(WindowSpec spec)
    {
        Clear();
        list = new ListWindow(app.Fonts.Ui, app.Fonts.Icons, app.Layout.TextCell, spec, spec.Back ?? Main);
        Place(list);
    }

    // 左右置中，放在標題下面
    private void Place(Console window)
    {
        window.UsePixelPositioning = true;
        var l = app.Layout;
        window.Position = new Point((l.Window.X - window.Width * l.TextCell.X) / 2, Math.Min(l.Window.Y * 2 / 5, l.Window.Y - window.Height * l.Row));
        Children.Add(window);
    }

    private void AskQuit() => Open(WindowSpec.YesNo("離開", "真的要離開遊戲嗎？", App.Quit, Main));

    // ---- 繼續：每個角色一列，剛存的在前 ----

    private void OpenSaves()
    {
        var saves = SaveGame.Slots(app.Saves);
        if (saves.Count == 0) { Main(); return; }
        Open(new WindowSpec("繼續", saves.Select(s => SaveRow(s, OpenSaves)).ToList()) { Back = Main, Place = savePlace });
    }

    // 一份存檔一列：選了接著玩，Delete 刪掉；做完或讀不了回到 back
    private ListRow SaveRow(SaveInfo s, Action back) => new(null, SaveName(s), SaveWhen(s), () => Try(s, app.Continue, back), Dim: s.Problem != "")
    {
        Delete = () => AskDelete("刪除存檔", $"真的要刪掉這個角色的存檔嗎？刪掉就沒有了。\n{SaveName(s)}", () => SaveGame.DeleteSlot(s.Path), back),
    };

    private static string SaveWhen(SaveInfo s) => $"{(s.Problem == "" ? $"{s.Turns} 回合　" : "")}{s.When:yyyy-MM-dd HH:mm} 存檔";

    private static string SaveName(SaveInfo s) => s.Problem != "" ? $"讀不了（{s.Problem}）" : $"等級 {s.Level}　{s.Place}";

    private void Try(SaveInfo s, Func<string, string?> open, Action back)
    {
        if ((s.Problem != "" ? $"這份存檔讀不了（{s.Problem}）。" : open(s.Path)) is { } why) Open(Notice("讀取存檔", why, back));
    }

    // ---- 測試模式：開新的、複製平常的存檔，或接著用之前的測試存檔 ----

    private void OpenTests()
    {
        var rows = new List<ListRow> { new(null, "開新的測試世界", "", app.NewTest) };
        if (SaveGame.Slots(app.Saves).Count > 0) rows.Add(new ListRow(null, "複製現有的存檔來測試", "", OpenCopies));
        var tests = SaveGame.Slots(app.TestSaves);
        if (tests.Count > 0) rows.Add(new ListRow(null, "接著用之前的測試存檔", "", null, Tint: Palette.Of(DfColor.Yellow)));
        rows.AddRange(tests.Select(s => SaveRow(s, OpenTests)));
        Open(new WindowSpec("測試模式", rows) { Back = Main, Place = testPlace });
    }

    private void OpenCopies() => Open(new WindowSpec("複製哪一份存檔？", SaveGame.Slots(app.Saves)
        .Select(s => new ListRow(null, SaveName(s), SaveWhen(s), () => Try(s, app.CopyToTest, OpenCopies), Dim: s.Problem != "")).ToList()) { Text = "原本的存檔不會動到。", Back = OpenTests, Place = copyPlace });

    private void AskDelete(string title, string text, Action delete, Action back) => Open(WindowSpec.YesNo(title, text, () =>
    {
        try { delete(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Open(Notice(title, "檔案被別的程式佔住，沒有刪掉。", back)); return; }
        back();
    }, back, no: true));

    // ---- 紀錄：結束過的局，新的在前 ----

    private void OpenRecords()
    {
        var rows = SaveGame.Deaths(app.Saves).Select(d => new ListRow(null, $"{d.When:yyyy-MM-dd HH:mm}　{CauseOf(d)}", Summary(d), () => OpenRecord(d), Dim: d.Problem != "")
        {
            Delete = () => AskDelete("刪除紀錄", $"真的要刪掉這一筆紀錄嗎？\n{d.When:yyyy-MM-dd HH:mm}　{CauseOf(d)}", () => SaveGame.Delete(d.Path), OpenRecords),
        }).ToList();
        if (rows.Count == 0) rows.Add(new ListRow(null, "還沒有結束過的局", "", null, Dim: true));
        Open(new WindowSpec("紀錄：結束過的局", rows) { Back = Main, Place = recordPlace });
    }

    private static string CauseOf(SaveInfo d) => d.Problem != "" ? $"讀不了（{d.Problem}）" : d.Cause != "" ? d.Cause : "死因沒有記下來";

    private static string Summary(SaveInfo d) => d.Problem != "" ? "" : $"{(d.Level > 0 ? $"等級 {d.Level}　" : "")}{d.Turns} 回合";

    // 一局的結算（照 Qud 的 XRLCore.ConstructScore）
    private void OpenRecord(SaveInfo d)
    {
        if (d.Problem != "") return;
        Open(new WindowSpec(CauseOf(d), Summaries.Rows(d.Chronicle, d.Messages)) { Text = $"{d.Date}，{d.Place}\n{Summary(d)}，結束於 {d.When:yyyy-MM-dd HH:mm}", Back = OpenRecords });
    }

    public override bool ProcessKeyboard(Keyboard k)
    {
        if (menus.Capturing) { if (GameScreen.ChordOf(k) is { } chord) menus.Capture(chord); }
        else if (list is { } open) open.Press(k);
        else menu?.Press(k);
        return true;
    }
}
