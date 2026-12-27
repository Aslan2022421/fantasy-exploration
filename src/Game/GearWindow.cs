using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 裝備頁停在哪裡，記到關遊戲為止
internal sealed class GearPlace
{
    // 亮著左邊的部位還是右邊的物品；Category 是只看哪一類（null 是全部），OnBar 是正停在上面那一排分類
    public bool OnEquipment, OnBar;
    public int Slot, Item, Scroll;
    public string Search = "";
    public string? Category;
    public bool ByName;
    public readonly HashSet<string> Collapsed = new();
}

// 裝備與物品欄合成的一頁（照 Qud 的 InventoryAndEquipmentStatusScreen）：左邊部位（人形或清單，Tab 換），右邊物品，
// 上面一排分類。上下左右移動，Enter 或空白鍵看能做什麼，字母直接選那一樣；Ctrl＋F 搜尋，S 換排法，＋－全部展開或收合，
// Insert 設主手，Delete 裝備組，Ctrl＋D 丟、Ctrl＋A 吃、Ctrl＋Q 喝、Ctrl＋P 用（鍵都是 Qud 的，S 是我們原本的）。
// 用滑鼠把東西拖到部位就裝備，部位拖到部位就換過去，拖到右邊就卸下
internal sealed partial class GearWindow : Console
{
    private const int Divider = 62, RightX = Divider + 2, BarY = 4, SearchY = 5, RowTop = 7;
    // 人形一格多寬、多高
    private const int CellW = 20, CellH = 3;
    private static readonly Color Dark = Palette.Of(DfColor.DarkGray), Gray = Palette.Of(DfColor.LightGray), Yellow = Palette.Of(DfColor.Yellow);
    private const string Letters = "abcdfghijklmnoprtuvwxyz";

    // 右邊一列：分類（Item 是 null）或物品
    private sealed record Line(string Category, GameObject? Item, int Count, double Weight);

    private readonly ItemMenus items;
    private readonly GearPlace place;
    private readonly string[] tabs;
    private readonly int tab;
    private readonly Action<int> onTab;
    private readonly Action close;
    private readonly Console icons;
    private List<Line> lines = new();
    private List<string> categories = new();
    private bool typing;
    private int CloseX => Width - 9;
    private int Capacity => Height - RowTop - 5;
    private int DetailY => Height - 4;
    private GameState Game => items.Game;
    private bool AsList => Game.Options.EquipmentAsList;
    // 部位之後的最後一格是裝備組
    private int SlotCount => Body.Slots.Length + 1;

    public GearWindow(IFont uiFont, IFont mapFont, Point cell, Point size, ItemMenus items, string[] tabs, int tab, Action<int> onTab, Action close) : base(size.X, size.Y)
    {
        (this.items, place, this.tabs, this.tab, this.onTab, this.close) = (items, items.Place, tabs, tab, onTab, close);
        Font = uiFont;
        FontSize = cell;
        Surface.DefaultBackground = Color.Black;
        icons = new Console(size.X / 2, size.Y) { Font = mapFont, FontSize = new Point(cell.X * 2, cell.Y), UseMouse = false, UsePixelPositioning = true };
        Children.Add(icons);
        Draw();
    }

    private GameObject? SelectedItem => !place.OnEquipment && !place.OnBar && place.Item < lines.Count ? lines[place.Item].Item : null;
    private BodySlot? SelectedSlot => place.OnEquipment && place.Slot < Body.Slots.Length ? Body.Slots[place.Slot] : null;
    private GameObject? Selected => SelectedSlot is { } s ? Game.Body.In(s.Id) : SelectedItem;

    // ---- 內容 ----

    private void Refill()
    {
        var bag = Game.Bag.Objects;
        categories = ItemSorting.ByCategory(bag).Select(g => g.Category).ToList();
        if (place.Category != null && !categories.Contains(place.Category)) place.Category = null;
        var shown = bag.Where(o => (place.Category == null || CategoryOf(o) == place.Category) && ItemSorting.Matches(Game.ShownName(o), place.Search));
        Line Row(GameObject o) => new(CategoryOf(o), o, o.Count, o.Weight);
        lines = place.ByName ? ItemSorting.ByName(shown).Select(Row).ToList()
            : ItemSorting.ByCategory(shown).SelectMany(g => (place.Collapsed.Contains(g.Category) ? Enumerable.Empty<Line>() : g.Items.Select(Row))
                .Prepend(new Line(g.Category, null, g.Items.Sum(o => o.Count), g.Items.Sum(o => (double)o.Weight)))).ToList();
        place.Item = Math.Clamp(place.Item, 0, Math.Max(0, lines.Count - 1));
        place.Slot = Math.Clamp(place.Slot, 0, SlotCount - 1);
        place.Scroll = Math.Clamp(place.Scroll, Math.Max(0, place.Item - Capacity + 1), place.Item);
        place.Scroll = Math.Clamp(place.Scroll, 0, Math.Max(0, lines.Count - Capacity));
    }

    private static string CategoryOf(GameObject o) => o.Category.Length > 0 ? o.Category : ItemSorting.NoCategory;

    // ---- 畫 ----

    private void Draw()
    {
        Refill();
        this.Clear();
        icons.Clear();
        UiText.Box(this, 0, 0, Width, Height, Yellow);
        var x = SheetTabs.Draw(this, tabs, tab) + 1;
        UiText.Print(this, x, 2, items.Weight, Game.Player.IsOverburdened ? Palette.Of(DfColor.LightRed) : Color.White);
        UiText.Box(this, CloseX, 1, 8, 3, Palette.Of(DfColor.LightGreen));
        UiText.Print(this, CloseX + 2, 2, "關閉", Color.White);
        for (var y = BarY; y < DetailY - 1; y++) UiText.VLine(this, Divider, y, Dark);
        for (var i = 1; i < Width - 1; i++) UiText.HLine(this, i, DetailY - 1, Dark);
        DrawEquipment();
        DrawBar();
        DrawItems();
        DrawDetail();
        var hints = $" [Ctrl+F]搜尋 [S]排序：{(place.ByName ? "名稱" : "分類")} [Tab]{(AsList ? "人形" : "清單")} [Insert]設主手 [Delete]裝備組 ";
        UiText.Print(this, Width - UiText.Width(hints) - 2, Height - 1, hints, Gray);
    }

    // 部位名稱；主手前面加星號（照 Qud 的 EquipmentLine）
    private void SlotName(int x, int y, int i)
    {
        if (i == Body.Slots.Length) { UiText.Print(this, x, y, "裝備組", Yellow); return; }
        var slot = Body.Slots[i];
        if (slot.Type == "Hand" && slot.Id == Game.Body.MainSlot) x += UiText.Print(this, x, y, "*", Palette.OfQud('G'));
        UiText.Print(this, x, y, slot.Name, Gray);
    }

    // 這一格部位亮著：選到，或東西正拖到上面
    private bool Lit(int slot) => place.OnEquipment && slot == place.Slot || slot == dragOver;

    private void SlotThing(int x, int y, int room, int i)
    {
        if (i == Body.Slots.Length) { UiText.Print(this, x, y, Game.Loadouts.Count == 0 ? "還沒有存的組" : $"有 {Game.Loadouts.Count} 組", Color.White, room); return; }
        if (Game.Body.In(Body.Slots[i].Id) is not { } o) { UiText.Print(this, x, y, "—", Palette.Dimmed(Lit(i))); return; }
        Icon(x, y, o);
        UiText.PrintName(this, x + 3, y, MenuHost.Fit(Game.ShownName(o), o, room - 3), MenuHost.TintOf(o) ?? Color.White, room - 3);
    }

    // 圖示佔兩個半格，只能放在偶數欄
    private void Icon(int x, int y, GameObject o)
    {
        if (o.GetPart<Render>() is { } r) icons.SetGlyph((x + 1) / 2, y, Cp437.Of(r), Palette.OfMap(r.ShownColor));
    }

    private void DrawEquipment()
    {
        for (var i = 0; i < SlotCount; i++)
        {
            var (x, y, w, h) = SlotBox(i);
            if (y + h > DetailY - 1) continue;
            if (Lit(i))
                for (var j = 0; j < h; j++) UiText.FillRow(this, y + j, x, x + w, ActionMenu.SelectedBg);
            SlotName(x + 1, y, i);
            if (AsList) SlotThing(x + 13, y, w - 14, i);
            else SlotThing(x + 1, y + 1, w - 2, i);
        }
    }

    // 這一格畫在哪裡、多大
    private (int X, int Y, int W, int H) SlotBox(int i)
    {
        if (AsList) return (1, BarY + i, Divider - 1, 1);
        var (col, row) = i == Body.Slots.Length ? (1, Body.Slots.Max(s => PaperdollAt(s).Row) + 1) : PaperdollAt(Body.Slots[i]);
        return (1 + col * CellW, BarY + row * CellH, CellW, CellH - 1);
    }

    private void DrawBar()
    {
        foreach (var (name, x, w) in Bar())
        {
            var on = name == place.Category;
            if (place.OnBar && on) UiText.FillRow(this, BarY, x - 1, x + w + 1, ActionMenu.SelectedBg);
            UiText.Print(this, x, BarY, name ?? "全部", on ? Yellow : Dark);
        }
        var search = typing ? place.Search + "_" : place.Search != "" ? place.Search : "";
        if (typing || search != "") UiText.Print(this, RightX + 5, SearchY, search, Palette.Of(DfColor.LightGreen), Width - RightX - 7);
        UiText.Print(this, RightX, SearchY, "搜尋", typing || search != "" ? Color.White : Dark);
    }

    // 上面那一排分類：全部在最前面；放不下的不列
    private IEnumerable<(string? Name, int X, int W)> Bar()
    {
        var x = RightX;
        foreach (var name in categories.Prepend(null))
        {
            var w = UiText.Width(name ?? "全部");
            if (x + w > Width - 2) yield break;
            yield return (name, x, w);
            x += w + 2;
        }
    }

    private void DrawItems()
    {
        if (lines.Count == 0) UiText.Print(this, RightX, RowTop, place.Search != "" ? "沒有符合的東西" : "沒有東西", Dark);
        for (var i = 0; i < Capacity && place.Scroll + i < lines.Count; i++)
        {
            var (line, y, at) = (lines[place.Scroll + i], RowTop + i, place.Scroll + i);
            if (!place.OnEquipment && !place.OnBar && at == place.Item) UiText.FillRow(this, y, Divider + 1, Width - 1, ActionMenu.SelectedBg);
            if (i < Letters.Length) UiText.Print(this, RightX, y, Letters[i].ToString(), Palette.Of(DfColor.LightGreen));
            var detail = line.Item == null ? $"{line.Count} 件　重 {line.Weight}" : $"重 {line.Weight}";
            var end = Width - 2 - UiText.Width(detail);
            UiText.Print(this, end, y, detail, Gray);
            if (line.Item is not { } o) { UiText.Print(this, RightX + 2, y, $"{(place.Collapsed.Contains(line.Category) ? "[+]" : "[-]")} {line.Category}", Yellow); continue; }
            Icon(RightX + 3, y, o);
            UiText.PrintName(this, RightX + 6, y, MenuHost.Fit(Game.ShownName(o), o, end - RightX - 7), MenuHost.TintOf(o) ?? Color.White, end - RightX - 7);
        }
        int above = place.Scroll, below = lines.Count - place.Scroll - Capacity;
        if (above > 0 || below > 0) UiText.Print(this, RightX, DetailY - 1, $" {(above > 0 ? $"↑{above} " : "")}{(below > 0 ? $"↓{below} " : "")}", Yellow);
    }

    // 最下面寫亮著的那一樣的數字；物品另外寫換上去差在哪
    private void DrawDetail()
    {
        if (Selected is not { } o) return;
        var text = $"{Game.ShownName(o)}　{MenuHost.Describe(o, Game.Player)}{string.Concat(MenuHost.ModLines(o).Select(l => "　" + l))}{(SelectedItem != null ? items.ChangeText(o) : "")}";
        var rows = UiText.Wrap(text, Width - 4);
        for (var i = 0; i < Math.Min(3, rows.Count); i++) UiText.Print(this, 2, DetailY + i, rows[i], Color.White);
    }
}
