using FantasyExploration.Engine;
using SadConsole;
using SadConsole.Input;
using SadRogue.Primitives;
using Console = SadConsole.Console;

namespace FantasyExploration.Game;

// 交易畫面（V4）：左右兩欄，左邊對方、右邊自己，各自照分類排，分類一行、東西一行（名稱、單價兩位小數、重量、選了幾個）。
// 操作（自訂）：上下選、左右換欄、+ 加一、- 減一、Enter 整疊選或取消、O 成交、Esc 離開；滑鼠點一列選它，
// 點 +/-、成交、離開都有反應，滾輪捲動。最下面寫兩邊合計、差額、兩邊的錢幣、成交後負重（超過變紅）。
// 按成交先問一次，成交後留在畫面、選的歸零。選到不認得的東西時按 I 付錢請商人鑑定，選到壞掉的按 R 付錢請鐵匠修
internal sealed partial class TradeWindow : Console
{
    public const int Cols = 96, Rows = 24;
    private const int DividerX = 47;
    private const int RowTop = 3, Capacity = 16;
    private const int TotalsY = 19, CoinsY = 20, HelpY = 21, ButtonsY = 22;
    private const int LeftX = 1, RightX = 48, HalfW = 44;
    // 一列裡的相對位置（相對半欄起點）：東西比分類縮排兩格，名稱 17 格，單價、重量靠右對齊，再來是 - 數量 +
    private const int HeaderRel = 1, NameRel = 3, NameWidth = 17, PriceEndRel = 26, WeightEndRel = 32, MinusRel = 35, CountEndRel = 39, PlusRel = 41;
    private const int TradeButtonX = 60, LeaveButtonX = 74, ButtonWidth = 10;

    private static readonly Color SelectedBg = new(0, 70, 110);
    private static readonly Color ButtonBg = new(30, 80, 60);
    private static readonly Color Separator = new(90, 90, 90);
    private static readonly Color Warning = Palette.Of(DfColor.LightRed);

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
    // 已經問過「很重要」的東西
    private readonly HashSet<GameObject> warned = new();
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

    // 兩邊的東西重列一次（成交之後也要重列），選的通通歸零，停在原本那一列附近
    private void BuildLists()
    {
        game.RememberPrices(trader);
        left.Clear();
        right.Clear();
        AddEntries(left, traderBag.Objects, buying: true);
        AddEntries(right, myBag.Objects.Concat(game.Body.Equipped.Values.Distinct()), buying: false);
        selLeft = NearestItem(left, selLeft);
        selRight = NearestItem(right, selRight);
        buy.Clear();
        sell.Clear();
        EnsureVisible(0);
        EnsureVisible(1);
    }

    // 離 index 最近、有東西的那一列；一樣都沒有是 -1
    private static int NearestItem(List<Entry> entries, int index) =>
        Enumerable.Range(0, entries.Count).Where(i => entries[i].Item != null).DefaultIfEmpty(-1).MinBy(i => Math.Abs(i - index));

    // 分類一行、東西一行（順序見 ItemSorting）
    private void AddEntries(List<Entry> entries, IEnumerable<GameObject> items, bool buying)
    {
        foreach (var (category, group) in ItemSorting.ByCategory(items))
        {
            entries.Add(new Entry { Header = true, Text = category });
            foreach (var o in group)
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

    // 翻一頁，停在有東西的那一列
    private void MovePage(int delta)
    {
        if (Sel(active) < 0) return;
        SetSel(active, NearestItem(Side(active), Sel(active) + delta * (Capacity - 1)));
        EnsureVisible(active);
        Draw();
    }

    private void Change(int delta)
    {
        if (Sel(active) is < 0) return;
        var entry = Side(active)[Sel(active)];
        if (entry.Item is not { } item || !entry.Selectable) return;
        var chosen = Chosen(active);
        SetChosen(item, Math.Clamp(chosen.GetValueOrDefault(item) + delta, 0, item.Count));
    }

    // 改選了幾個；選到自己標記重要的東西先問，這次開著畫面同一樣只問一次（照 Qud 的 TradeScreen.setHowManySelected）
    private void SetChosen(GameObject item, int count)
    {
        var chosen = Chosen(active);
        if (count == chosen.GetValueOrDefault(item)) return;
        if (active == 1 && item.IsImportant && !warned.Contains(item))
        {
            Ask($"{item.BaseName}很重要。真的要賣掉嗎？", () => { warned.Add(item); CancelConfirm(); SetChosen(item, count); });
            return;
        }
        if (count == 0) chosen.Remove(item);
        else chosen[item] = count;
        Draw();
    }

    private void ToggleAll()
    {
        if (Sel(active) is < 0) return;
        var entry = Side(active)[Sel(active)];
        if (entry.Item is not { } item || !entry.Selectable) return;
        var chosen = Chosen(active);
        SetChosen(item, chosen.GetValueOrDefault(item) == item.Count ? 0 : item.Count);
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

    private int Balance() => game.TradeBalance(BuyList(), SellList(), trader);

    // 按成交：冒險者錢幣不夠就不問，由 Trade 寫訊息；不然問一次付多少，答是才真的搬東西
    private void Offer()
    {
        if (confirm != null) return;
        var buyList = BuyList();
        var sellList = SellList();
        if (buyList.Count == 0 && sellList.Count == 0) return;
        if (trader.IsCompanion && sellList.Count > 0 && GameState.WeightAfterTrade(trader, sellList, buyList) > trader.MaxCarriedWeight)
        {
            Ask($"{trader.Name}會超重，走不動也跟不上你。還要交給他嗎？", () => Settle(false));
            return;
        }
        if (game.CoinsShort(buyList, sellList, trader) > 0) { Settle(false); return; }
        var diff = Balance();
        if (diff > 0) Ask($"你付 {diff} 枚錢幣，成交嗎？", () => Settle(false));
        else if (diff < 0)
        {
            var coins = Math.Max(0, GameState.FundsAfter(trader, BuyList(), SellList()));
            if (coins < -diff && game.BarterOffer(trader, buyList, sellList) is { Count: > 0 } goods)
            {
                Ask($"對方只有 {coins} 枚。要把當地貨加進清單，抵一部分貨款嗎？", () =>
                {
                    foreach (var (item, count) in goods) buy[item] = buy.GetValueOrDefault(item) + count;
                    CancelConfirm();
                });
            }
            else if (coins < -diff) Ask($"{trader.Name}只有 {coins} 枚錢幣，不夠付。照樣成交嗎？", () => Settle(true));
            else Ask($"對方付 {-diff} 枚錢幣，成交嗎？", () => Settle(false));
        }
        else Ask("兩邊剛好，不用付錢幣。成交嗎？", () => Settle(false));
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
        if (k.IsKeyPressed(Keys.I)) { AskIdentify(); return; }
        if (k.IsKeyPressed(Keys.R)) { AskRepair(); return; }
        if (k.IsKeyPressed(Keys.Enter)) { ToggleAll(); return; }
        if (k.IsKeyPressed(Keys.OemPlus) || NumPadKeys.Pressed(k, Keys.Add)) { Change(1); return; }
        if (k.IsKeyPressed(Keys.OemMinus) || NumPadKeys.Pressed(k, Keys.Subtract)) { Change(-1); return; }
        if (k.IsKeyPressed(Keys.Up) || NumPadKeys.Pressed(k, Keys.NumPad8)) { Move(-1); return; }
        if (k.IsKeyPressed(Keys.Down) || NumPadKeys.Pressed(k, Keys.NumPad2)) { Move(1); return; }
        if (k.IsKeyPressed(Keys.PageUp)) { MovePage(-1); return; }
        if (k.IsKeyPressed(Keys.PageDown)) { MovePage(1); return; }
        if (k.IsKeyPressed(Keys.Left) || NumPadKeys.Pressed(k, Keys.NumPad4)) { if (active != 0) SwitchSide(); return; }
        if (k.IsKeyPressed(Keys.Right) || NumPadKeys.Pressed(k, Keys.NumPad6)) { if (active != 1) SwitchSide(); return; }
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
            ScrollBy(mx < DividerX ? 0 : 1, state.Mouse.ScrollWheelValueChange > 0 ? 3 : -3);
            return true;
        }
        if (!state.Mouse.LeftClicked) return true;
        if (confirm != null)
        {
            if (Hits(mx, my, TradeButtonX, ButtonsY)) confirmYes?.Invoke();
            else if (Hits(mx, my, LeaveButtonX, ButtonsY)) CancelConfirm();
            return true;
        }
        if (Identifiable != null && Hits(mx, my, IdentifyButtonX, ButtonsY)) { AskIdentify(); return true; }
        if (Repairable != null && Hits(mx, my, RepairButtonX, ButtonsY)) { AskRepair(); return true; }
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
