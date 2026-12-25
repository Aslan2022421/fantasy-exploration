using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Settings = FantasyExploration.Engine.Settings;

namespace FantasyExploration.Game;

// 開關各種視窗，以及選單、死亡、升級、聲望和各種要先問一次的
internal sealed partial class GameScreen
{
    // ---- 視窗 ----

    private bool AnyWindow => building != null || list != null || menu != null || number != null || text != null || trade != null || gaitWindow.IsVisible;

    // 交易畫面（V4）：跟對話一樣放在地圖中間
    private void OpenTrade(GameObject trader)
    {
        RemoveWindows();
        trade = new TradeWindow(uiFont, layout.TextCell, game, trader, () => { CloseTrade(); if (trader.IsCompanion) { game.FinishGiving(trader); AfterAction(); } }, Redraw);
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
            ? map.PixelOf(a.x, a.y).Y + map.Cell.Y / 2 >= layout.MapY + layout.MapH / 2 ? 0 : layout.MapH - list.Height * layout.Row
            : (layout.MapH - list.Height * layout.Row) / 2;
        Add(list, (layout.MapW - ListWindow.Cols * layout.TextCell.X) / 2, layout.MapY + Math.Max(0, y));
    }

    // 動作選單：開在目標那一格旁邊，往畫面中間那一側展開（照 Qud 的 PopupMessage.ShowPopup），不蓋住目標，也不超出地圖區
    private void OpenActions(ActionSpec spec)
    {
        RemoveWindows();
        menu = new ActionMenu(uiFont, mapFont, layout.TextCell, spec, spec.Back ?? CloseWindows);
        int w = menu.Width * layout.TextCell.X, h = menu.Height * layout.Row;
        var cell = map.Cell;
        var (cx, cy) = map.PixelOf(spec.At.x, spec.At.y);
        int left = Math.Clamp(cx - w, 0, layout.MapW - w), right = Math.Clamp(cx + cell.X, 0, layout.MapW - w);
        var y = Math.Clamp(cy + cell.Y / 2 < (layout.PanelY + layout.BottomY) / 2 ? cy : cy + cell.Y - h, layout.PanelY, layout.BottomY - h);
        // 會蓋到冒險者就換到另一邊；兩邊都會蓋到就照原本的
        var (px, py) = map.PixelOf(game.Player.X, game.Player.Y);
        bool Covers(int x) => px + cell.X > x && px < x + w && py + cell.Y > y && py < y + h;
        var (first, other) = cx + cell.X / 2 < layout.MapW / 2 ? (right, left) : (left, right);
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

    // 同伴死了（照 Qud 的 Popup）
    private void ShowCompanionDeaths()
    {
        StopAuto();
        var text = string.Join("\n", game.CompanionDeaths);
        game.CompanionDeaths.Clear();
        OpenList(new WindowSpec("同伴", new List<ListRow> { new(null, "繼續", "空白鍵、Enter", CloseWindows) }) { Text = text, Confirm = CloseWindows });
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
    }) { Text = $"你發現了一{(game.Discovery is not { } d ? "個地方" : game.World.IsVillage(d.wx, d.wy) ? "座村莊" : game.World.Ruins.At(d.wx, d.wy) != null ? "座遺跡" : "處據點")}。要去看看嗎？", Back = () => { CloseWindows(); game.AnswerDiscovery(false); } });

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
}
