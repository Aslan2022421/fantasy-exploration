namespace FantasyExploration.Engine;

// 付錢請鐵匠修壞掉或生鏽的東西（照 Qud 的 TradeUI.DoVendorRepair、Broken、Rusted）：不花時間，兩種一次修好，剩多少生命不變
public sealed partial class GameState
{
    // 這個人修得了：藍圖標籤 Repairs，而且東西真的壞了或生鏽了
    public bool CanRepair(GameObject trader, GameObject item) => trader.BlueprintTag("Repairs") != null && item.IsBusted;

    // 收幾枚：5 加上沒壞時的價值的 1/25（捨去小數），至少 5，再乘幾個；不看自我與聲望
    public static int RepairCost(GameObject item)
    {
        // 壞掉、生鏽各只剩 1%，兩個都有就還原兩次
        var sound = Math.Round(item.ValueEach * (item.IsBroken ? 100 : 1) * (item.IsRusted ? 100 : 1), 6);
        return Math.Max(5 + (int)(sound / 25), 5) * item.Count;
    }

    // 付錢修；回傳有沒有成
    public bool PayToRepair(GameObject trader, GameObject item)
    {
        if (PlayerDead || item.Holder != Player && item.Holder != trader || !CanTrade(trader, out _) || !CanRepair(trader, item)) return false;
        var cost = RepairCost(item);
        if (Coins < cost)
        {
            Log.Add($"你的錢幣不夠，還差 {cost - Coins} 枚。");
            return false;
        }
        MoveCurrency(cost, Bag, trader.GetPart<Inventory>()!);
        item.Repair();
        Log.Add($"你付了 {cost} 枚錢幣，{trader.Name}修好了{item.PlainName}。");
        return true;
    }
}
