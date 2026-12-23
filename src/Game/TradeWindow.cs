using System.Globalization;
using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 交易畫面（V4）：左右兩欄，左邊對方、右邊自己，各自照分類排，分類一行、東西一行（名稱、單價一位小數、重量、選了幾個）。
// 操作（自訂）：上下選、左右換欄、+ 加一、- 減一、Enter 整疊選或取消、O 成交、Esc 離開；滑鼠點一列選它，
// 點 +/-、成交、離開都有反應，滾輪捲動。最下面寫兩邊合計、差額、兩邊的錢幣、成交後負重（超過變紅）。
// 按成交先問一次，成交後留在畫面、選的歸零
internal sealed class TradeWindow : Console
{
    public const int Cols = 96, Rows = 24;
    private const int DividerX = 47;
    private const int RowTop = 3, Capacity = 16;
    private const int TotalsY = 19, CoinsY = 20, HelpY = 21, ButtonsY = 22;
    private const int LeftX = 1, RightX = 48, HalfW = 44;
    // 一列裡的相對位置（相對半欄起點）：名稱 19 格、單價靠右對到 27、重量靠右對到 34，再來是 - 數量 +
    private const int NameRel = 1, NameWidth = 19, PriceEndRel = 27, WeightEndRel = 34, MinusRel = 35, CountEndRel = 40, PlusRel = 42;
    private const int TradeButtonX = 60, LeaveButtonX = 74, ButtonWidth = 10;

    private static readonly Color SelectedBg = new(0, 70, 110);
    private static readonly Color ButtonBg = new(30, 80, 60);
    private static readonly Color Separator = new(90, 90, 90);
    private static readonly Color OverWeight = Palette.Of(DfColor.LightRed);

    private sealed class Entry
    {
        public bool Header;
        public string Text = "";
        public GameObject? Item;
        public bool Selectable;
    }

    private readonly GameState game;
    private readonly GameObject trader;
    private readonly Inventory traderBag, myBag;
    private readonly Action close, changed;
    private readonly List<Entry> left = new(), right = new();
    private readonly Dictionary<GameObject, int> buy = new(), sell = new();
    // 現在換到哪一欄：0 左（對方）、1 右（自己）
    private int active;
    private int selLeft = -1, selRight = -1;
    private int scrollLeft, scrollRight;
    // 成交前的問題（null 是沒有在問）
    private string? confirm;
    private Action? confirmYes;

    public TradeWindow(IFont font, Point cell, GameState game, GameObject trader, Action close, Action changed) : base(Cols, Rows)
    {
        this.game = game;
        this.trader = trader;
        this.close = close;
        this.changed = changed;
        Font = font;
        FontSize = cell;
        Surface.DefaultBackground = Color.Black;
        traderBag = trader.GetPart<Inventory>()!;
        myBag = game.Bag;
        BuildLists();
        Draw();
    }

    // 兩邊的東西重列一次（成交之後也要重列），選的通通歸零
    private void BuildLists()
    {
        left.Clear();
        right.Clear();
        AddEntries(left, traderBag.Objects, buying: true);
        AddEntries(right, myBag.Objects.Concat(game.Body.Equipped.Values.Distinct()), buying: false);
        selLeft = left.FindIndex(e => e.Item != null);
        selRight = right.FindIndex(e => e.Item != null);
        scrollLeft = scrollRight = 0;
        buy.Clear();
        sell.Clear();
        EnsureVisible(0);
        EnsureVisible(1);
    }

    // 分類一行、東西一行：照分類名稱排，同一類照物品名稱排；沒有分類的放「其他」
    private void AddEntries(List<Entry> entries, IEnumerable<GameObject> items, bool buying)
    {
        foreach (var group in items.GroupBy(o => o.Category.Length > 0 ? o.Category : "其他").OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            entries.Add(new Entry { Header = true, Text = group.Key });
            foreach (var o in group.OrderBy(o => o.BaseName, StringComparer.Ordinal).ThenBy(o => o.Blueprint, StringComparer.Ordinal))
                entries.Add(new Entry { Item = o, Selectable = buying || game.CanSell(o) });
        }
        if (entries.Count == 0) entries.Add(new Entry { Text = "沒有東西" });
    }

    private List<Entry> Side(int side) => side == 0 ? left : right;
    private Dictionary<GameObject, int> Chosen(int side) => side == 0 ? buy : sell;
    private int Sel(int side) => side == 0 ? selLeft : selRight;
    private void SetSel(int side, int v) { if (side == 0) selLeft = v; else selRight = v; }
    private int ScrollOf(int side) => side == 0 ? scrollLeft : scrollRight;
    private void SetScroll(int side, int v) { if (side == 0) scrollLeft = v; else scrollRight = v; }

    // 選到的那一列要在看得見的範圍裡
    private void EnsureVisible(int side)
    {
        var sel = Sel(side);
        var scroll = ScrollOf(side);
        if (sel >= 0)
        {
            if (sel < scroll) scroll = sel;
            if (sel >= scroll + Capacity) scroll = sel - Capacity + 1;
        }
        SetScroll(side, Math.Clamp(scroll, 0, Math.Max(0, Side(side).Count - Capacity)));
    }

    private void Move(int delta)
    {
        var entries = Side(active);
        var sel = Sel(active);
        if (sel < 0) return;
        var next = sel;
        do { next += delta; } while (next >= 0 && next < entries.Count && entries[next].Item == null);
        if (next < 0 || next >= entries.Count) return;
        SetSel(active, next);
        EnsureVisible(active);
        Draw();
    }

    private void Change(int delta)
    {
        if (Sel(active) is < 0) return;
        var entry = Side(active)[Sel(active)];
        if (entry.Item is not { } item || !entry.Selectable) return;
        var chosen = Chosen(active);
        var next = Math.Clamp(chosen.GetValueOrDefault(item) + delta, 0, item.Count);
        if (next == 0) chosen.Remove(item);
        else chosen[item] = next;
        Draw();
    }

    private void ToggleAll()
    {
        if (Sel(active) is < 0) return;
        var entry = Side(active)[Sel(active)];
        if (entry.Item is not { } item || !entry.Selectable) return;
        var chosen = Chosen(active);
        if (chosen.GetValueOrDefault(item) == item.Count) chosen.Remove(item);
        else chosen[item] = item.Count;
        Draw();
    }

    private void SwitchSide()
    {
        active = 1 - active;
        EnsureVisible(active);
        Draw();
    }

    private List<(GameObject Item, int Count)> BuyList() =>
        buy.Where(kv => kv.Value > 0).Select(kv => (kv.Key, kv.Value)).ToList();
    private List<(GameObject Item, int Count)> SellList() =>
        sell.Where(kv => kv.Value > 0).Select(kv => (kv.Key, kv.Value)).ToList();

    private int Balance() => game.TradeBalance(BuyList(), SellList());
    private double BuyTotal() => BuyList().Sum(p => game.BuyPrice(p.Item) * p.Count);
    private double SellTotal() => SellList().Sum(p => game.SellPrice(p.Item) * p.Count);

    // 成交後的負重：身上的加上要買的、扣掉要賣的（一疊按比例算）
    private int ProjectedWeight()
    {
        static int WeightOf((GameObject Item, int Count) p) => (int)Math.Round((double)p.Item.Weight * p.Count / Math.Max(1, p.Item.Count));
        return game.Player.CarriedWeight + BuyList().Sum(WeightOf) - SellList().Sum(WeightOf);
    }

    // 按成交：先問一次，答是才真的搬東西；冒險者錢幣不夠由 Trade 寫訊息、不成交
    private void Offer()
    {
        if (confirm != null) return;
        var buyList = BuyList();
        var sellList = SellList();
        if (buyList.Count == 0 && sellList.Count == 0) return;
        var diff = Balance();
        if (diff > 0) Ask($"你付 {diff} 枚錢幣，成交嗎？", () => Settle(false));
        else if (diff < 0)
        {
            var coins = GameState.CoinsOf(trader);
            if (coins < -diff) Ask($"{trader.Name}只有 {coins} 枚錢幣，不夠付。照樣成交嗎？", () => Settle(true));
            else Ask($"對方付 {-diff} 枚錢幣，成交嗎？", () => Settle(false));
        }
        else Ask("你付 0 枚錢幣，成交嗎？", () => Settle(false));
    }

    private void Ask(string question, Action yes)
    {
        confirm = question;
        confirmYes = yes;
        Draw();
    }

    private void CancelConfirm()
    {
        confirm = null;
        confirmYes = null;
        Draw();
    }

    private void Settle(bool acceptShort)
    {
        confirm = null;
        confirmYes = null;
        var ok = game.Trade(trader, BuyList(), SellList(), acceptShort);
        if (ok) BuildLists();
        changed();
        Draw();
    }

    public void Press(Keyboard k)
    {
        if (confirm != null)
        {
            if (k.IsKeyPressed(Keys.Y) || k.IsKeyPressed(Keys.Enter)) { confirmYes?.Invoke(); return; }
            if (k.IsKeyPressed(Keys.N) || k.IsKeyPressed(Keys.Escape)) { CancelConfirm(); return; }
            return;
        }
        if (k.IsKeyPressed(Keys.Escape)) { close(); return; }
        if (k.IsKeyPressed(Keys.O)) { Offer(); return; }
        if (k.IsKeyPressed(Keys.Enter)) { ToggleAll(); return; }
        if (k.IsKeyPressed(Keys.OemPlus) || NumPadKeys.Pressed(k, Keys.Add)) { Change(1); return; }
        if (k.IsKeyPressed(Keys.OemMinus) || NumPadKeys.Pressed(k, Keys.Subtract)) { Change(-1); return; }
        if (k.IsKeyPressed(Keys.Up) || NumPadKeys.Pressed(k, Keys.NumPad8)) { Move(-1); return; }
        if (k.IsKeyPressed(Keys.Down) || NumPadKeys.Pressed(k, Keys.NumPad2)) { Move(1); return; }
        if (k.IsKeyPressed(Keys.Left) || NumPadKeys.Pressed(k, Keys.NumPad4)) { if (active != 0) SwitchSide(); return; }
        if (k.IsKeyPressed(Keys.Right) || NumPadKeys.Pressed(k, Keys.NumPad6)) { if (active != 1) SwitchSide(); return; }
    }

    private void Draw()
    {
        this.Clear();
        UiText.Box(this, 0, 0, Cols, Rows, Palette.Of(DfColor.Yellow));
        UiText.Print(this, 2, 1, "交易", Color.White);
        UiText.Print(this, LeftX + 1, 2, trader.Name, Palette.Of(DfColor.Yellow), HalfW);
        UiText.Print(this, RightX + 1, 2, "你", Palette.Of(DfColor.LightCyan), HalfW);
        for (var y = 2; y < Rows - 1; y++) UiText.VLine(this, DividerX, y, Separator);
        DrawSide(left, 0, LeftX, selLeft, scrollLeft);
        DrawSide(right, 1, RightX, selRight, scrollRight);
        DrawFooter();
    }

    private void DrawSide(List<Entry> entries, int side, int x0, int sel, int scroll)
    {
        for (var i = 0; i < Capacity && scroll + i < entries.Count; i++)
        {
            var index = scroll + i;
            var entry = entries[index];
            var y = RowTop + i;
            if (!entry.Header && side == active && index == sel) UiText.FillRow(this, y, x0, x0 + HalfW, SelectedBg);
            if (entry.Header)
            {
                UiText.Print(this, x0 + NameRel, y, entry.Text, Palette.Of(DfColor.LightGray), HalfW - 2);
                continue;
            }
            var item = entry.Item!;
            var n = Chosen(side).GetValueOrDefault(item);
            var price = side == 0 ? game.BuyPrice(item) : game.SellPrice(item);
            var fg = entry.Selectable ? Color.White : Palette.Of(DfColor.DarkGray);
            UiText.Print(this, x0 + NameRel, y, game.DisplayName(item), fg, NameWidth);
            PrintRight(x0 + PriceEndRel, y, price.ToString("0.0", CultureInfo.InvariantCulture), fg);
            PrintRight(x0 + WeightEndRel, y, $"重{item.Weight}", fg);
            UiText.Print(this, x0 + MinusRel, y, "-", Palette.Of(entry.Selectable && n > 0 ? DfColor.LightGreen : DfColor.DarkGray));
            PrintRight(x0 + CountEndRel, y, n.ToString(), n > 0 ? Palette.Of(DfColor.Yellow) : Palette.Of(DfColor.DarkGray));
            UiText.Print(this, x0 + PlusRel, y, "+", Palette.Of(entry.Selectable && n < item.Count ? DfColor.LightGreen : DfColor.DarkGray));
        }
    }

    // 靠右對齊，最後一格在 endX
    private void PrintRight(int endX, int y, string s, Color fg) => UiText.Print(this, endX - UiText.Width(s) + 1, y, s, fg);

    private void DrawFooter()
    {
        var diff = Balance();
        var summary = diff > 0 ? $"你付 {diff} 枚" : diff < 0 ? $"對方付 {-diff} 枚" : "剛好";
        var buyTotal = BuyTotal().ToString("0.0", CultureInfo.InvariantCulture);
        var sellTotal = SellTotal().ToString("0.0", CultureInfo.InvariantCulture);
        UiText.Print(this, 2, TotalsY, $"合計　買 {buyTotal}　賣 {sellTotal}　差額　{summary}", Color.White);
        var head = $"錢幣　你 {game.Coins}　{trader.Name} {GameState.CoinsOf(trader)}　成交後負重 ";
        var weight = ProjectedWeight();
        var x = 2 + UiText.Print(this, 2, CoinsY, head, Color.White);
        UiText.Print(this, x, CoinsY, $"{weight}/{game.Player.MaxCarriedWeight}", weight > game.Player.MaxCarriedWeight ? OverWeight : Color.White);
        if (confirm != null)
        {
            UiText.Print(this, 2, HelpY, confirm, Palette.Of(DfColor.Yellow));
            Button(TradeButtonX, ButtonsY, "是");
            Button(LeaveButtonX, ButtonsY, "否");
        }
        else
        {
            UiText.Print(this, 2, HelpY, "[↑↓]選　[←→]換欄　[+][-]加減　[Enter]整疊　[O]成交　[Esc]離開", Palette.Of(DfColor.DarkGray));
            Button(TradeButtonX, ButtonsY, "成交");
            Button(LeaveButtonX, ButtonsY, "離開");
        }
    }

    private void Button(int x, int y, string text)
    {
        UiText.FillRow(this, y, x, x + ButtonWidth, ButtonBg);
        UiText.Print(this, x + (ButtonWidth - UiText.Width(text)) / 2, y, text, Color.White);
    }

    private static bool Hits(int mx, int my, int bx, int by) => my == by && mx >= bx && mx < bx + ButtonWidth;

    private void ScrollBy(int side, int by)
    {
        var next = Math.Clamp(ScrollOf(side) + by, 0, Math.Max(0, Side(side).Count - Capacity));
        if (next == ScrollOf(side)) return;
        SetScroll(side, next);
        Draw();
    }

    public override bool ProcessMouse(MouseScreenObjectState state)
    {
        if (!state.IsOnScreenObject) return base.ProcessMouse(state);
        var (mx, my) = (state.CellPosition.X, state.CellPosition.Y);
        if (state.Mouse.ScrollWheelValueChange != 0)
        {
            ScrollBy(mx < DividerX ? 0 : 1, state.Mouse.ScrollWheelValueChange > 0 ? -3 : 3);
            return true;
        }
        if (!state.Mouse.LeftClicked) return true;
        if (confirm != null)
        {
            if (Hits(mx, my, TradeButtonX, ButtonsY)) confirmYes?.Invoke();
            else if (Hits(mx, my, LeaveButtonX, ButtonsY)) CancelConfirm();
            return true;
        }
        if (Hits(mx, my, TradeButtonX, ButtonsY)) { Offer(); return true; }
        if (Hits(mx, my, LeaveButtonX, ButtonsY)) { close(); return true; }
        if (my < RowTop || my >= RowTop + Capacity) return true;
        var side = mx < DividerX ? 0 : 1;
        var x0 = side == 0 ? LeftX : RightX;
        var rel = mx - x0;
        var entries = Side(side);
        var index = ScrollOf(side) + (my - RowTop);
        if (index < 0 || index >= entries.Count) return true;
        var entry = entries[index];
        active = side;
        if (entry.Item == null) { Draw(); return true; }
        SetSel(side, index);
        if (rel == MinusRel && entry.Selectable) Change(-1);
        else if (rel == PlusRel && entry.Selectable) Change(1);
        else Draw();
        return true;
    }
}
