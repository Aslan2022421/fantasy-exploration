namespace FantasyExploration.Engine;

// 在旅店租床（使用者定）：跟老闆付一次錢，可以在那家旅店的客床睡一次，等於長休，沒有其他好處。
// 付過的記在冒險者的標籤上，跟著存檔走；睡下去就用掉，提早醒來也算
public sealed partial class GameState
{
    // DF 一晚 20 枚，換成我們的 5 枚（design/plan/world.md「經濟」）。台詞 lodge 裡也寫了五枚，要改一起改
    public const int InnPrice = 5;

    private static string PaidTag(Zone zone) => $"InnPaid:{zone.WX}.{zone.WY}";

    // 這個人租不租床：旅店的老闆，樓上有客房
    public bool RentsBeds(GameObject who) => who.Blueprint == VillageBuilder.Innkeeper && who.Zone is { } zone && World.HasLevel(zone.WX, zone.WY, InnUpstairs.Z);

    // 這家付過了、還沒睡
    public bool PaidForBed(GameObject keeper) => keeper.Zone is { } zone && Player.HasTag(PaidTag(zone));

    // 這張是付過錢的客床
    public bool IsRented(GameObject bed) => bed.Blueprint == VillageBuilder.InnBed && bed.Zone is { } zone && Player.HasTag(PaidTag(zone));

    // 付錢；錢不夠是 false
    public bool RentBed(GameObject keeper)
    {
        if (!RentsBeds(keeper) || PaidForBed(keeper) || Coins < InnPrice) return false;
        var left = InnPrice;
        foreach (var o in Bag.Objects.Where(o => o.HasTag("Currency")).ToList())
        {
            if (left <= 0) break;
            var part = o.Split(Math.Min(left, o.Count));
            if (part == o) Bag.Objects.Remove(o);
            left -= part.Count;
        }
        Pay(keeper, InnPrice);
        Player.Tags[PaidTag(keeper.Zone!)] = "1";
        Log.Add($"你付了 {InnPrice} 枚錢幣，租了一晚。");
        return true;
    }

    internal void UseRentedBed(GameObject bed) => Player.Tags.Remove(PaidTag(bed.Zone!));
}
