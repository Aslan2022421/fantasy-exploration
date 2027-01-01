using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 測試視窗（規格見 design/plan/test-mode.md）：只有測試的局打得開，右上的按鈕或 F12。做什麼都在引擎的 GameState.Testing
internal sealed partial class GameScreen
{
    // 分頁要在關閉按鈕左邊放得下，名字都取短的
    private static readonly string[] TestPages = { "地點", "生成", "冒險者", "時間天氣", "任務聲望", "地圖", "存取點", "作弊" };
    private const int GoPage = 0, SpawnPage = 1, HeroPage = 2, TimePage = 3, QuestPage = 4, MapPage = 5, PointPage = 6, SwitchPage = 7;
    private const int MostSpawned = 30, MostGiven = 999, MostLevels = 50, MostXp = 1_000_000, MostPoints = 99, MostDays = 400, MostTurns = 500;

    // 每一頁、每一種清單停在哪一列；上次找的字
    private readonly ListPlace[] testPages = TestPages.Select(_ => new ListPlace()).ToArray();
    private readonly Dictionary<string, ListPlace> testLists = new();
    private readonly Dictionary<bool, string> testSearch = new() { [true] = "", [false] = "" };

    private void AddTestButton(Layout l)
    {
        if (game.IsTest) Add(new TestButton(uiFont, l.TextCell, FromButton(() => OpenTesting(GoPage))), l.MapW - TestButton.Cols * l.TextCell.X, l.Row);
    }

    private void OpenTesting(int page) => OpenList(new WindowSpec("", page switch
    {
        GoPage => GoRows(), SpawnPage => SpawnRows(), HeroPage => HeroRows(), TimePage => TimeRows(), QuestPage => QuestRows(), MapPage => MapRows(), PointPage => PointRows(() => OpenTesting(PointPage)), _ => SwitchRows(),
    })
    {
        Tabs = TestPages, Tab = page, OnTab = OpenTesting, Place = testPages[page], MinRows = 9, Keys = new[] { (Keys.F12, (Action)CloseWindows) },
    });

    private void OpenTestList(string title, List<ListRow> rows, Action back, int helpAt = 0) => OpenList(new WindowSpec(title, rows)
        { Back = back, Place = testLists.TryGetValue(title, out var place) ? place : testLists[title] = new ListPlace(), HelpAt = helpAt });

    // 做完關掉視窗，回到地圖
    private void DoTest(Action act)
    {
        CloseWindows();
        act();
        AfterAction();
    }

    // ---- 地點 ----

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

    // ---- 生成 ----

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

    // ---- 冒險者 ----

    private List<ListRow> HeroRows()
    {
        void Back() => OpenTesting(HeroPage);
        // 問一個數字，做完留在這一頁
        ListRow Ask(string name, string title, int most, int start, Action<int> act) => new(null, name, "", () => AskNumber(new NumberSpec(title, most, start, n =>
        {
            act(n);
            Redraw();
            Back();
        }, Back)));
        return new List<ListRow>
        {
            new(null, "補滿生命，消除疲勞與狀態", "", () => DoTest(game.TestHeal)),
            // 升級會跳視窗寫得到什麼，所以關掉這裡
            new(null, "升級", $"現在 {game.Level} 級", () => AskNumber(new NumberSpec("升幾級？", MostLevels, 1, n => DoTest(() => game.TestLevelUp(n)), Back))),
            new(null, "加經驗", $"現在 {game.Xp}", () => AskNumber(new NumberSpec("加多少經驗？", MostXp, 1000, n => DoTest(() => game.TestAddXp(n)), Back))),
            new(null, "調屬性", "", OpenTestAttributes),
            Ask("加屬性點", "加幾點？", MostPoints, 10, game.TestAddPoints),
            Ask("加錢幣", "加幾枚？", 99_999, 1000, n => game.TestGive("Coin", n)),
            new(null, "學會全部配方與食譜", "", () => { game.TestLearnAll(); Redraw(); Back(); }),
            new(null, "加上狀態", "", () => OpenTestList("加上狀態", GameState.TestConditions.Select(c => new ListRow(null, c.Name, "", () =>
            {
                if (c.Timed) AskNumber(new NumberSpec($"{c.Name}幾回合？", MostTurns, 10, n => DoTest(() => game.TestAfflict(c, n)), Back));
                else DoTest(() => game.TestAfflict(c, 0));
            }) { Help = c.Help }).ToList(), Back, helpAt: 16)),
        };
    }

    private void OpenTestAttributes() => OpenTestList("調屬性", GameState.Attributes.Select(a => new ListRow(null, a.Name, game.Player.GetStat(a.Stat)!.BaseValue.ToString(), () =>
        AskNumber(new NumberSpec($"{a.Name}改成多少？", GameState.MaxAttribute, game.Player.GetStat(a.Stat)!.BaseValue, n =>
        {
            game.TestSetAttribute(a.Stat, n);
            Redraw();
            OpenTestAttributes();
        }, OpenTestAttributes)))).ToList(), () => OpenTesting(HeroPage));

    // ---- 時間與天氣 ----

    private List<ListRow> TimeRows()
    {
        ListRow At(string name, int hour) => new(null, name, $"{hour:00}:00", () => DoTest(() => game.TestGoToHour(hour)));
        ListRow Weather(string name, Sky? sky) => new(null, name, game.TestSky == sky ? "現在" : "", () => DoTest(() => game.TestSetSky(sky)));
        return new List<ListRow>
        {
            At("天亮", 6), At("中午", 12), At("傍晚", 18), At("睡覺時間", 22), At("半夜", 0),
            new(null, "過幾天", "", () => AskNumber(new NumberSpec("過幾天？", MostDays, 1, n => DoTest(() => game.TestPassTime((long)n * Calendar.TurnsPerDay)), () => OpenTesting(TimePage)))),
            Weather("下雨", Sky.Rain), Weather("下大雪", Sky.Snow), Weather("放晴", Sky.Clear), Weather("照原本的天氣", null),
        };
    }

    // ---- 存取點 ----

    private List<SaveInfo> TestPoints => game.SavePath is { } path ? SaveGame.Points(path) : new();

    // 一個存取點一列，選了回到那一刻，Delete 刪掉；again 是重開這一頁
    private List<ListRow> PointRows(Action again)
    {
        var rows = TestPoints.Select(p => new ListRow(null, p.Problem != "" ? $"讀不了（{p.Problem}）" : $"等級 {p.Level}　{p.Place}", $"{p.Date}　{p.When:HH:mm:ss} 記的", () =>
        {
            if (app.BackTo(p.Path) is { } why) OpenList(new WindowSpec("存取點", new List<ListRow> { new(null, "我知道了", "空白鍵、Enter", again) }) { Text = why, Confirm = again, Back = again });
        }, Dim: p.Problem != "") { Delete = () => { SaveGame.Delete(p.Path); again(); } }).ToList();
        if (!game.PlayerDead) rows.Insert(0, new ListRow(null, "記住現在", "", () => { app.KeepPoint(); again(); }));
        return rows;
    }

    // 死了之後：挑一個回去；不挑就回到「你死了」
    private void OpenPointsAfterDeath() => OpenList(new WindowSpec("回到存取點", PointRows(OpenPointsAfterDeath)) { Back = () => { deathOpen = false; Redraw(); } });

    // ---- 作弊 ----

    private ListRow SwitchRow(TestSwitch s, Action toggle, int page) => new(null, $"{s.Name}：{(game.IsOn(s) ? "開" : "關")}", s.Help, () =>
    {
        toggle();
        Redraw();
        OpenTesting(page);
    }, Tint: Palette.Of(game.IsOn(s) ? DfColor.LightGreen : DfColor.LightGray));

    private List<ListRow> SwitchRows() => GameState.TestSwitches.Select(s => SwitchRow(s, () => game.Toggle(s), SwitchPage)).ToList();

    // ---- 任務聲望 ----

    private List<ListRow> QuestRows()
    {
        void Back() => OpenTesting(QuestPage);
        var held = game.TestQuests;
        return new List<ListRow>
        {
            new(null, "接一件委託", "要在聚落裡", () => OpenTestList("接一件委託", GameState.TestQuestKinds.Select(k =>
                new ListRow(null, k.Name, "", () => DoTest(() => game.TestTakeQuest(k.Word)))).ToList(), Back)),
            new(null, "手上的委託", $"{held.Count} 件", held.Count == 0 ? null : OpenHeldQuests, Dim: held.Count == 0),
            new(null, "調聲望", "", () => OpenTestList("調聲望", game.KnownFactions.Select(f =>
                new ListRow(null, game.FactionName(f), $"{GameState.AttitudeText(game.ReputationWith(f))}　{game.ReputationWith(f)}", () => OpenReputation(f))).ToList(), Back)),
        };
    }

    private void OpenHeldQuests() => OpenTestList("手上的委託", game.TestQuests.Select(q => new ListRow(null, q.Title, game.StatusOf(q), () =>
        OpenList(new WindowSpec(q.Title, new List<ListRow>
        {
            new(null, q.IsDelivery ? $"去找收件人{q.Receiver}" : $"去找託的人{q.Giver}", "", () => DoTest(() => game.TestGoToPerson(q))),
            new(null, q.IsDelivery ? "把要送的東西拿回身上" : "做到可以回報", "", () => DoTest(() => game.TestMakeReady(q))),
            new(null, "直接完成，拿報酬", "", () => DoTest(() => game.TestFinishQuest(q))),
        }) { Text = q.Text, Back = OpenHeldQuests }))).ToList(), () => OpenTesting(QuestPage));

    private void OpenReputation(string faction) => OpenList(new WindowSpec(game.FactionName(faction), GameState.TestReputations.Select(v =>
        new ListRow(null, GameState.AttitudeText(v), v.ToString(), () => DoTest(() => game.TestSetReputation(faction, v)))).ToList()) { Back = () => OpenTesting(QuestPage) });

    // ---- 地圖：現在這一區 ----

    private List<ListRow> MapRows() => new()
    {
        SwitchRow(GameState.TestSeeAll, game.TestToggleSight, MapPage),
        new(null, "清掉敵人", "", () => DoTest(game.TestClearFoes)),
        new(null, "植物全部變熟", "", () => DoTest(game.TestRipen)),
        new(null, "重新生成這一區", "換一批樹、生物、東西", () => DoTest(() => game.TestRegenerate())),
    };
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
