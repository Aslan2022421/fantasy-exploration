using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 選單裡的選項、改按鍵、遊戲資訊。選項改了馬上生效並存檔；改按鍵離開時才問要不要存
internal sealed partial class GameScreen
{
    private readonly Settings settings;
    private readonly HashSet<string> closedOptions = new(), closedKeys = new();
    private int optionScroll, keyScroll;
    // 改按鍵開著時，還沒存的話要回到原本的樣子
    private Dictionary<string, string[]>? keysBefore;

    private void SaveSettings()
    {
        try { settings.Save(Settings.DefaultPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { game.Log.Add("設定沒有存成。"); }
    }

    // 一個分類一行，選了收合或展開
    private static ListRow Header(string name, HashSet<string> closed, Action reopen) => new(null, $"{(closed.Contains(name) ? "[+]" : "[-]")} {name}", "", () =>
    {
        if (!closed.Remove(name)) closed.Add(name);
        reopen();
    }, Tint: Palette.Of(DfColor.Yellow));

    private void OpenOptions()
    {
        var rows = new List<ListRow>();
        foreach (var group in OptionRow.All.GroupBy(o => o.Category))
        {
            rows.Add(Header(group.Key, closedOptions, OpenOptions));
            if (closedOptions.Contains(group.Key)) continue;
            rows.AddRange(group.Select(o => new ListRow(null, "  " + o.Name, o.Choices[o.Get(settings.Options)], () => ChooseOption(o))));
        }
        OpenList(new WindowSpec("選項", rows) { Back = OpenMenu, StartScroll = optionScroll, OnScroll = at => optionScroll = at });
    }

    // 只有開關的直接切換，其他的列出來選
    private void ChooseOption(OptionRow o)
    {
        if (o.Choices.Length == 2) { Set(1 - o.Get(settings.Options)); return; }
        var now = o.Get(settings.Options);
        OpenList(new WindowSpec(o.Name, o.Choices.Select((c, i) => new ListRow(null, c, i == now ? "現在" : "", () => Set(i))).ToList()) { Back = OpenOptions });

        void Set(int i)
        {
            o.Set(settings.Options, i);
            SaveSettings();
            Redraw();
            OpenOptions();
        }
    }

    // ---- 改按鍵（照 Qud 的 KeybindsScreen）----

    private void OpenKeys()
    {
        keysBefore ??= settings.Keys.Changed();
        var rows = new List<ListRow> { new(null, "恢復預設", "", AskRestoreKeys) };
        foreach (var group in KeyBindings.All.GroupBy(c => c.Category))
        {
            rows.Add(Header(group.Key, closedKeys, OpenKeys));
            if (closedKeys.Contains(group.Key)) continue;
            rows.AddRange(group.Select(c => new ListRow(null, "  " + c.Name, KeysText(c.Id), () => OpenKey(c))));
        }
        OpenList(new WindowSpec("改按鍵", rows) { Back = LeaveKeys, StartScroll = keyScroll, OnScroll = at => keyScroll = at });
    }

    private string KeysText(string id) => settings.Keys.Of(id) is { Count: > 0 } keys ? string.Join("、", keys.Select(c => c.Label)) : "沒有鍵";

    private void OpenKey(KeyCommand c, string text = "")
    {
        var rows = new List<ListRow> { new(null, "加一個鍵", "", () => Capture(c)) };
        rows.AddRange(settings.Keys.Of(c.Id).Select(chord => new ListRow(null, $"拿掉 {chord.Label}", "", () =>
            OpenKey(c, settings.Keys.Unbind(c.Id, chord) ? "" : $"「{c.Name}」一定要有鍵，最後一個不能拿掉。"))));
        OpenList(new WindowSpec(c.Name, rows) { Text = text != "" ? text : $"現在是 {KeysText(c.Id)}", Back = OpenKeys });
    }

    private void Capture(KeyCommand c)
    {
        OpenList(new WindowSpec(c.Name, new List<ListRow>()) { Text = "按下要用的鍵。Esc 取消。", Back = () => { captureKey = null; OpenKey(c); } });
        captureKey = chord =>
        {
            if (chord is { } pressed) Bind(c, pressed, force: false);
            else OpenKey(c);
        };
    }

    // 已經有人用的先問要不要換過來；換過來會讓一定要有鍵的指令沒有鍵，就不讓換
    private void Bind(KeyCommand c, KeyChord chord, bool force)
    {
        switch (settings.Keys.Bind(c.Id, chord, force, out var other))
        {
            case BindResult.Done: OpenKey(c); break;
            case BindResult.Refused: OpenKey(c, $"{chord.Label} 是「{other!.Name}」唯一的鍵，它一定要有鍵。先替它換一個，再來用這個。"); break;
            default:
                AskYesNo(c.Name, $"{chord.Label} 已經是「{other!.Name}」的鍵。要換給「{c.Name}」嗎？", () => Bind(c, chord, force: true), () => OpenKey(c));
                break;
        }
    }

    private void AskRestoreKeys() => AskYesNo("恢復預設", "真的要把全部按鍵恢復成預設嗎？", () => { settings.Keys.Restore(); OpenKeys(); }, OpenKeys);

    // 離開時，改過的問要不要存
    private void LeaveKeys()
    {
        var before = keysBefore!;
        static string Dump(Dictionary<string, string[]> d) => string.Join(";", d.OrderBy(p => p.Key).Select(p => $"{p.Key}={string.Join(",", p.Value)}"));
        if (Dump(before) == Dump(settings.Keys.Changed())) { Done(); return; }
        OpenList(new WindowSpec("改按鍵", new List<ListRow>
        {
            new(null, "存起來", "", () => { SaveSettings(); Done(); }),
            new(null, "不存", "", () => { settings.Keys.Apply(before); Done(); }),
            new(null, "繼續改", "Esc", OpenKeys),
        }) { Text = "按鍵改過了，要存起來嗎？", Back = OpenKeys });

        void Done()
        {
            keysBefore = null;
            OpenMenu();
        }
    }

    private void AskYesNo(string title, string text, Action yes, Action no) => OpenList(new WindowSpec(title, new List<ListRow>
    {
        new(null, "是", "", yes),
        new(null, "否", "Esc", no),
    }) { Text = text, Back = no });

    // ---- 遊戲資訊 ----

    private void OpenInfo() => OpenList(new WindowSpec("遊戲資訊", new List<ListRow>
    {
        new(null, "模式", "經典（死了就結束，存檔刪掉）", null),
        new(null, "回合數", game.TurnsSurvived.ToString(), null),
        new(null, "世界種子", game.World.WorldSeed.ToString(), null),
        new(null, "複製種子", "C", CopySeed),
    }) { Back = OpenMenu, TitleKey = SadConsole.Input.Keys.C, TitleAction = CopySeed });

    private void CopySeed()
    {
        CloseWindows();
        game.Log.Add(Clipboard.Write(game.World.WorldSeed.ToString()) ? "世界種子已經複製到剪貼簿。" : "複製不了，剪貼簿被別的程式佔住了。");
        Redraw();
    }
}
