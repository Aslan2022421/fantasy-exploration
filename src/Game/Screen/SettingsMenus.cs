using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 選項與改按鍵：主選單和遊戲裡的選單共用。選項改了馬上生效並存檔；改按鍵離開時才問要不要存。
// open 換上一個視窗，back 回到選單，changed 是改了選項之後重畫，failed 是設定沒有存成
internal sealed class SettingsMenus(Settings settings, string path, Action<WindowSpec> open, Action back, Action changed, Action failed)
{
    private readonly HashSet<string> closedOptions = new(), closedKeys = new();
    private readonly ListPlace optionPlace = new(), keyPlace = new();
    // 改按鍵開著時，還沒存的話要回到原本的樣子
    private Dictionary<string, string[]>? keysBefore;
    // 改按鍵時等著收下一個按法；Esc 取消
    private Action<KeyChord?>? capture;

    // 正在等玩家按一個鍵；按了就收下
    public bool Capturing => capture != null;

    public void Capture(KeyChord chord)
    {
        var done = capture!;
        capture = null;
        done(chord.Key == nameof(SadConsole.Input.Keys.Escape) ? null : chord);
    }

    public void Save()
    {
        try { settings.Save(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed(); }
    }

    // 一個分類一行，選了收合或展開
    private static ListRow Header(string name, HashSet<string> closed, Action reopen) => new(null, $"{(closed.Contains(name) ? "[+]" : "[-]")} {name}", "", () =>
    {
        if (!closed.Remove(name)) closed.Add(name);
        reopen();
    }, Tint: Palette.Of(DfColor.Yellow));

    public void OpenOptions()
    {
        var rows = new List<ListRow>();
        foreach (var group in OptionRow.All.GroupBy(o => o.Category))
        {
            rows.Add(Header(group.Key, closedOptions, OpenOptions));
            if (closedOptions.Contains(group.Key)) continue;
            rows.AddRange(group.Select(o => new ListRow(null, "  " + o.Name, o.Choices[o.Get(settings.Options)], () => ChooseOption(o))));
        }
        open(new WindowSpec("選項", rows) { Back = back, Place = optionPlace });
    }

    // 只有開關的直接切換，其他的列出來選
    private void ChooseOption(OptionRow o)
    {
        var now = o.Get(settings.Options);
        if (o.Choices.Length == 2) { Set(1 - now); return; }
        open(new WindowSpec(o.Name, o.Choices.Select((c, i) => new ListRow(null, c, i == now ? "現在" : "", () => Set(i))).ToList())
            { Back = OpenOptions, Place = new ListPlace { Selected = now } });

        void Set(int i)
        {
            o.Set(settings.Options, i);
            Save();
            changed();
            OpenOptions();
        }
    }

    // ---- 改按鍵（照 Qud 的 KeybindsScreen）----

    public void OpenKeys()
    {
        keysBefore ??= settings.Keys.Changed();
        var rows = new List<ListRow> { new(null, "恢復預設", "", AskRestoreKeys) };
        foreach (var group in KeyBindings.All.GroupBy(c => c.Category))
        {
            rows.Add(Header(group.Key, closedKeys, OpenKeys));
            if (closedKeys.Contains(group.Key)) continue;
            rows.AddRange(group.Select(c => new ListRow(null, "  " + c.Name, KeysText(c.Id), () => OpenKey(c))));
        }
        open(new WindowSpec("改按鍵", rows) { Back = LeaveKeys, Place = keyPlace });
    }

    private string KeysText(string id) => settings.Keys.Of(id) is { Count: > 0 } keys ? string.Join("、", keys.Select(c => c.Label)) : "沒有鍵";

    private void OpenKey(KeyCommand c, string text = "")
    {
        var rows = new List<ListRow> { new(null, "加一個鍵", "", () => AskKey(c)) };
        rows.AddRange(settings.Keys.Of(c.Id).Select(chord => new ListRow(null, $"拿掉 {chord.Label}", "", () =>
            OpenKey(c, settings.Keys.Unbind(c.Id, chord) ? "" : $"「{c.Name}」一定要有鍵，最後一個不能拿掉。"))));
        open(new WindowSpec(c.Name, rows) { Text = text != "" ? text : $"現在是 {KeysText(c.Id)}", Back = OpenKeys });
    }

    private void AskKey(KeyCommand c)
    {
        open(new WindowSpec(c.Name, new List<ListRow>()) { Text = "按下要用的鍵。Esc 取消。", Back = () => { capture = null; OpenKey(c); } });
        capture = chord =>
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
                open(WindowSpec.YesNo(c.Name, $"{chord.Label} 已經是「{other!.Name}」的鍵。要換給「{c.Name}」嗎？", () => Bind(c, chord, force: true), () => OpenKey(c)));
                break;
        }
    }

    private void AskRestoreKeys() => open(WindowSpec.YesNo("恢復預設", "真的要把全部按鍵恢復成預設嗎？", () => { settings.Keys.Restore(); OpenKeys(); }, OpenKeys, no: true));

    // 離開時，改過的問要不要存
    private void LeaveKeys()
    {
        var before = keysBefore!;
        static string Dump(Dictionary<string, string[]> d) => string.Join(";", d.OrderBy(p => p.Key).Select(p => $"{p.Key}={string.Join(",", p.Value)}"));
        if (Dump(before) == Dump(settings.Keys.Changed())) { Done(); return; }
        open(new WindowSpec("改按鍵", new List<ListRow>
        {
            new(null, "存起來", "", () => { Save(); Done(); }),
            new(null, "不存", "", () => { settings.Keys.Apply(before); Done(); }),
            new(null, "繼續改", "Esc", OpenKeys),
        }) { Text = "按鍵改過了，要存起來嗎？", Back = OpenKeys });

        void Done()
        {
            keysBefore = null;
            back();
        }
    }
}
