using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 測試視窗（規格見 design/plan/test-mode.md）：只有測試的局打得開，右上的按鈕或 F12。做什麼都在引擎的 GameState.Testing
internal sealed partial class GameScreen
{
    private static readonly string[] TestPages = { "去哪裡", "叫出東西", "作弊開關" };
    private const int GoPage = 0, SpawnPage = 1, SwitchPage = 2;
    private const int MostSpawned = 30, MostGiven = 999;

    // 每一頁、每一種清單停在哪一列；上次找的字
    private readonly ListPlace[] testPages = { new(), new(), new() };
    private readonly Dictionary<string, ListPlace> testLists = new();
    private readonly Dictionary<bool, string> testSearch = new() { [true] = "", [false] = "" };

    private void AddTestButton(Layout l)
    {
        if (game.IsTest) Add(new TestButton(uiFont, l.TextCell, FromButton(() => OpenTesting(GoPage))), l.MapW - TestButton.Cols * l.TextCell.X, l.Row);
    }

    private void OpenTesting(int page) => OpenList(new WindowSpec("", page switch { GoPage => GoRows(), SpawnPage => SpawnRows(), _ => SwitchRows() })
    {
        Tabs = TestPages, Tab = page, OnTab = OpenTesting, Place = testPages[page], MinRows = 9, Keys = new[] { (Keys.F12, (Action)CloseWindows) },
    });

    private void OpenTestList(string title, List<ListRow> rows, Action back) => OpenList(new WindowSpec(title, rows)
        { Back = back, Place = testLists.TryGetValue(title, out var place) ? place : testLists[title] = new ListPlace() });

    // 做完關掉視窗，回到地圖
    private void DoTest(Action act)
    {
        CloseWindows();
        act();
        AfterAction();
    }

    // ---- 去哪裡 ----

    private List<ListRow> GoRows()
    {
        void Back() => OpenTesting(GoPage);
        ListRow Places(string name, Func<List<TestPlace>> places) => new(null, name, "", () =>
            OpenTestList(name, places().Select(p => new ListRow(null, p.Name, p.Detail, () => DoTest(() => game.TestGoTo(p.WX, p.WY)))).ToList(), Back));
        var rows = new List<ListRow>
        {
            new(null, "地形", "", () => OpenTestList("地形", game.TestLands().Select(l =>
                new ListRow(null, l.Name, l.Exists ? "" : "這個世界沒有", l.Exists ? () => DoTest(() => game.TestGoToLand(l.Land)) : null, Dim: !l.Exists)).ToList(), Back)),
            new(null, "開局村", "", () => DoTest(() => game.TestGoTo(game.TestHome.WX, game.TestHome.WY))),
            Places("聚落", game.TestTowns), Places("據點", game.TestLairs), Places("遺跡", game.TestRuins),
            new(null, "地下第幾層", "", () => AskNumber(new NumberSpec("到這裡的地下第幾層？", ZoneManager.MaxZ - Zone.SurfaceZ, Math.Max(0, game.Zone.Depth) + 1,
                n => DoTest(() => game.TestGoToDepth(n)), Back))),
        };
        if (!game.OnWorldMap && game.Zone.Depth != 0) rows.Add(new ListRow(null, "回到地表", "", () => DoTest(() => game.TestGoToDepth(0))));
        rows.Add(new ListRow(null, "打開整張世界地圖", "", () => DoTest(game.TestReveal)));
        return rows;
    }

    // ---- 叫出東西 ----

    private List<ListRow> SpawnRows() => new()
    {
        new(null, "生物，放在旁邊", "", () => AskKind(true)),
        new(null, "物品，放進背包", "", () => AskKind(false)),
    };

    private void AskKind(bool creatures) => AskText(new TextSpec($"找哪一種{(creatures ? "生物" : "物品")}？留空列出全部", testSearch[creatures], 20, found =>
    {
        // 換了找的字，清單從頭開始
        if (found != testSearch[creatures]) testLists.Remove(KindTitle(creatures));
        testSearch[creatures] = found;
        ListKinds(creatures);
    }, () => OpenTesting(SpawnPage)));

    private static string KindTitle(bool creatures) => creatures ? "生物" : "物品";

    private void ListKinds(bool creatures)
    {
        var rows = GameState.TestKinds(creatures, testSearch[creatures]).Select(k => new ListRow(k.Icon, k.Name, k.Detail, () => AskNumber(creatures
            ? new NumberSpec($"放幾隻{k.Name}？", MostSpawned, 1, n => DoTest(() => game.TestSpawn(k.Blueprint, n)), () => ListKinds(creatures))
            // 物品常常一次要好幾種，拿完回到清單
            : new NumberSpec($"拿幾個{k.Name}？", MostGiven, 1, n => { game.TestGive(k.Blueprint, n); Redraw(); ListKinds(creatures); }, () => ListKinds(creatures))))).ToList();
        if (rows.Count == 0) rows.Add(new ListRow(null, $"沒有叫「{testSearch[creatures]}」的", "", null, Dim: true));
        OpenTestList(KindTitle(creatures), rows, () => AskKind(creatures));
    }

    // ---- 作弊開關 ----

    private List<ListRow> SwitchRows() => GameState.TestSwitches.Select(s => new ListRow(null, $"{s.Name}：{(game.IsOn(s) ? "開" : "關")}", s.Help, () =>
    {
        game.Toggle(s);
        Redraw();
        OpenTesting(SwitchPage);
    }, Tint: Palette.Of(game.IsOn(s) ? DfColor.LightGreen : DfColor.LightGray))).ToList();
}

// 測試的局右上多出來的按鈕，兩行高，蓋在長條的右端
internal sealed class TestButton : Console
{
    public const int Cols = 6;
    private static readonly Color Face = new(70, 50, 10), Hot = new(120, 90, 20);
    private readonly Action press;
    private bool hot;

    public TestButton(IFont font, Point cell, Action press) : base(Cols, 2)
    {
        this.press = press;
        Font = font;
        FontSize = cell;
        Draw();
    }

    private void Draw()
    {
        for (var y = 0; y < 2; y++) UiText.FillRow(this, y, 0, Cols, hot ? Hot : Face);
        UiText.Print(this, 1, 0, "測試", Color.White);
        UiText.Print(this, 1, 1, "F12", Color.White);
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (state.IsOnScreenObject != hot) { hot = state.IsOnScreenObject; Draw(); }
        if (!hot) return base.ProcessMouse(state);
        if (state.Mouse.LeftClicked) press();
        return true;
    }
}
