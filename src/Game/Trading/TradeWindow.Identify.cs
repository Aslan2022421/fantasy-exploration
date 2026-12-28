using FantasyExploration.Engine;

namespace FantasyExploration.Game;

// 交易畫面裡付錢請商人鑑定（照 Qud 的 TradeUI.DoVendorExamine）：選到不認得的東西時才有這個按鈕，按 I 或點它
internal sealed partial class TradeWindow
{
    private const int IdentifyButtonX = 46;

    // 選到的那一樣，商人認得出來的；沒有是 null
    private GameObject? Identifiable => Sel(active) >= 0 && Side(active)[Sel(active)].Item is { } item && game.CanIdentify(trader, item) ? item : null;

    private void AskIdentify()
    {
        if (Identifiable is not { } item) return;
        Ask($"請{trader.Name}鑑定{item.PlainName}要付 {GameState.IdentifyCost(item)} 枚錢幣。要鑑定嗎？", () =>
        {
            game.PayToIdentify(trader, item);
            changed();
            CancelConfirm();
        });
    }
}
