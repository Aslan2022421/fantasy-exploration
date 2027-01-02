using FantasyExploration.Engine;
using SadRogue.Primitives;
using Page = FantasyExploration.Engine.JournalPage;

namespace FantasyExploration.Game;

// 日誌（照 Qud 的 JournalStatusScreen）：地點、史事、年表、筆記、食譜、物價六小頁，左右鍵換。
// 分類選了收合或展開；地點選了切換世界地圖上標不標；自己寫的按 Insert 新增、Delete 刪除，自動記下的不能刪。
// 食譜頁（R20）列學會的菜：菜名、材料、效果
internal sealed partial class CharacterSheet
{
    private static readonly string[] JournalPages = { "地點", "史事", "年表", "筆記", "食譜", "物價" };
    private readonly ListPlace[] journalPlaces = JournalPages.Select(_ => new ListPlace()).ToArray();
    private int journalPage;
    private readonly HashSet<string> closedJournal = new();
    // 地點頁每一列對到哪一個地點（分類標題與空清單是 null），地圖停在選到的那一條（R24）
    private List<KnownPlace?> placeAtRow = new();

    private void OpenJournal() => host.Open(new WindowSpec("", journalPage switch
    {
        0 => PlaceRows(), 1 => HistoryRows(), 2 => ChronicleRows(), 3 => NoteRows(), 4 => DishRows(), _ => PriceRows(),
    })
    {
        Tabs = Pages, Tab = JournalPage, OnTab = Open, Size = host.SheetSize, Place = journalPlaces[journalPage],
        HelpAt = journalPage == 0 ? host.SheetSize.X * 3 / 5 : 0,
        SidePaint = journalPage == 0 ? (surface, x, y, w, h) => DrawPlaceMap(surface, x, y, w, h, SelectedPlace()) : null,
        SubTabs = JournalPages, SubTab = journalPage, OnSubTab = to => { journalPage = to; OpenJournal(); },
        Insert = journalPage switch { 0 => () => Write(Page.Places, "記下這個地方", OpenJournal), 2 => () => Write(Page.Chronicle, "記進年表", OpenJournal), 3 => () => Write(Page.Notes, "寫筆記", OpenJournal), _ => null },
    });

    // 不從日誌頁進來的寫日誌（等待選單、點自己的選單）：寫完打開筆記頁，取消就關掉
    public void WriteDiary() => Write(Page.Notes, "寫日誌", host.Close);

    private void Write(Page page, string title, Action cancel) => host.AskText(new TextSpec(title, "", 100, text =>
    {
        host.Game.WriteJournal(page, text);
        journalPage = page switch { Page.Places => 0, Page.Chronicle => 2, _ => 3 };
        OpenJournal();
    }, cancel));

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
        placeAtRow = new();
        foreach (var group in game.KnownPlaces().GroupBy(p => p.Category))
        {
            rows.Add(Group("地點" + group.Key, group.Key, $"{group.Count()} 處"));
            placeAtRow.Add(null);
            if (closedJournal.Contains("地點" + group.Key)) continue;
            foreach (var p in group)
            {
                rows.Add(new ListRow(null, $"  {(p.Marked ? "[X]" : "[ ]")} {p.Name}", $"{(p.Been ? "" : "沒去過　")}{Where(p)}", () =>
                {
                    game.ToggleMark(p);
                    host.Refresh();
                    // 標不標會換位置，亮著的跟著它走
                    journalPlaces[0].Selected = PlaceRows().FindIndex(r => r.Text.EndsWith($"] {p.Name}"));
                    OpenJournal();
                }) { Delete = p.Own is { } own ? Erase(own) : null });
                placeAtRow.Add(p);
            }
        }
        if (rows.Count == 0) { rows.Add(Nothing("還沒有記下任何地點")); placeAtRow.Add(null); }
        return rows;
    }

    // 地點頁選到的那一條（沒有是 null）
    private KnownPlace? SelectedPlace() =>
        journalPlaces[0].Selected >= 0 && journalPlaces[0].Selected < placeAtRow.Count ? placeAtRow[journalPlaces[0].Selected] : null;

    // 地點頁右邊的世界地圖（R24）：以選到的那一條（沒選就以現在的位置）為中心，畫世界地圖上的地形與記號
    private void DrawPlaceMap(SadConsole.ISurface surface, int x, int y, int w, int h, KnownPlace? at)
    {
        var game = host.Game;
        const int size = ZoneManager.ZonesPerCell;
        var map = game.World.WorldMap;
        var (px, py) = game.OnWorldMap ? (game.Player.X, game.Player.Y) : (game.Zone.WX / size, game.Zone.WY / size);
        var (cx, cy) = at is { } p ? (p.WX / size, p.WY / size) : (px, py);
        for (var sy = 0; sy < h; sy++)
            for (var sx = 0; sx < w; sx++)
            {
                var wx = cx - w / 2 + sx;
                var wy = cy - h / 2 + sy;
                if (wx < 0 || wy < 0 || wx >= Zone.Width || wy >= Zone.Height)
                {
                    UiText.Print(surface, x + sx, y + sy, " ", Color.Black);
                    continue;
                }
                var r = map.TopRender(wx, wy);
                UiText.Print(surface, x + sx, y + sy, r == null ? " " : r.RenderString[..1], r == null ? Color.Black : Palette.OfMap(r.ShownColor));
            }
        void Mark(int mx, int my, string glyph, Color c)
        {
            var sx = mx - cx + w / 2;
            var sy = my - cy + h / 2;
            if (sx >= 0 && sy >= 0 && sx < w && sy < h) UiText.Print(surface, x + sx, y + sy, glyph, c);
        }
        Mark(px, py, "@", Color.White);
        if (at is { } sel) Mark(sel.WX / size, sel.WY / size, "※", Palette.Of(DfColor.Yellow));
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
    private List<ListRow> PriceRows()
    {
        var rows = new List<ListRow>();
        foreach (var town in host.Game.SeenPrices.Values.OrderByDescending(p => p.Ticks).GroupBy(p => p.Town))
        {
            rows.Add(new ListRow(null, town.Key, "", null, Tint: Palette.Of(DfColor.Yellow)));
            foreach (var p in town)
            {
                var date = new Calendar(p.Ticks);
                string price = p.Buy == p.Sell ? $"{p.Buy:0.00} 枚" : $"買 {p.Buy:0.00} 枚　賣 {p.Sell:0.00} 枚";
                rows.Add(new ListRow(null, $"　{date.Year} 年 {date.DateText}　{p.Goods}　{price}", "", null));
            }
        }
        if (rows.Count == 0) rows.Add(Nothing("還沒看過當地的價錢"));
        return rows;
    }

    private List<ListRow> DishRows()
    {
        var rows = new List<ListRow>();
        foreach (var dish in host.Game.KnownDishList())
        {
            rows.Add(new ListRow(null, dish.Name, "", null, Tint: Palette.Of(DfColor.Yellow)));
            rows.AddRange(UiText.Wrap("   材料：" + dish.IngredientText, Wide - 2, 4).Select(l => new ListRow(null, l, "", null)));
            rows.AddRange(UiText.Wrap("   效果：" + dish.EffectText + $"，{CookedEffect.Until}。", Wide - 2, 4).Select(l => new ListRow(null, l, "", null)));
        }
        if (rows.Count == 0) rows.Add(Nothing("還沒有學會任何食譜"));
        return rows;
    }

    // 一條；自己寫的可以選到它來刪
    private IEnumerable<ListRow> Entry(string text, JournalNote? own) => UiText.Wrap(":: " + text, Wide, 3)
        .Select((l, i) => new ListRow(null, l, "", null) { Delete = own != null && i == 0 ? Erase(own) : null });
}
