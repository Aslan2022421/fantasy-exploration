using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Settings = FantasyExploration.Engine.Settings;

namespace FantasyExploration.Game;

// 整個畫面（版面見 Layout）：視窗疊在地圖上，一次只開一個。
// 按鍵在 GameScreen.Keys.cs，查看與選格子在 GameScreen.Picking.cs，選項與改按鍵在 SettingsMenus.cs。
// 滑鼠照 Qud 的預設綁定：左鍵是智慧使用（點自己等一回合、點旁邊攻擊或使用、點別處走過去），
// 右鍵開動作選單，Ctrl＋右鍵先選那一格的哪一樣東西，Shift＋右鍵查看，Ctrl＋左鍵強制攻擊（旁邊直接打，遠的走過去），
// Shift＋左鍵強制移動。瞄準時左鍵射擊、右鍵取消。T 投擲裝備在投擲武器格的東西（瞄準畫面跟弓箭共用）
internal sealed partial class GameScreen : ScreenObject
{
    // 命中符號留多久（Qud 的粒子壽命 10 格）：要比連續出手的間隔短，不然前後兩個接在一起會一直閃
    // 用實際時間算：畫面卡住時遊戲會連續補算好幾格，用格數算的話符號還沒畫出來就過期了
    private const long MarkTime = 160;
    // 敲出礦時閃多久：接著敲下一下也還看得到
    private const long FindTime = 600;

    private readonly MapView map;
    private readonly TopBar top;
    private readonly BottomBar bottom;
    private readonly SidePanel side;
    private readonly ButtonBar buttons;
    private readonly CharacterSheet sheet;
    private readonly PlaceMenus places;
    private readonly IFont mapFont, uiFont;
    private readonly Layout layout;
    private ListWindow? list;
    private TradeWindow? trade;
    private GearWindow? gear;
    private readonly Point sheetSize;
    private ActionMenu? menu;
    private NumberWindow? number;
    private TextWindow? text;
    // 開局配點還沒選好（選好才開始玩，這時候關遊戲不存檔）
    private AttributeWindow? building;
    public bool Building => building != null;
    // 自動動作（等待、休息、走路…）：每隔一段時間跑一回合，畫面跟著重畫
    private TimeSpan autoClock;
    // Shift＋Enter 之後要先選走到哪一側
    private bool edgePending;
    // 中斷的位置閃紅框：閃一小段時間（約一秒），每 250 毫秒換一次亮暗
    private long alertUntil;
    private bool alertPhase;
    private long marksUntil, findsUntil;
    private readonly FloatingNumbers floats;
    // 傷害數字是在哪一區飄的，換區就收掉
    private string floatZone = "";
    private (int x, int y)? aim;
    private string? aimText;
    private GameObject? aimTarget;
    // 瞄準的是投擲（T）還是射擊（F）；瞄準畫面共用
    private bool aimThrow;
    private bool forcePending;
    private bool deathOpen;

    private readonly App app;
    private readonly Settings settings;
    private readonly SettingsMenus menus;
    private readonly GameState game;
    // 按住方向鍵會連發：走一步之後有新的敵人出現，就不再理會這次按住的，放開再按才走
    private bool holdStopped;

    // 關遊戲、回主選單時存這一局；放棄了的不存
    public GameState Game => game;
    public bool Ended { get; private set; }

    public GameScreen(App app, GameState start, bool fresh)
    {
        this.app = app;
        game = start;
        settings = app.Settings;
        game.Options = settings.Options;
        var l = layout = app.Layout;
        (mapFont, uiFont) = (app.Fonts.Icons, app.Fonts.Ui);
        menus = new SettingsMenus(settings, app.SettingsPath, OpenList, OpenMenu, Redraw, () => game.Log.Add("設定沒有存成。"));
        var host = new MenuHost(() => game, OpenList, CloseWindows, Redraw, AskNumber, AskText, OpenTrade, OpenGear, menus.Save,
            new Point(Math.Min(150, l.Window.X / l.TextCell.X), Math.Min(36, (l.BottomY - l.PanelY) / l.Row)));
        sheetSize = host.SheetSize;
        places = new PlaceMenus(host, WalkToPlace, LookAt, OpenActions, StartPick) { PickFrom = (prompt, x, y, done) => StartPickAt(prompt, x, y, done, PickLimit.Explored), OpenCrafting = () => sheet!.Open(CharacterSheet.CraftPage), WriteDiary = () => sheet!.WriteDiary() };
        sheet = new CharacterSheet(host, places.Start);
        top = Add(new TopBar(uiFont, mapFont, l), 0, 0);
        map = Add(new MapView(app.Fonts.Map, l, DrawBottom, ClickMap, RightClickMap, Zoom), l.MapX, l.MapY);
        floats = new FloatingNumbers(uiFont, l, map);
        Children.Add(floats);
        bottom = Add(new BottomBar(uiFont, l, FromButton(() => places.ShowEffects(game.Player)), FromButton(() => Run("Target")), id => KeyOf(id)()), 0, l.BottomY);
        side = Add(new SidePanel(uiFont, mapFont, l, o => FromButton(() => OpenActions(places.ActionsOf(o)))()), l.PanelX, l.PanelY);
        // 按鈕一排圖示（照 Qud 的 PlayerStatusBar.ClickButton），順序跟 buttons_36x44 一樣
        buttons = Add(new ButtonBar(app.Fonts.Buttons, uiFont, l,
            new("選單", KeyOf("Menu"), FromButton(OpenMenu)),
            new("小地圖", null, FromButton(() => Toggle(o => o.ShowMiniMap = !o.ShowMiniMap)), () => game.Options.ShowMiniMap),
            new("附近物品", null, FromButton(() => Toggle(o => o.ShowNearby = !o.ShowNearby)), () => game.Options.ShowNearby),
            new("查看", KeyOf("Look"), FromButton(() => Run("Look"))),
            new("等待、休息", KeyOf("WaitMenu"), FromButton(() => Run("WaitMenu"))),
            new("角色", KeyOf("Character"), FromButton(() => Run("Character"))),
            new("重要地點", KeyOf("Points"), FromButton(() => Run("Points"))),
            new("世界地圖", null, FromButton(MapButton)),
            new("自動探索", KeyOf("Explore"), FromButton(() => Run("Explore"))),
            new("下樓", KeyOf("GoDown"), FromButton(() => Run("GoDown"))),
            new("上樓", KeyOf("GoUp"), FromButton(() => Run("GoUp")))), l.PanelX + (l.PanelW - Layout.Buttons * Layout.ButtonW * l.K) / 2, l.Row);
        AddEdgeArrows(l);
        AddTestButton(l);
        UseKeyboard = true;
        game.NewJournalEntries();
        Redraw();
        if (fresh) ChooseAttributes();
    }

    // 開新的一局：先配屬性，按開始才套上去
    private void ChooseAttributes()
    {
        building = Add(new AttributeWindow(uiFont, layout.TextCell, build =>
        {
            Children.Remove(building!);
            building = null;
            game.Begin(build);
            Redraw();
        }, app.Leave), (layout.MapW - AttributeWindow.Cols * layout.TextCell.X) / 2, layout.MapY + (layout.MapH - AttributeWindow.Rows * layout.Row) / 2);
    }

    // 右欄的小地圖、附近物品開關：跟選項是同一個，一起存起來
    private void Toggle(Action<GameOptions> change)
    {
        change(settings.Options);
        menus.Save();
        Redraw();
    }

    // 地圖四邊正中央各一個箭頭，滑鼠靠過去才出現：點了走到那一側。上下有空白處就放在地圖外面
    private void AddEdgeArrows(Layout l)
    {
        void Arrow(string glyph, int dx, int dy, int px, int py) =>
            Add(new EdgeArrow(uiFont, l.TextCell, glyph, FromButton(() => { game.StartWalkEdge(dx, dy); Redraw(); })), px, py);
        int cx = l.MapX + (l.MapW - EdgeArrow.Cols * l.TextCell.X) / 2, cy = l.MapY + (l.MapH - l.Row) / 2, w = EdgeArrow.Cols * l.TextCell.X;
        var gap = l.MapY - l.PanelY >= l.Row;
        Arrow("↑", 0, -1, cx, gap ? l.MapY - l.Row : l.MapY);
        Arrow("↓", 0, 1, cx, gap ? l.MapY + l.MapH : l.MapY + l.MapH - l.Row);
        Arrow("←", -1, 0, l.MapX, cy);
        Arrow("→", 1, 0, l.MapX + l.MapW - w, cy);
    }

    // 這個指令現在綁在哪個鍵（改過按鍵也跟著變）
    private Func<string> KeyOf(string id) => () => settings.Keys.Of(id) is { Count: > 0 } keys ? keys[0].Label : "";

    private T Add<T>(T c, int px, int py) where T : ScreenSurface
    {
        c.UsePixelPositioning = true;
        c.Position = new Point(px, py);
        Children.Add(c);
        return c;
    }

    private void Redraw()
    {
        if (game.PlayerDead && !deathOpen) ShowDeath();
        map.AlertCell = game.InterruptCell;
        map.AlertOn = alertPhase;
        if (game.Marks.Count > 0)
        {
            map.Marks = game.Marks.ToList();
            game.Marks.Clear();
            marksUntil = Environment.TickCount64 + MarkTime;
        }
        if (game.TakeFinds() is { Count: > 0 } finds)
        {
            map.Finds = finds;
            findsUntil = Environment.TickCount64 + FindTime;
        }
        if (floatZone != game.Zone.Id) { floats.Clear(); floatZone = game.Zone.Id; }
        if (game.Options.FloatingDamage)
        {
            foreach (var h in game.Hurts) floats.Add(h);
            foreach (var f in game.Floats) floats.AddFloat(f);
        }
        game.Hurts.Clear();
        game.Floats.Clear();
        map.Draw(game);
        top.Draw(game);
        side.Draw(game);
        buttons.Draw();
        DrawBottom();
    }

    private void DrawBottom() => bottom.Draw(game, aimText ?? (map.LookCell != null ? LookHelp : pickCell != null ? $"{pickPrompt}　[Enter]確認 [F1]{(locked ? "解鎖" : "鎖定")} [Esc]取消"
        : forcePending ? "強制攻擊：選方向　[Esc]取消"
        : edgePending ? "走到哪一側？　[Esc]取消"
        : game.AutoRunning ? game.AutoProgress : map.HoverText(game)), aimTarget);

    // ---- 瞄準與射擊：先對著目前的目標（沒有就是最近的敵人），方向鍵移動目標，F、空白鍵或 Enter 射出去 ----

    // ---- 自動走路：交給引擎（GameState.StartWalkTo），一次走一格，中斷規則跟等待共用 ----

    private void StartWalk(int x, int y)
    {
        StopAuto();
        game.StartWalkTo(x, y);
        Redraw();
    }

    // 走到選的地點；人會走動，所以跟著他走，到旁邊就用（說話）。已經在旁邊就直接用
    private void WalkToPlace(GameObject o)
    {
        StopAuto();
        game.StartWalkTo(o.X, o.Y, o.IsCreature ? o : null);
        if (game.TakeAutoUseTarget() is { } use) places.UseReached(use);
        Redraw();
    }

    public override void Update(TimeSpan delta)
    {
        base.Update(delta);
        if (GameHost.Instance.Keyboard.KeysDown.Count == 0) holdStopped = false;
        // 等手上的視窗（例如跟村長的對話）關掉才跳
        if (game.LevelUps.Count > 0 && !AnyWindow && !deathOpen && aim == null && !forcePending) ShowLevelUps();
        if (game.ReputationNotes.Count > 0 && !AnyWindow && !deathOpen && aim == null && !forcePending) ShowReputation();
        if (game.CompanionDeaths.Count > 0 && !AnyWindow && !deathOpen && aim == null && !forcePending) ShowCompanionDeaths();
        // 日誌多記了東西：寫記在哪一頁
        if (!AnyWindow && !deathOpen && aim == null && !forcePending && !edgePending && game.NewJournalEntries() is { Count: > 0 } learned && game.Options.PopupJournal)
        {
            StopAuto();
            OpenList(new WindowSpec("日誌", new List<ListRow> { new(null, "繼續", "空白鍵、Enter", CloseWindows), new(null, "看日誌", "", () => sheet.Open(CharacterSheet.JournalPage)) })
                { Text = string.Join("\n", learned), Confirm = CloseWindows });
            Redraw();
        }
        // 生命掉到門檻以下：跳警告視窗（有選項就跳的現在跳）
        if (game.LowHpWarningPending && !game.PlayerDead && !AnyWindow && !deathOpen && aim == null && !forcePending && !edgePending)
        {
            game.ClearLowHpWarning();
            StopAuto();
            var hp = game.Player.GetStat(Stats.Hitpoints)!;
            OpenList(new WindowSpec("生命危險", new List<ListRow>
            {
                new(null, "我知道了", "空白鍵、Enter", CloseWindows),
            })
            {
                Text = $"你的生命剩下 {hp.Value}／{hp.BaseValue}（{hp.Value * 100 / hp.BaseValue}%），不到 {game.Options.LowHpWarningPercent}%。",
                Confirm = CloseWindows,
            });
            Redraw();
        }
        // 變得太累
        if (game.Warnings.Count > 0 && !game.PlayerDead && !AnyWindow && !deathOpen && aim == null && !forcePending && !edgePending)
        {
            var (title, warning) = game.TakeWarning();
            StopAuto();
            OpenList(new WindowSpec(title, new List<ListRow> { new(null, "我知道了", "空白鍵、Enter", CloseWindows) }) { Text = warning, Confirm = CloseWindows });
        }
        // 存檔失敗：跳視窗（照 Qud 的 SaveGameError）
        if (game.SaveFailed && !AnyWindow && !deathOpen && aim == null && !forcePending && !edgePending)
        {
            game.SaveFailed = false;
            StopAuto();
            OpenList(new WindowSpec("存檔失敗", new List<ListRow> { new(null, "我知道了", "空白鍵、Enter", CloseWindows) })
                { Text = "存檔時出了錯，沒有存成。上一次的存檔還在。", Confirm = CloseWindows });
        }
        if (map.Marks.Count > 0 && Environment.TickCount64 >= marksUntil)
        {
            map.Marks = new();
            map.Draw(game);
        }
        if (map.Finds.Count > 0 && Environment.TickCount64 >= findsUntil)
        {
            map.Finds = new();
            map.Draw(game);
        }
        var phase = (int)(Environment.TickCount64 % 1000 * MapView.EffectPhases / 1000);
        if (phase != map.EffectPhase)
        {
            map.EffectPhase = phase;
            if (MapView.HasEffectMarks(game)) map.Draw(game);
        }
        var gasPhase = (int)(Environment.TickCount64 % 1000 * Gas.Glyphs.Length / 1000);
        if (gasPhase != map.GasPhase)
        {
            map.GasPhase = gasPhase;
            if (game.Zone.AnyGas(game.Visible)) map.Draw(game);
        }
        var alt = GameHost.Instance.Keyboard.IsKeyDown(Keys.LeftAlt) || GameHost.Instance.Keyboard.IsKeyDown(Keys.RightAlt);
        if (alt != map.Overlay)
        {
            map.Overlay = alt;
            map.Draw(game);
        }
        if (game.AutoRunning)
        {
            var stepMs = game.AutoStepMs;
            autoClock += delta;
            if (stepMs == 0 || autoClock >= TimeSpan.FromMilliseconds(stepMs))
            {
                autoClock = TimeSpan.Zero;
                game.TickAuto();
                if (game.InterruptCell != null) { alertUntil = Environment.TickCount64 + 1000; alertPhase = true; }
                // 走到能用的東西旁邊了：直接用（開箱、說話這些要開視窗的由這裡做）
                if (game.TakeAutoUseTarget() is { } use) places.UseReached(use);
                AfterAction();
            }
            return;
        }
        autoClock = TimeSpan.Zero;
        // 紅框還在閃：亮暗輪替，時間到就收掉
        if (game.InterruptCell != null)
        {
            var now = Environment.TickCount64;
            if (now >= alertUntil) { game.ClearInterruptCell(); map.AlertCell = null; map.Draw(game); }
            else if ((now / 250) % 2 == 0 != alertPhase)
            {
                alertPhase = !alertPhase;
                map.AlertOn = alertPhase;
                map.Draw(game);
            }
        }
    }

    // 冒險者做完一件事：重畫。這次沒有打鬥就把上次的命中符號收掉，免得角色走開了符號還留在原地
    private void AfterAction()
    {
        if (game.Marks.Count == 0)
            map.Marks = new();
        Redraw();
        if (game.Discovery != null && !AnyWindow) AskDiscovery();
        if (game.AskDig != null && !AnyWindow) AskDig();
        if (game.AskJump != null && !AnyWindow) AskJump();
    }
}
