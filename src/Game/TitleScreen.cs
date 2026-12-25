using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 主選單（照 Qud 的 MainMenu）：繼續、新遊戲、紀錄、選項、製作名單、離開；字母照 Qud（C、N、H、O），Esc 是離開。
// 繼續列出每個角色的存檔（SaveManagement），紀錄列出結束過的局（HighScoresScreen），都可以按 Delete 刪，刪前先問
internal sealed class TitleScreen : ScreenObject
{
    private const string Name = "Fantasy Exploration";
    private readonly App app;
    private readonly SettingsMenus menus;
    private readonly ListPlace savePlace = new(), recordPlace = new();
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
            new(' ', "製作名單", OpenCredits), new(' ', "離開", AskQuit),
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
        Open(new WindowSpec("繼續", saves.Select(s => new ListRow(null, SaveName(s), $"{(s.Problem == "" ? $"{s.Turns} 回合　" : "")}{s.When:yyyy-MM-dd HH:mm} 存檔", () => Load(s), Dim: s.Problem != "")
        {
            Delete = () => AskDelete("刪除存檔", $"真的要刪掉這個角色的存檔嗎？刪掉就沒有了。\n{SaveName(s)}", () => SaveGame.DeleteSlot(s.Path), OpenSaves),
        }).ToList()) { Back = Main, Place = savePlace });
    }

    private static string SaveName(SaveInfo s) => s.Problem != "" ? $"讀不了（{s.Problem}）" : $"等級 {s.Level}　{s.Place}";

    private void Load(SaveInfo s)
    {
        if ((s.Problem != "" ? $"這份存檔讀不了（{s.Problem}）。" : app.Continue(s.Path)) is { } why) Open(Notice("繼續", why, OpenSaves));
    }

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

    // ---- 製作名單：CREDITS.md 給玩家看的部分 ----

    private void OpenCredits() => Open(new WindowSpec("製作名單", Credits.Rows(Path.Combine(AppContext.BaseDirectory, "CREDITS.md"))) { Back = Main });

    public override bool ProcessKeyboard(Keyboard k)
    {
        if (menus.Capturing) { if (GameScreen.ChordOf(k) is { } chord) menus.Capture(chord); }
        else if (list is { } open) open.Press(k);
        else menu?.Press(k);
        return true;
    }
}
