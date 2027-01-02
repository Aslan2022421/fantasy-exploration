using System.Globalization;
using FantasyExploration.Engine;
using SadConsole;
using SadRogue.Primitives;

namespace FantasyExploration.Game;

// 交易畫面怎麼畫：欄名、兩欄的東西、最下面的合計與按鈕
internal sealed partial class TradeWindow
{
    private static Color ColumnName => Palette.Of(DfColor.DarkGray);

    private void Draw()
    {
        this.Clear();
        UiText.Box(this, 0, 0, Cols, Rows, Palette.Of(DfColor.Yellow));
        UiText.Print(this, 2, 1, "交易", Color.White);
        // 選到有附加特性的：名稱那一欄放不下，全名與效果寫在這裡
        if (Sel(active) >= 0 && Side(active)[Sel(active)].Item is { } chosen && chosen.HasPart<ItemMods>())
            UiText.Print(this, 8, 1, string.Join("　", MenuHost.ModLines(chosen).Prepend(chosen.FullName)), Palette.OfQud('C'), Cols - 10);
        if (!trader.IsCompanion && Sel(active) >= 0 && Side(active)[Sel(active)].Item is { } goods && goods.HasTag(GameState.EverydayTag))
            UiText.Print(this, 8, 1, game.PriceReason(goods, active == 0), Palette.OfQud('C'), Cols - 10);
        UiText.Print(this, LeftX + 1, 2, trader.Name, Palette.Of(DfColor.Yellow), HalfW);
        UiText.Print(this, RightX + 1, 2, "你", Palette.Of(DfColor.LightCyan), HalfW);
        foreach (var x0 in new[] { LeftX, RightX })
        {
            PrintRight(x0 + PriceEndRel, 2, "單價", ColumnName);
            PrintRight(x0 + WeightEndRel, 2, "重量", ColumnName);
            PrintRight(x0 + CountEndRel, 2, "數量", ColumnName);
        }
        for (var y = 2; y < RowTop + Capacity; y++) UiText.VLine(this, DividerX, y, Separator);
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
            var lit = !entry.Header && side == active && index == sel;
            if (lit) UiText.FillRow(this, y, x0, x0 + HalfW, SelectedBg);
            // 分類，或那一邊什麼都沒有
            if (entry.Item == null)
            {
                UiText.Print(this, x0 + HeaderRel, y, entry.Text, Palette.Of(DfColor.LightGray), HalfW - 2);
                continue;
            }
            var item = entry.Item!;
            var n = Chosen(side).GetValueOrDefault(item);
            var price = side == 0 ? game.BuyPrice(item, trader) : game.SellPrice(item, trader);
            var dim = Palette.Dimmed(lit);
            var fg = entry.Selectable ? Color.White : dim;
            UiText.PrintName(this, x0 + NameRel, y, MenuHost.Fit(game.ShownName(item), item, NameWidth), fg, NameWidth);
            PrintRight(x0 + PriceEndRel, y, Money(price), fg);
            PrintRight(x0 + WeightEndRel, y, item.Weight.ToString(), fg);
            UiText.Print(this, x0 + MinusRel, y, "-", entry.Selectable && n > 0 ? Palette.Of(DfColor.LightGreen) : dim);
            PrintRight(x0 + CountEndRel, y, n.ToString(), n > 0 ? Palette.Of(DfColor.Yellow) : dim);
            UiText.Print(this, x0 + PlusRel, y, "+", entry.Selectable && n < item.Count ? Palette.Of(DfColor.LightGreen) : dim);
        }
    }

    // 兩位小數（照 Qud 的 TradeUI.FormatPrice）
    private static string Money(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    // 靠右對齊，最後一格在 endX
    private void PrintRight(int endX, int y, string s, Color fg) => UiText.Print(this, endX - UiText.Width(s) + 1, y, s, fg);

    private double BuyTotal() => game.TradeTotal(BuyList(), trader, true);
    private double SellTotal() => game.TradeTotal(SellList(), trader, false);

    // 成交後的負重：身上的加上要買的、扣掉要賣的（按拆開與合併後的整捆算）
    private int ProjectedWeight() => GameState.WeightAfterTrade(game.Player, BuyList(), SellList());

    private void DrawFooter()
    {
        if (trader.IsCompanion)
        {
            int load = GameState.WeightAfterTrade(trader, SellList(), BuyList());
            UiText.Print(this, 2, TotalsY, $"成交後同伴負重 {load}/{trader.MaxCarriedWeight}",
                load > trader.MaxCarriedWeight ? Warning : Color.White);
        }
        else
        {
            var diff = Balance();
            var summary = diff > 0 ? $"你付 {diff} 枚" : diff < 0 ? $"對方付 {-diff} 枚" : "剛好";
            var buyTotal = Money(BuyTotal());
            var sellTotal = Money(SellTotal());
            var end = 2 + UiText.Print(this, 2, TotalsY, $"合計　買 {buyTotal}　賣 {sellTotal}　差額　{summary}", Color.White);
            if (game.CoinsShort(BuyList(), SellList(), trader) is > 0 and var missing) UiText.Print(this, end, TotalsY, $"　還差 {missing} 枚", Warning);
        }
        var head = $"錢幣　你 {game.Coins}　{trader.Name} {GameState.CoinsOf(trader)}　成交後負重 ";
        var weight = ProjectedWeight();
        var x = 2 + UiText.Print(this, 2, CoinsY, head, Color.White);
        UiText.Print(this, x, CoinsY, $"{weight}/{game.Player.MaxCarriedWeight}", weight > game.Player.MaxCarriedWeight ? Warning : Color.White);
        if (confirm != null)
        {
            UiText.Print(this, 2, HelpY, confirm, Palette.Of(DfColor.Yellow));
            Button(TradeButtonX, ButtonsY, "是");
            Button(LeaveButtonX, ButtonsY, "否");
        }
        else
        {
            UiText.Print(this, 2, HelpY, "[↑↓]選　[←→]換欄　[+][-]加減　[Enter]整疊　[O]成交　[Esc]離開" + (Identifiable == null ? "" : "　[I]鑑定") + (Repairable == null ? "" : "　[R]修理"), Palette.Of(DfColor.DarkGray));
            if (Identifiable != null) Button(IdentifyButtonX, ButtonsY, "鑑定");
            if (Repairable != null) Button(RepairButtonX, ButtonsY, "修理");
            Button(TradeButtonX, ButtonsY, "成交");
            Button(LeaveButtonX, ButtonsY, "離開");
        }
    }

    private void Button(int x, int y, string text)
    {
        UiText.FillRow(this, y, x, x + ButtonWidth, ButtonBg);
        UiText.Print(this, x + (ButtonWidth - UiText.Width(text)) / 2, y, text, Color.White);
    }
}
