using FantasyExploration.Engine;
using Page = FantasyExploration.Engine.JournalPage;

namespace FantasyExploration.Game;

// 日誌（照 Qud 的 JournalStatusScreen）：地點、史事、年表、筆記、食譜五小頁，左右鍵換。
// 分類選了收合或展開；地點選了切換世界地圖上標不標；自己寫的按 Insert 新增、Delete 刪除，自動記下的不能刪。
// 食譜頁（R20）列學會的菜：菜名、材料、效果
internal sealed partial class CharacterSheet
{
    private static readonly string[] JournalPages = { "地點", "史事", "年表", "筆記", "食譜" };
    private readonly ListPlace[] journalPlaces = JournalPages.Select(_ => new ListPlace()).ToArray();
    private int journalPage;
    private readonly HashSet<string> closedJournal = new();

    private void OpenJournal() => host.Open(new WindowSpec("", journalPage switch
    {
        0 => PlaceRows(), 1 => HistoryRows(), 2 => ChronicleRows(), 3 => NoteRows(), _ => DishRows(),
    })
    {
        Tabs = Pages, Tab = JournalPage, OnTab = Open, Size = host.SheetSize, Place = journalPlaces[journalPage],
        SubTabs = JournalPages, SubTab = journalPage, OnSubTab = to => { journalPage = to; OpenJournal(); },
        Insert = journalPage switch { 0 => () => Write(Page.Places, "記下這個地方"), 2 => () => Write(Page.Chronicle, "記進年表"), 3 => () => Write(Page.Notes, "寫筆記"), _ => null },
    });

    private void Write(Page page, string title) => host.AskText(new TextSpec(title, "", 100, text =>
    {
        host.Game.WriteJournal(page, text);
        OpenJournal();
    }, OpenJournal));

    private Action Erase(JournalNote note) => () => host.Open(WindowSpec.YesNo("日誌", $"真的要刪掉這一條嗎？\n{note.Text}",
        () => { host.Game.EraseJournal(note); OpenJournal(); }, OpenJournal, no: true));

    private static ListRow Nothing(string text) => new(null, text, "", null, Dim: true);

    // 一組的標題，選了收合或展開
    private ListRow Group(string key, string name, string detail) => new(null, $"{(closedJournal.Contains(key) ? "[+]" : "[-]")} {name}", detail, () =>
    {
        if (!closedJournal.Remove(key)) closedJournal.Add(key);
        OpenJournal();
    }, Tint: Palette.Of(DfColor.Yellow));

    private List<ListRow> PlaceRows()
    {
        var game = host.Game;
        const int size = ZoneManager.ZonesPerCell;
        // 離現在這一格世界地圖多遠
        string Where(KnownPlace p)
        {
            var (x, y) = game.OnWorldMap ? (game.Player.X, game.Player.Y) : (game.Zone.WX / size, game.Zone.WY / size);
            var (dx, dy) = (p.WX / size - x, p.WY / size - y);
            return dx == 0 && dy == 0 ? "就在這一帶" : $"{GameState.Compass(dx, dy)}　{Math.Max(Math.Abs(dx), Math.Abs(dy))} 格";
        }
        var rows = new List<ListRow>();
        foreach (var group in game.KnownPlaces().GroupBy(p => p.Category))
        {
            rows.Add(Group("地點" + group.Key, group.Key, $"{group.Count()} 處"));
            if (closedJournal.Contains("地點" + group.Key)) continue;
            rows.AddRange(group.Select(p => new ListRow(null, $"  {(p.Marked ? "[X]" : "[ ]")} {p.Name}", $"{(p.Been ? "" : "沒去過　")}{Where(p)}", () =>
            {
                game.ToggleMark(p);
                host.Refresh();
                // 標不標會換位置，亮著的跟著它走
                journalPlaces[0].Selected = PlaceRows().FindIndex(r => r.Text.EndsWith($"] {p.Name}"));
                OpenJournal();
            }) { Delete = p.Own is { } own ? Erase(own) : null }));
        }
        if (rows.Count == 0) rows.Add(Nothing("還沒有記下任何地點"));
        return rows;
    }

    // 一座遺跡、一個古國、一個國家一組，知道幾段列幾段
    private List<ListRow> HistoryRows()
    {
        var rows = new List<ListRow>();
        foreach (var (group, facts) in host.Game.KnownHistory)
        {
            rows.Add(Group("史事" + group, $"{group}的歷史", $"{facts.Count} 段"));
            if (!closedJournal.Contains("史事" + group)) rows.AddRange(facts.SelectMany(f => UiText.Wrap("    " + f.Text, Wide - 2, 4)).Select(l => new ListRow(null, l, "", null)));
        }
        if (rows.Count == 0) rows.Add(Nothing("還不知道任何史事"));
        return rows;
    }

    private List<ListRow> ChronicleRows()
    {
        var rows = host.Game.Chronicle().SelectMany(e => Entry(e.Text, e.Own)).ToList();
        if (rows.Count == 0) rows.Add(Nothing("還沒有值得記的事"));
        return rows;
    }

    private List<ListRow> NoteRows()
    {
        var rows = host.Game.OwnNotes().SelectMany(n => Entry(n.Text, n)).ToList();
        if (rows.Count == 0) rows.Add(Nothing("還沒有寫過筆記"));
        return rows;
    }

    // 食譜頁（R20）：學會的菜，一道一段寫菜名、材料、效果
    private List<ListRow> DishRows()
    {
        var rows = new List<ListRow>();
        foreach (var dish in host.Game.KnownDishList())
        {
            rows.Add(new ListRow(null, dish.Name, "", null, Tint: Palette.Of(DfColor.Yellow)));
            rows.AddRange(UiText.Wrap("   材料：" + dish.IngredientText, Wide - 2, 4).Select(l => new ListRow(null, l, "", null)));
            rows.AddRange(UiText.Wrap("   效果：" + dish.EffectText + "，到變餓為止。", Wide - 2, 4).Select(l => new ListRow(null, l, "", null)));
        }
        if (rows.Count == 0) rows.Add(Nothing("還沒有學會任何食譜"));
        return rows;
    }

    // 一條；自己寫的可以選到它來刪
    private IEnumerable<ListRow> Entry(string text, JournalNote? own) => UiText.Wrap(":: " + text, Wide, 3)
        .Select((l, i) => new ListRow(null, l, "", null) { Delete = own != null && i == 0 ? Erase(own) : null });
}
