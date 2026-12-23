using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Settings = FantasyExploration.Engine.Settings;

namespace FantasyExploration.Game;

// 整個畫面（版面見 Layout）：視窗疊在地圖上，一次只開一個。
// 按鍵在 GameScreen.Keys.cs，查看與選格子在 GameScreen.Picking.cs，選項與改按鍵在 GameScreen.Settings.cs。
// 滑鼠照 Qud 的預設綁定：左鍵是智慧使用（點自己等一回合、點旁邊攻擊或使用、點別處走過去），
// 右鍵開動作選單，Ctrl＋右鍵先選那一格的哪一樣東西，Shift＋右鍵查看，Ctrl＋左鍵強制攻擊（旁邊直接打，遠的走過去），
// Shift＋左鍵強制移動。瞄準時左鍵射擊、右鍵取消。T 投擲裝備在投擲武器格的東西（瞄準畫面跟弓箭共用）
internal sealed partial class GameScreen : ScreenObject
{
    // 命中符號留多久（Qud 的粒子壽命 10 格）：要比連續出手的間隔短，不然前後兩個接在一起會一直閃
    // 用實際時間算：畫面卡住時遊戲會連續補算好幾格，用格數算的話符號還沒畫出來就過期了
    private const long MarkTime = 160;

    private readonly MapView map;
    private readonly TopBar top;
    private readonly BottomBar bottom;
    private readonly SidePanel side;
    private readonly GaitWindow gaitWindow;
    private readonly CharacterSheet sheet;
    private readonly PlaceMenus places;
    private readonly IFont mapFont, uiFont;
    private readonly Layout layout;
    private ListWindow? list;
    private TradeWindow? trade;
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
    private long marksUntil;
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

    // 死亡視窗列最後幾則訊息
    private const int LastMessages = 30;
    private GameState game;
    // 按住方向鍵會連發：走一步之後有新的敵人出現，就不再理會這次按住的，放開再按才走
    private bool holdStopped;

    // 關遊戲時存這一局
    public GameState Game => game;

    // mapFont 給圖示、小地圖與世界地圖，bigMapFont 給主地圖
    public GameScreen(IFont mapFont, IFont bigMapFont, IFont uiFont, Layout l, GameState start, bool fresh, Settings settings)
    {
        game = start;
        this.settings = settings;
        game.Options = settings.Options;
        this.mapFont = mapFont;
        this.uiFont = uiFont;
        layout = l;
        var host = new MenuHost(() => game, OpenList, CloseWindows, Redraw, AskNumber, AskText, OpenTrade);
        places = new PlaceMenus(host, StartWalk, LookAt, OpenActions, StartPick);
        sheet = new CharacterSheet(host, places.Start);
        top = Add(new TopBar(uiFont, mapFont, l), 0, 0);
        map = Add(new MapView(bigMapFont, l.MapCell, DrawBottom, ClickMap, RightClickMap), l.MapX, l.MapY);
        floats = new FloatingNumbers(uiFont, l);
        Children.Add(floats);
        bottom = Add(new BottomBar(uiFont, l, FromButton(() => places.ShowEffects(game.Player)), FromButton(() => Run("Target"))), 0, l.BottomY);
        side = Add(new SidePanel(uiFont, mapFont, l, o => FromButton(() => OpenActions(places.ActionsOf(o)))()), l.PanelX, l.PanelY);
        // 按鈕兩排（照 Qud 的 PlayerStatusBar.ClickButton）
        Add(new ButtonBar(uiFont, l, ("選單", FromButton(OpenMenu)), ("地圖", FromButton(MapButton)),
            ("查看", FromButton(() => Run("Look"))), ("角色", FromButton(() => Run("Character"))),
            ("地點", FromButton(() => Run("Points")))), l.PanelX, l.Row);
        Add(new ButtonBar(uiFont, l, ("探索", FromButton(() => Run("Explore"))), ("上", FromButton(() => Run("GoUp"))), ("下", FromButton(() => Run("GoDown"))),
            ("休息", FromButton(() => Run("WaitMenu"))), ("附近", FromButton(() => Toggle(o => o.ShowNearby = !o.ShowNearby))),
            ("小圖", FromButton(() => Toggle(o => o.ShowMiniMap = !o.ShowMiniMap)))), l.PanelX, 2 * l.Row);
        AddEdgeArrows(l);
        gaitWindow = Add(new GaitWindow(uiFont, l.TextCell, SelectGait, CloseGait),
            (l.MapW - GaitWindow.Cols * l.TextCell.X) / 2, l.MapY + (l.MapH - GaitWindow.Rows * l.Row) / 2);
        gaitWindow.IsVisible = false;
        UseKeyboard = true;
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
        }), (layout.MapW - AttributeWindow.Cols * layout.TextCell.X) / 2, layout.MapY + (layout.MapH - AttributeWindow.Rows * layout.Row) / 2);
    }

    // 右欄的小地圖、附近物品開關：跟選項是同一個，一起存起來
    private void Toggle(Action<GameOptions> change)
    {
        change(settings.Options);
        SaveSettings();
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
        if (floatZone != game.Zone.Id) { floats.Clear(); floatZone = game.Zone.Id; }
        if (game.Options.FloatingDamage) foreach (var h in game.Hurts) floats.Add(h);
        game.Hurts.Clear();
        map.Draw(game);
        top.Draw(game);
        side.Draw(game);
        DrawBottom();
        if (gaitWindow.IsVisible) gaitWindow.Draw(game.Gait);
    }

    private void DrawBottom() => bottom.Draw(game, aimText ?? (map.LookCell != null ? LookHelp : pickCell != null ? $"{pickPrompt}　[Enter]確認 [F1]{(locked ? "解鎖" : "鎖定")} [Esc]取消"
        : forcePending ? "強制攻擊：選方向　[Esc]取消"
        : edgePending ? "走到哪一側？　[Esc]取消"
        : game.AutoRunning ? game.AutoProgress : map.HoverText(game)), aimTarget);

    // ---- 視窗 ----

    private bool AnyWindow => building != null || list != null || menu != null || number != null || text != null || trade != null || gaitWindow.IsVisible;

    // 交易畫面（V4）：跟對話一樣放在地圖中間
    private void OpenTrade(GameObject trader)
    {
        RemoveWindows();
        trade = new TradeWindow(uiFont, layout.TextCell, game, trader, CloseTrade, Redraw);
        Add(trade, (layout.MapW - TradeWindow.Cols * layout.TextCell.X) / 2, layout.MapY + Math.Max(0, (layout.MapH - TradeWindow.Rows * layout.Row) / 2));
    }

    private void CloseTrade()
    {
        RemoveWindows();
        Redraw();
    }

    // 換上一個視窗，放在地圖中間；要讓開某一格時放到另外半邊
    private void OpenList(WindowSpec spec)
    {
        RemoveWindows();
        list = new ListWindow(uiFont, mapFont, layout.TextCell, spec, spec.Back ?? CloseWindows);
        var y = spec.Away is { } a
            ? a.y >= Zone.Height / 2 ? 0 : layout.MapH - list.Height * layout.Row
            : (layout.MapH - list.Height * layout.Row) / 2;
        Add(list, (layout.MapW - ListWindow.Cols * layout.TextCell.X) / 2, layout.MapY + Math.Max(0, y));
    }

    // 動作選單：開在目標那一格旁邊，往畫面中間那一側展開（照 Qud 的 PopupMessage.ShowPopup），不蓋住目標，也不超出地圖區
    private void OpenActions(ActionSpec spec)
    {
        RemoveWindows();
        menu = new ActionMenu(uiFont, mapFont, layout.TextCell, spec, spec.Back ?? CloseWindows);
        int w = menu.Width * layout.TextCell.X, h = menu.Height * layout.Row;
        int cx = layout.MapX + spec.At.x * layout.MapCell.X, cy = layout.MapY + spec.At.y * layout.MapCell.Y;
        int left = Math.Clamp(cx - w, 0, layout.MapW - w), right = Math.Clamp(cx + layout.MapCell.X, 0, layout.MapW - w);
        var y = Math.Clamp(spec.At.y < Zone.Height / 2 ? cy : cy + layout.MapCell.Y - h, layout.PanelY, layout.BottomY - h);
        // 會蓋到冒險者就換到另一邊；兩邊都會蓋到就照原本的
        int px = layout.MapX + game.Player.X * layout.MapCell.X, py = layout.MapY + game.Player.Y * layout.MapCell.Y;
        bool Covers(int x) => px + layout.MapCell.X > x && px < x + w && py + layout.MapCell.Y > y && py < y + h;
        var (first, other) = spec.At.x < Zone.Width / 2 ? (right, left) : (left, right);
        Add(menu, Covers(first) && !Covers(other) ? other : first, y);
    }

    private void AskNumber(NumberSpec spec)
    {
        RemoveWindows();
        number = new NumberWindow(uiFont, layout.TextCell, spec, spec.Back ?? CloseWindows);
        Add(number, (layout.MapW - NumberWindow.Cols * layout.TextCell.X) / 2, layout.MapY + (layout.MapH - NumberWindow.Rows * layout.Row) / 2);
    }

    private void AskText(TextSpec spec)
    {
        RemoveWindows();
        text = new TextWindow(uiFont, layout.TextCell, spec, spec.Back ?? CloseWindows);
        Add(text, (layout.MapW - TextWindow.Cols * layout.TextCell.X) / 2, layout.MapY + (layout.MapH - TextWindow.Rows * layout.Row) / 2);
    }

    private void RemoveWindows()
    {
        if (text != null) Children.Remove(text);
        text = null;
        if (number != null) Children.Remove(number);
        number = null;
        if (menu != null) Children.Remove(menu);
        menu = null;
        if (list != null) Children.Remove(list);
        list = null;
        if (trade != null) Children.Remove(trade);
        trade = null;
    }

    private void CloseWindows()
    {
        RemoveWindows();
        // 開著的箱子關上了：拿了別人的東西這時候算
        game.SettleTheft();
        if (map.LookCell == null) return;
        map.LookCell = null;
        map.Draw(game);
        DrawBottom();
    }

    // 冒險者死掉：地圖中間開「你死了」視窗，寫死因、日期、等級、活了幾回合，下面列最後 30 則訊息，新的在上
    // （照 Qud 的 XRLCore.ConstructScore）；存檔在引擎裡已經刪掉
    private void ShowDeath()
    {
        deathOpen = true;
        forcePending = false;
        pickCell = null;
        if (aim != null) EndAim();
        map.LookCell = null;
        map.Marks = new();
        var rows = new List<ListRow>
        {
            new(null, "開始新的世界", "Enter、R", StartNewWorld),
            new(null, "離開遊戲", "Esc", ExitGame),
            new(null, "", "", null),
            new(null, "最後的訊息（新的在上）", "", null, Tint: Palette.Of(DfColor.Yellow)),
        };
        for (var i = game.Log.Count - 1; i >= Math.Max(0, game.Log.Count - LastMessages); i--)
            rows.AddRange(UiText.WrapLog(game.Log[i], game.ColorsOf(i), ListWindow.Cols - 4).Select(l => new ListRow(null, l.Text, "", null, Colors: l.Colors)));
        OpenList(new WindowSpec("你死了", rows)
        {
            Text = $"{game.DeathCause}\n{game.Now.Year} 年 {game.Now.DateText} {game.Now.TimeText}，等級 {game.Level}，活了 {game.TurnsSurvived} 回合",
            Back = ExitGame,
        });
    }

    // 升級：寫每一級得到什麼；有屬性點可以直接去角色頁花
    private void ShowLevelUps()
    {
        StopAuto();
        var text = string.Join("\n", game.LevelUps.Select(u => $"升到 {u.Level} 級：{string.Join("、", u.Gains)}"));
        game.LevelUps.Clear();
        var rows = new List<ListRow>();
        if (game.AttributePoints > 0) rows.Add(new ListRow(null, "去花屬性點", "", () => sheet.Open(CharacterSheet.StatusPage)));
        rows.Add(new ListRow(null, "繼續", "空白鍵、Enter", CloseWindows));
        OpenList(new WindowSpec("你升級了！", rows) { Text = text, Confirm = CloseWindows });
    }

    // 聲望變動（照 Qud 的 Reputation.Modify）：寫加減多少、現在幾分，跨級再寫新態度
    private void ShowReputation()
    {
        StopAuto();
        var lines = game.ReputationNotes.SelectMany(game.Describe).ToList();
        game.ReputationNotes.Clear();
        OpenList(new WindowSpec("聲望", new List<ListRow> { new(null, "繼續", "空白鍵、Enter", CloseWindows) }) { Text = string.Join("\n", lines), Confirm = CloseWindows });
    }

    private void StartNewWorld()
    {
        var savePath = game.SavePath;
        deathOpen = false;
        RemoveWindows();
        forcePending = false;
        pickCell = null;
        if (aim != null) EndAim();
        map.LookCell = null;
        map.Overlay = false;
        map.Marks = new();
        floats.Clear();
        game = new GameState(Environment.TickCount) { SavePath = savePath, Options = settings.Options };
        Redraw();
        ChooseAttributes();
    }

    private static void ExitGame() => GameHost.Instance.Stop();

    // 停下自動動作（滑鼠操作或按鈕時）；正在做的話寫停下與原因
    private void StopAuto()
    {
        if (game.AutoRunning) game.InterruptAuto("你做了別的事");
    }

    // 按鈕跟按鍵做一樣的事：先停下自動走路、關掉開著的視窗。死掉、瞄準、選攻擊方向時按鈕沒有反應
    private Action FromButton(Action act) => () =>
    {
        if (Building || deathOpen || aim != null || forcePending || edgePending || pickCell != null) return;
        StopAuto();
        CloseGait();
        CloseWindows();
        act();
    };

    // 離開時自動存檔（見 Program）；先問一次
    private void OpenMenu() => OpenList(new WindowSpec("選單", new List<ListRow>
    {
        new(null, "繼續", "Esc", CloseWindows),
        new(null, "選項", "", OpenOptions),
        new(null, "改按鍵", "", OpenKeys),
        new(null, "遊戲資訊", "", OpenInfo),
        new(null, "存檔並離開遊戲", "", ConfirmExit),
        new(null, "放棄這個角色", "", ConfirmAbandon),
    }));

    // 放棄這個角色（照 Qud 的系統選單）：先問一次，答是就開新的世界、重新配點
    private void ConfirmAbandon() => OpenList(new WindowSpec("放棄這個角色", new List<ListRow>
    {
        new(null, "是", "", () => { game.Abandon(); StartNewWorld(); }),
        new(null, "否", "Esc", CloseWindows),
    }) { Text = "真的要放棄這個角色嗎？這個角色不能再接著玩，會直接開始新的世界。", Back = CloseWindows });

    // 存檔並離開遊戲前先問一次
    private void ConfirmExit() => OpenList(new WindowSpec("離開遊戲", new List<ListRow>
    {
        new(null, "是", "", ExitGame),
        new(null, "否", "Esc", CloseWindows),
    }) { Text = "要存檔並離開遊戲嗎？", Back = CloseWindows });

    private void MapButton()
    {
        if (game.OnWorldMap) game.LeaveWorldMap();
        else if (game.Zone.Z == Zone.SurfaceZ) { AskWorldMap(); return; }
        else game.Log.Add("要回到地表才能看世界地圖。");
        AfterAction();
    }

    // 去世界地圖：選項開著就先問一次
    private void AskWorldMap()
    {
        void Go() { CloseWindows(); game.EnterWorldMap(); AfterAction(); }
        if (game.Options.AskBeforeWorldMap) AskYesNo("世界地圖", "要去世界地圖嗎？", Go, CloseWindows);
        else Go();
    }

    // 在世界地圖上經過還不知道的地方：問要不要去看看
    private void AskDiscovery() => OpenList(new WindowSpec("發現", new List<ListRow>
    {
        new(null, "去看看", "", () => { CloseWindows(); game.AnswerDiscovery(true); AfterAction(); }),
        new(null, "繼續趕路", "", () => { CloseWindows(); game.AnswerDiscovery(false); }),
    }) { Text = "你發現了一座村莊。要去看看嗎？", Back = () => { CloseWindows(); game.AnswerDiscovery(false); } });

    // 走向別人的牆：先問要不要挖
    private void AskDig() => OpenList(new WindowSpec("挖牆", new List<ListRow>
    {
        new(null, "是", "", () => { CloseWindows(); game.AnswerDig(true); AfterAction(); }),
        new(null, "否", "Esc", () => { CloseWindows(); game.AnswerDig(false); }),
    }) { Text = "這是別人的牆，被看到會惹上麻煩。真的要挖嗎？", Back = () => { CloseWindows(); game.AnswerDig(false); } });

    // 走進會掉很深的坑洞：先問
    private void AskJump() => OpenList(new WindowSpec("坑洞", new List<ListRow>
    {
        new(null, "是", "", () => { CloseWindows(); game.AnswerJump(true); AfterAction(); }),
        new(null, "否", "Esc", () => { CloseWindows(); game.AnswerJump(false); }),
    }) { Text = "看起來會掉很深。真的要跳下去嗎？", Back = () => { CloseWindows(); game.AnswerJump(false); } });

    private void OpenGait()
    {
        gaitWindow.IsVisible = true;
        gaitWindow.Draw(game.Gait);
    }

    private void CloseGait() => gaitWindow.IsVisible = false;

    private void SelectGait(Gait g)
    {
        game.SetGait(g);
        Redraw();
    }

    // ---- 查看與滑鼠 ----

    // 智慧使用：點自己等一回合；點旁邊的格子，有敵對生物就攻擊，有門、箱子、會說話的人就用它，其他走過去（看得到敵人時只走一步）
    private void SmartUse(int x, int y)
    {
        StopAuto();
        if (x == game.Player.X && y == game.Player.Y)
        {
            game.Wait();
            AfterAction();
            return;
        }
        int dx = x - game.Player.X, dy = y - game.Player.Y;
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == 1)
        {
            if (game.IsHostile(game.Zone.CreatureAt(x, y)))
            {
                game.PlayerStep(dx, dy);
                AfterAction();
                return;
            }
            if (game.OnWorldMap) { game.PlayerStep(dx, dy); AfterAction(); return; }
            if (places.UseAt(x, y)) { AfterAction(); return; }
        }
        // 遠處能用的東西：走過去，到了旁邊就用它（引擎走到旁邊會把東西交給這裡）
        // 只看知道的：沒看過的格子、看不到的生物不算；要站在上面才能用的（樓梯）走過去就停，不自動上下樓
        var usable = !game.Seen[x, y] ? null : game.Zone.ObjectsAt(x, y)
            .FirstOrDefault(o => o != game.Player && !o.IsDead && (!o.IsCreature || game.Visible[x, y]) && game.UseOf(o) is { Reach: > 0 });
        game.WalkOrStep(x, y, usable);
        AfterAction();
    }

    private void RightClickMap(int x, int y, bool ctrl, bool shift)
    {
        if (game.PlayerDead || Building) return;
        if (aim != null) { EndAim(); Redraw(); return; }
        if (pickCell != null) { CancelPick(); Redraw(); return; }
        // 動作選單或查看開著時，右鍵點別格就換成那一格的選單；其他視窗開著時不動
        if (map.LookCell != null || menu != null) CloseWindows();
        if (AnyWindow) return;
        StopAuto();
        if (shift) { LookAt(x, y); return; }
        if ((ctrl ? places.Everything(x, y) : places.Actions(x, y)) is not { } spec) return;
        OpenActions(spec);
    }

    private void ClickMap(int x, int y, bool ctrl, bool shift)
    {
        if (game.PlayerDead || Building) return;
        if (aim != null)
        {
            if (!aimThrow) FireAt(x, y);
            else if ((x, y) == (game.Player.X, game.Player.Y)) AskThrowSelf((x, y));
            else FinishThrow((x, y));
            return;
        }
        if (pickCell != null) { FinishPick(x, y); return; }
        if (map.LookCell != null || menu != null) { CloseWindows(); return; }
        if (AnyWindow) return;
        // Ctrl＋左鍵強制攻擊（照 Qud）：旁邊直接打，遠的走過去；查看改用 Shift＋右鍵或 L
        if (ctrl) { ForceAttackCellAt(x, y); return; }
        if (shift) { ForceMove(x, y); return; }
        SmartUse(x, y);
    }

    private void ForceAttackCellAt(int x, int y)
    {
        StopAuto();
        game.ForceAttackCell(x, y);
        AfterAction();
    }

    // Shift＋左鍵強制移動：旁邊就走一步（不會變成使用），遠處走過去（看得到敵人時只走一步）
    private void ForceMove(int x, int y)
    {
        StopAuto();
        int dx = x - game.Player.X, dy = y - game.Player.Y;
        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == 1)
        {
            game.PlayerStep(dx, dy);
            AfterAction();
            return;
        }
        game.WalkOrStep(x, y);
        AfterAction();
    }

    // ---- 瞄準與射擊：先對著目前的目標（沒有就是最近的敵人），方向鍵移動目標，F、空白鍵或 Enter 射出去 ----

    // R：裝上別種箭（T3）；沒裝備遠程武器就寫一句
    private void Reload()
    {
        if (game.MissileWeaponObject is not { } bow)
        {
            game.Log.Add("你沒有裝備遠程武器。");
            Redraw();
            return;
        }
        places.Reload(bow);
    }

    private void StartAim()
    {
        aimThrow = false;
        if (game.CannotFire() is { } why) { game.Log.Add(why); Redraw(); return; }
        var foe = game.DefaultAimTarget;
        SetAim(foe?.X ?? game.Player.X, foe?.Y ?? game.Player.Y);
    }

    // 查看時按 F：直接瞄準那一格
    private void StartAimAt(int x, int y)
    {
        StartAim();
        if (aim != null) SetAim(x, y);
    }

    // 投擲（T）：瞄準畫面跟弓箭共用，預設對著目前的目標
    private void StartThrowAim()
    {
        aimThrow = true;
        if (game.CannotThrow() is { } why) { aimThrow = false; game.Log.Add(why); Redraw(); return; }
        var foe = game.DefaultAimTarget;
        SetAim(foe?.X ?? game.Player.X, foe?.Y ?? game.Player.Y);
    }

    private void SetAim(int x, int y)
    {
        aim = (Math.Clamp(x, 0, Zone.Width - 1), Math.Clamp(y, 0, Zone.Height - 1));
        var (line, target, percent) = aimThrow ? game.AimThrow(aim.Value.x, aim.Value.y) : game.Aim(aim.Value.x, aim.Value.y);
        map.AimLine = line;
        map.AimCell = aim;
        aimTarget = target;
        aimText = (target != null ? $"命中率 {percent}%" : aimThrow ? "投擲" : "瞄準")
            + $" [{(aimThrow ? "T]投擲" : "F]射擊")} [M]標記 [F1]{(locked ? "解鎖" : "鎖定")} [Esc]取消";
        map.Draw(game);
        DrawBottom();
    }

    private void EndAim()
    {
        aim = null;
        aimText = null;
        aimTarget = null;
        aimThrow = false;
        map.AimLine = new();
        map.AimCell = null;
    }

    private void FireAt(int x, int y)
    {
        EndAim();
        game.Fire(x, y);
        AfterAction();
    }

    private void PressAiming(Keyboard k, (int x, int y) at)
    {
        if (k.IsKeyPressed(Keys.Escape)) { EndAim(); Redraw(); }
        // 照 Qud：再按一次 F（投擲是 T），或確認鍵（空白鍵、Enter）
        else if (aimThrow && (k.IsKeyPressed(Keys.T) || k.IsKeyPressed(Keys.Space) || k.IsKeyPressed(Keys.Enter)))
        {
            // 丟自己先問
            if (at == (game.Player.X, game.Player.Y)) AskThrowSelf(at);
            else FinishThrow(at);
        }
        else if (!aimThrow && (k.IsKeyPressed(Keys.F) || k.IsKeyPressed(Keys.Space) || k.IsKeyPressed(Keys.Enter))) FireAt(at.x, at.y);
        // Num 5 或句號瞄準自己、M 把那一格的生物標成目標、F1 鎖定（Commands.xml 的 Targeting）
        else if (NumPadKeys.Pressed(k, Keys.NumPad5) || k.IsKeyPressed(Keys.OemPeriod)) SetAim(game.Player.X, game.Player.Y);
        else if (k.IsKeyPressed(Keys.M)) { if (aimTarget != null && aimTarget != game.Player) game.SetTarget(aimTarget); DrawBottom(); }
        else if (k.IsKeyPressed(Keys.F1)) { locked = !locked; SetAim(at.x, at.y); }
        else if (Direction(k) is { } d) { var to = MoveCursor(at, d); SetAim(to.x, to.y); }
    }

    private void FinishThrow((int x, int y) at)
    {
        if (ConfirmImportantThrow(() => { EndAim(); game.Throw(at.x, at.y); AfterAction(); })) return;
        EndAim();
        game.Throw(at.x, at.y);
        AfterAction();
    }

    // 標記重要的投擲物丟出去前先問一次（T6）；鍵盤與滑鼠共用
    private bool ConfirmImportantThrow(Action proceed)
    {
        if (game.ThrownWeaponObject is not { IsImportant: true } item) return false;
        OpenList(new WindowSpec("確定嗎", new List<ListRow>
        {
            new(null, "是", "", () => { CloseWindows(); proceed(); }),
            new(null, "否", "Esc", CloseWindows),
        }) { Text = $"{item.BaseName}很重要。真的要丟出去嗎？", Back = CloseWindows });
        return true;
    }

    // 瞄準自己要投擲：先問一次，答否就回到瞄準
    private void AskThrowSelf((int x, int y) at) => OpenList(new WindowSpec("丟自己", new List<ListRow>
    {
        new(null, "是", "", () =>
        {
            CloseWindows();
            if (ConfirmImportantThrow(() => { EndAim(); game.Throw(at.x, at.y); AfterAction(); })) return;
            EndAim();
            game.Throw(at.x, at.y);
            AfterAction();
        }),
        new(null, "否", "Esc", CloseWindows),
    }) { Text = "要把投擲武器丟向自己嗎？", Back = CloseWindows });

    // ---- 自動走路：交給引擎（GameState.StartWalkTo），一次走一格，中斷規則跟等待共用 ----

    private void StartWalk(int x, int y)
    {
        StopAuto();
        game.StartWalkTo(x, y);
        Redraw();
    }

    public override void Update(TimeSpan delta)
    {
        base.Update(delta);
        if (GameHost.Instance.Keyboard.KeysDown.Count == 0) holdStopped = false;
        // 等手上的視窗（例如跟村長的對話）關掉才跳
        if (game.LevelUps.Count > 0 && !AnyWindow && !deathOpen && aim == null && !forcePending) ShowLevelUps();
        if (game.ReputationNotes.Count > 0 && !AnyWindow && !deathOpen && aim == null && !forcePending) ShowReputation();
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
        // 極餓、脫水
        if (game.Warnings.Count > 0 && !game.PlayerDead && !AnyWindow && !deathOpen && aim == null && !forcePending && !edgePending)
        {
            var (title, warning) = game.Warnings.Dequeue();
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
        var phase = (int)(Environment.TickCount64 % 1000 * MapView.EffectPhases / 1000);
        if (phase != map.EffectPhase)
        {
            map.EffectPhase = phase;
            if (MapView.HasEffectMarks(game)) map.Draw(game);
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
                if (game.TakeAutoUseTarget() is { } use) places.UseAt(use.X, use.Y);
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

    // 開始等幾回合，重畫（不能開始時引擎已經寫了原因）
    private void StartWait(int turns)
    {
        game.StartWait(turns);
        Redraw();
    }

    // 等待選單（Ctrl＋`）：1、20、100、N 回合、休息到回滿、休息到天亮
    private void OpenWaitMenu() => OpenList(new WindowSpec("等待", new List<ListRow>
    {
        new(null, "等 1 回合", "", () => { CloseWindows(); game.Wait(); AfterAction(); }),
        new(null, "等 20 回合", "", () => { CloseWindows(); StartWait(20); }),
        new(null, "等 100 回合", "", () => { CloseWindows(); StartWait(100); }),
        new(null, "等 N 回合", "", () => AskWaitN()),
        new(null, "休息到回滿", "", () => { CloseWindows(); game.StartRest(); Redraw(); }),
        new(null, "休息到天亮", "", () => { CloseWindows(); game.StartRestToDay(); Redraw(); }),
        game.CanResume
            ? new(null, "繼續剛才的事", game.ResumeText, () =>
            {
                CloseWindows();
                game.ResumePaused();
                // 已經在要用的東西旁邊就直接用
                if (game.TakeAutoUseTarget() is { } use) places.UseAt(use.X, use.Y);
                Redraw();
            })
            : new(null, "繼續剛才的事", "沒有被打斷的事", null, Dim: true),
    }));

    // 問要等幾回合；預設上一次輸入的數字
    private void AskWaitN() => AskNumber(new NumberSpec("要等幾回合？", 10000, game.LastWaitCount, n =>
    {
        CloseWindows();
        StartWait(n);
    }));

    // < 或 Num -：站在上樓梯上就上樓；地表上不在樓梯上就到世界地圖上（在那裡按 > 下來）；
    // 地下不在上樓梯上就問要不要走到最近看過的上樓梯（看不到的寫不知道在哪）
    private void TryGoUp()
    {
        if (game.PlayerDead || game.OnWorldMap) return;
        if (game.Climb(down: false)) { Redraw(); return; }
        if (game.Zone.Z == Zone.SurfaceZ) { AskWorldMap(); return; }
        if (game.StairsHere is { } here && here.HasPart<StairsUp>()) { Redraw(); return; }
        var up = game.Zone.AllObjects()
            .Where(o => o.HasPart<StairsUp>() && game.Seen[o.X, o.Y])
            .MinBy(o => Math.Max(Math.Abs(o.X - game.Player.X), Math.Abs(o.Y - game.Player.Y)));
        if (up == null)
        {
            game.Log.Add("你不知道上樓梯在哪裡。");
            Redraw();
            return;
        }
        AskWalk("上樓", "要走到最近的上樓梯嗎？", up);
    }

    // >：在世界地圖上就下來；站在下樓梯上就下樓；不在下樓梯上就問要不要走到最近看過的下樓梯
    private void TryGoDown()
    {
        if (game.PlayerDead) return;
        if (game.OnWorldMap) { game.LeaveWorldMap(); AfterAction(); return; }
        if (game.Climb(down: true)) { Redraw(); return; }
        if (game.StairsHere is { } here && here.HasPart<StairsDown>()) { Redraw(); return; }
        var down = game.Zone.AllObjects()
            .Where(o => o.HasPart<StairsDown>() && game.Seen[o.X, o.Y])
            .MinBy(o => Math.Max(Math.Abs(o.X - game.Player.X), Math.Abs(o.Y - game.Player.Y)));
        if (down == null)
        {
            game.Log.Add("你不知道下樓梯在哪裡。");
            Redraw();
            return;
        }
        AskWalk("下樓", "要走到最近的下樓梯嗎？", down);
    }

    // 走去樓梯：選項開著就先問
    private void AskWalk(string title, string text, GameObject stairs)
    {
        void Go() { CloseWindows(); StartWalk(stairs.X, stairs.Y); }
        if (game.Options.AskBeforeStairs) AskYesNo(title, text, Go, CloseWindows);
        else Go();
    }
}
