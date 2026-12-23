using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// 整個畫面（版面見 Layout）：視窗疊在地圖上，一次只開一個。
// 按鍵照 Qud（Commands.xml）：方向鍵走、Ctrl＋方向八方強制攻擊、Ctrl＋Num −／＋ 攻擊樓梯另一頭、
// \ 再選方向強制攻擊、Ctrl＋\ 選一格強制攻擊、F 瞄準再按 F 射擊、空白鍵使用、C 說話、G 撿、L 查看、
// Tab 或 X、E、I、J、Q 角色面板、Ctrl＋E 生效中的效果、Ctrl＋F 聲望、Backspace 重要地點、> 下樓、< 或 Num - 上樓（地表上是世界地圖）、按住 Alt 疊加資訊；
// M 步態照 DF。滑鼠照 Qud 的預設綁定：左鍵是智慧使用（點自己等一回合、點旁邊攻擊或使用、點別處走過去），
// 右鍵開動作選單，Ctrl＋右鍵先選那一格的哪一樣東西，Shift＋右鍵查看，Ctrl＋左鍵強制攻擊（旁邊直接打，遠的走過去），
// Shift＋左鍵強制移動。瞄準時左鍵射擊、右鍵取消。T 投擲裝備在投擲武器格的東西（瞄準畫面跟弓箭共用）
internal sealed class GameScreen : ScreenObject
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
    // 正在地圖上選一格（強制攻擊、挖到哪裡）：選到哪、問什麼、選好了做什麼
    private (int x, int y)? pickCell;
    private string pickPrompt = "";
    private Action<int, int> pickDone = (_, _) => { };
    private bool deathOpen;
    private GameState game;
    // 按住方向鍵會連發：走一步之後有新的敵人出現，就不再理會這次按住的，放開再按才走
    private bool holdStopped;

    // 關遊戲時存這一局
    public GameState Game => game;

    // mapFont 給圖示、小地圖與世界地圖，bigMapFont 給主地圖
    public GameScreen(IFont mapFont, IFont bigMapFont, IFont uiFont, Layout l, GameState start, bool fresh)
    {
        game = start;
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
        bottom = Add(new BottomBar(uiFont, l, FromButton(() => places.ShowEffects(game.Player))), 0, l.BottomY);
        side = Add(new SidePanel(uiFont, mapFont, l, o => FromButton(() => OpenActions(places.ActionsOf(o)))()), l.PanelX, l.PanelY);
        Add(new ButtonBar(uiFont, l, ("選單", FromButton(OpenMenu)), ("地圖", FromButton(MapButton)),
            ("查看", FromButton(() => LookAt(game.Player.X, game.Player.Y))),
            ("角色", FromButton(() => sheet.Open(CharacterSheet.StatusPage))),
            ("地點", FromButton(places.PointsOfInterest))), l.PanelX, l.Row);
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
        foreach (var h in game.Hurts) floats.Add(h);
        game.Hurts.Clear();
        map.Draw(game);
        top.Draw(game);
        side.Draw(game);
        DrawBottom();
        if (gaitWindow.IsVisible) gaitWindow.Draw(game.Gait);
    }

    private void DrawBottom() => bottom.Draw(game, aimText ?? (pickCell != null ? $"{pickPrompt}　方向鍵移動 [Enter]確認 [Esc]取消"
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
    }

    // 冒險者死掉：地圖中間開「你死了」視窗，寫死因與活了幾回合；存檔在引擎裡已經刪掉
    private void ShowDeath()
    {
        deathOpen = true;
        forcePending = false;
        pickCell = null;
        if (aim != null) EndAim();
        map.LookCell = null;
        map.Marks = new();
        OpenList(new WindowSpec("你死了", new List<ListRow>
        {
            new(null, "開始新的世界", "Enter、R", StartNewWorld),
            new(null, "離開遊戲", "Esc", ExitGame),
        }) { Text = $"{game.DeathCause}\n活了 {game.TurnsSurvived} 回合", Back = ExitGame });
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
        game = new GameState(Environment.TickCount) { SavePath = savePath };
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
        else if (game.Zone.Z == Zone.SurfaceZ) game.EnterWorldMap();
        else game.Log.Add("要回到地表才能看世界地圖。");
        AfterAction();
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

    private void LookAt(int x, int y)
    {
        map.LookCell = (Math.Clamp(x, 0, Zone.Width - 1), Math.Clamp(y, 0, Zone.Height - 1));
        map.Draw(game);
        OpenList(places.Look(map.LookCell.Value.x, map.LookCell.Value.y));
    }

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
        if (pickCell != null) { pickCell = null; map.AimCell = null; Redraw(); return; }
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

    // 在地圖上選一格（方向鍵或滑鼠；Enter、空白鍵確認，Esc、右鍵取消）
    private void StartPick(string prompt, Action<int, int> done)
    {
        var foe = game.DefaultAimTarget;
        StartPickAt(prompt, foe?.X ?? game.Player.X, foe?.Y ?? game.Player.Y, done);
    }

    private void StartPickAt(string prompt, int x, int y, Action<int, int> done)
    {
        (pickPrompt, pickDone, pickCell) = (prompt, done, (x, y));
        map.AimLine = new();
        map.AimCell = pickCell;
        map.Draw(game);
        DrawBottom();
    }

    private void FinishPick(int x, int y)
    {
        pickCell = null;
        map.AimCell = null;
        pickDone(x, y);
    }

    private void PressPick(Keyboard k, (int x, int y) fc)
    {
        if (k.IsKeyPressed(Keys.Escape))
        {
            pickCell = null;
            map.AimCell = null;
            Redraw();
        }
        else if (k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Space) || k.IsKeyPressed(Keys.OemPipe) || k.IsKeyPressed(Keys.OemBackslash))
        {
            FinishPick(fc.x, fc.y);
        }
        else if (Direction(k) is { } d)
        {
            fc = (Math.Clamp(fc.x + d.dx, 0, Zone.Width - 1), Math.Clamp(fc.y + d.dy, 0, Zone.Height - 1));
            pickCell = fc;
            map.AimCell = fc;
            map.AimLine = new();
            map.Draw(game);
            DrawBottom();
        }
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
            + (aimThrow ? "　[T]投擲 [Esc]取消" : "　[F]射擊 [Esc]取消");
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
        else if (Direction(k) is { } d) SetAim(at.x + d.dx, at.y + d.dy);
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

    // ---- 鍵盤 ----

    public override bool ProcessKeyboard(Keyboard k)
    {
        if (building is { } attributes) { attributes.Press(k); return true; }
        // 一幀只處理一個動作，按太快多的不排隊
        if (k.KeysPressed.Count > 0 && game.AutoRunning) game.InterruptAuto("你按了鍵");
        if (deathOpen)
        {
            if (k.IsKeyPressed(Keys.R) || k.IsKeyPressed(Keys.Enter)) { StartNewWorld(); return true; }
            if (k.IsKeyPressed(Keys.Escape)) { ExitGame(); return true; }
            list?.Press(k);
            return true;
        }
        if (gaitWindow.IsVisible)
        {
            foreach (var g in Gait.All)
                if (k.IsKeyPressed(Keys.A + (g.Key - 'a'))) SelectGait(g);
            if (k.IsKeyPressed(Keys.Enter) || k.IsKeyPressed(Keys.Escape) || k.IsKeyPressed(Keys.M)) CloseGait();
            return true;
        }
        if (map.LookCell is { } c)
        {
            if (k.IsKeyPressed(Keys.Escape) || k.IsKeyPressed(Keys.L) || k.IsKeyPressed(Keys.Enter)) CloseWindows();
            else if (Direction(k) is { } m) LookAt(c.x + m.dx, c.y + m.dy);
            else list?.Press(k);
            return true;
        }
        if (text is { } input) { input.Press(k); return true; }
        if (number is { } ask) { ask.Press(k); return true; }
        if (menu is { } actions) { actions.Press(k); return true; }
        if (trade is { } shop) { shop.Press(k); return true; }
        if (list is { } open) { open.Press(k); return true; }
        if (aim is { } at) { PressAiming(k, at); return true; }
        if (pickCell is { } fc) { PressPick(k, fc); return true; }
        if (edgePending)
        {
            if (k.IsKeyPressed(Keys.Escape)) edgePending = false;
            else if (Direction(k) is { } e)
            {
                edgePending = false;
                game.StartWalkEdge(e.dx, e.dy);
                AfterAction();
            }
            DrawBottom();
            return true;
        }
        if (forcePending)
        {
            if (k.IsKeyPressed(Keys.Escape)) forcePending = false;
            else if (Direction(k) is { } f)
            {
                forcePending = false;
                game.ForceAttack(f.dx, f.dy);
                AfterAction();
            }
            DrawBottom();
            return true;
        }
        if (game.PlayerDead) return true;
        return PressInGame(k);
    }

    private bool PressInGame(Keyboard k)
    {
        var ctrl = k.IsKeyDown(Keys.LeftControl) || k.IsKeyDown(Keys.RightControl);
        var shift = k.IsKeyDown(Keys.LeftShift) || k.IsKeyDown(Keys.RightShift);
        var alt = k.IsKeyDown(Keys.LeftAlt) || k.IsKeyDown(Keys.RightAlt);
        if (k.IsKeyPressed(Keys.F) && ctrl) sheet.Open(CharacterSheet.ReputationPage);
        else if (k.IsKeyPressed(Keys.E) && ctrl) places.ShowEffects(game.Player);
        // 等待：Shift＋空白等 1；Num . 等 20；Ctrl＋Num . 等 100；` 休息到回滿；Ctrl＋` 開等待選單
        else if (k.IsKeyPressed(Keys.Space) && shift) { game.Wait(); AfterAction(); }
        else if (NumPadKeys.Pressed(k, Keys.Decimal)) { if (ctrl) StartWait(100); else StartWait(20); }
        else if (k.IsKeyPressed(Keys.OemTilde) && ctrl) OpenWaitMenu();
        else if (k.IsKeyPressed(Keys.OemTilde)) { game.StartRest(); Redraw(); }
        // 走到區的邊緣：Shift＋Enter 再選方向；Alt＋方向直接走到那一側，Alt＋Num 5 走到中央（Alt 同時也是疊加資訊）
        else if (k.IsKeyPressed(Keys.Enter) && shift) { edgePending = true; DrawBottom(); }
        else if (alt && NumPadKeys.Pressed(k, Keys.NumPad5)) { game.StartWalkCenter(); Redraw(); }
        else if (alt && Direction(k) is { } e) { StopAuto(); game.StartWalkEdge(e.dx, e.dy); Redraw(); }
        else if (NumPadKeys.Pressed(k, Keys.NumPad0)) { StopAuto(); game.StartExplore(); Redraw(); }
        else if (k.IsKeyPressed(Keys.A) && ctrl) { StopAuto(); game.StartAutoAttack(); Redraw(); }
        // 強制攻擊：Ctrl＋Num −／＋ 攻擊樓梯另一頭；Ctrl＋方向八方強制攻擊那一方向；Ctrl＋\ 選一格
        else if (ctrl && NumPadKeys.Pressed(k, Keys.Subtract)) { StopAuto(); game.ForceAttackStairs(-1); AfterAction(); }
        else if (ctrl && NumPadKeys.Pressed(k, Keys.Add)) { StopAuto(); game.ForceAttackStairs(1); AfterAction(); }
        else if (ctrl && (k.IsKeyPressed(Keys.OemPipe) || k.IsKeyPressed(Keys.OemBackslash))) StartPick("選一格強制攻擊", ForceAttackCellAt);
        else if (ctrl && Direction(k) is { } fa) { StopAuto(); game.ForceAttack(fa.dx, fa.dy); AfterAction(); }
        else if (Direction(k) is { } d)
        {
            if (holdStopped) return true;
            var known = game.VisibleFoes;
            game.PlayerStep(d.dx, d.dy);
            holdStopped = game.VisibleFoes.Except(known).Any();
            AfterAction();
        }
        else if (k.IsKeyPressed(Keys.OemPipe) || k.IsKeyPressed(Keys.OemBackslash)) { forcePending = true; DrawBottom(); }
        else if (k.IsKeyPressed(Keys.Escape)) OpenMenu();
        else if (k.IsKeyPressed(Keys.F)) StartAim();
        else if (k.IsKeyPressed(Keys.T)) StartThrowAim();
        else if (k.IsKeyPressed(Keys.R)) Reload();
        else if (k.IsKeyPressed(Keys.M)) OpenGait();
        else if (k.IsKeyPressed(Keys.G)) sheet.Items.PickUp();
        else if (k.IsKeyPressed(Keys.Space)) places.Use();
        else if (k.IsKeyPressed(Keys.C)) places.TalkNearby();
        else if (k.IsKeyPressed(Keys.L)) LookAt(game.Player.X, game.Player.Y);
        else if (k.IsKeyPressed(Keys.Tab) || k.IsKeyPressed(Keys.X)) sheet.Open(CharacterSheet.StatusPage);
        else if (k.IsKeyPressed(Keys.E)) sheet.Open(CharacterSheet.EquipmentPage);
        else if (k.IsKeyPressed(Keys.I)) sheet.Open(CharacterSheet.InventoryPage);
        else if (k.IsKeyPressed(Keys.J)) sheet.Open(CharacterSheet.JournalPage);
        else if (k.IsKeyPressed(Keys.Q)) sheet.Open(CharacterSheet.QuestPage);
        else if (k.IsKeyPressed(Keys.Back)) places.PointsOfInterest();
        // > 是 Shift＋句號、< 是 Shift＋逗號；沒按 Shift 也算。Num - 跟 < 一樣
        else if (k.IsKeyPressed(Keys.OemPeriod)) TryGoDown();
        else if (k.IsKeyPressed(Keys.OemComma) || k.IsKeyPressed(Keys.Subtract)) TryGoUp();
        else return false;
        return true;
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
        if (game.Zone.Z == Zone.SurfaceZ) { game.EnterWorldMap(); AfterAction(); return; }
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
        OpenList(new WindowSpec("上樓", new List<ListRow>
        {
            new(null, "是", "", () => { CloseWindows(); StartWalk(up.X, up.Y); }),
            new(null, "否", "", CloseWindows),
        }) { Text = "要走到最近的上樓梯嗎？" });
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
        OpenList(new WindowSpec("下樓", new List<ListRow>
        {
            new(null, "是", "", () => { CloseWindows(); StartWalk(down.X, down.Y); }),
            new(null, "否", "", CloseWindows),
        }) { Text = "要走到最近的下樓梯嗎？" });
    }

    // 方向鍵、WASD 走四方向；數字鍵區 1～9 走八方向（5 不動）
    private static (int dx, int dy)? Direction(Keyboard k)
    {
        if (k.IsKeyPressed(Keys.Up) || k.IsKeyPressed(Keys.W) || NumPadKeys.Pressed(k, Keys.NumPad8)) return (0, -1);
        if (k.IsKeyPressed(Keys.Down) || k.IsKeyPressed(Keys.S) || NumPadKeys.Pressed(k, Keys.NumPad2)) return (0, 1);
        if (k.IsKeyPressed(Keys.Left) || k.IsKeyPressed(Keys.A) || NumPadKeys.Pressed(k, Keys.NumPad4)) return (-1, 0);
        if (k.IsKeyPressed(Keys.Right) || k.IsKeyPressed(Keys.D) || NumPadKeys.Pressed(k, Keys.NumPad6)) return (1, 0);
        if (NumPadKeys.Pressed(k, Keys.NumPad7)) return (-1, -1);
        if (NumPadKeys.Pressed(k, Keys.NumPad9)) return (1, -1);
        if (NumPadKeys.Pressed(k, Keys.NumPad1)) return (-1, 1);
        if (NumPadKeys.Pressed(k, Keys.NumPad3)) return (1, 1);
        return null;
    }
}
