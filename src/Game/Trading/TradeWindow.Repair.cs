using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 交易畫面裡付錢請鐵匠修東西（照 Qud 的 TradeUI.DoVendorRepair）：選到壞掉的東西時才有這個按鈕，按 R 或點它
internal sealed partial class TradeWindow
{
    private const int RepairButtonX = 32;

    // 選到的那一樣，對方修得了的；沒有是 null
    private GameObject? Repairable => Sel(active) >= 0 && Side(active)[Sel(active)].Item is { } item && game.CanRepair(trader, item) ? item : null;

    private void AskRepair()
    {
        if (Repairable is not { } item) return;
        Ask($"請{trader.Name}修{item.PlainName}要付 {GameState.RepairCost(item)} 枚錢幣。要修嗎？", () =>
        {
            game.PayToRepair(trader, item);
            changed();
            CancelConfirm();
        });
    }
}
