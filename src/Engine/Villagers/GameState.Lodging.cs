namespace FantasyExploration.Engine;

// 在旅店租床（使用者定）：跟櫃台付一次錢，從那時起一天之內，那家旅店的客床隨便睡幾次，每次等於長休，沒有其他好處。
// 租到第幾回合記在冒險者的標籤上，跟著存檔走；躺下時還沒到期就讓他睡完
public sealed partial class GameState
{
    // DF 一晚 20 枚，換成我們的 5 枚（design/plan/world.md「經濟」）。台詞 lodge 裡也寫了五枚，要改一起改
    public const int InnPrice = 5;

    // 租一次多久
    public const int InnTurns = Calendar.TurnsPerDay;

    private static string PaidTag(Zone zone) => $"InnPaid:{zone.WX}.{zone.WY}";

    // 這個人租不租床：旅店的老闆與夜班的，樓上有客房。看樓下真的有沒有上樓的樓梯，不看格局：以前的存檔裡有沒做二樓的旅店
    public bool RentsBeds(GameObject who) => VillageBuilder.IsInnStaff(who) && who.Zone is { } zone
        && World.Zones.GetValueOrDefault(ZoneManager.MakeId(zone.WX, zone.WY, Zone.SurfaceZ)) is { } hall && hall.AllObjects().Any(o => o.HasPart<StairsUp>());

    // 這一家租到什麼時候；沒租或到期了是 null
    private Calendar? RentedUntil(Zone? zone) =>
        zone != null && Player.Tags.TryGetValue(PaidTag(zone), out var t) && long.Parse(t) is var end && end > TurnsSurvived ? Calendar.At(World.WorldSeed, end) : null;

    public bool PaidForBed(GameObject keeper) => RentedUntil(keeper.Zone) != null;

    public static bool IsGuestBed(GameObject bed) => bed.Blueprint == VillageBuilder.InnBed;

    // 這張是租下來的客床
    public bool IsRented(GameObject bed) => IsGuestBed(bed) && RentedUntil(bed.Zone) != null;

    // 查看客床時寫的：租到幾點，或是要先租；不是客床是空的
    public string LodgingTextOf(GameObject bed) => !IsGuestBed(bed) ? ""
        : RentedUntil(bed.Zone) is { } end ? $"客房的床，你租到{DayOf(end)} {end.TimeText}。" : "這是客房的床，要先跟老闆租。";

    private string DayOf(Calendar when) => when.Ticks / Calendar.TurnsPerDay == Now.Ticks / Calendar.TurnsPerDay ? "今天" : "明天";

    // 櫃台的人說租到什麼時候，用講話的說法：「明天早上六點半」
    internal string SpokenRent(GameObject keeper)
    {
        if (RentedUntil(keeper.Zone) is not { } end) return "";
        var part = end.Hour switch { < 5 => "凌晨", < 11 => "早上", < 13 => "中午", < 18 => "下午", _ => "晚上" };
        var hour = "十二,一,兩,三,四,五,六,七,八,九,十,十一".Split(',')[end.Hour % 12];
        return $"{DayOf(end)}{part}{hour}點{(end.Minute >= 30 ? "半" : "")}";
    }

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
        Player.Tags[PaidTag(keeper.Zone!)] = (TurnsSurvived + InnTurns).ToString();
        var end = RentedUntil(keeper.Zone)!.Value;
        Log.Add($"你付了 {InnPrice} 枚錢幣，客房租到{DayOf(end)} {end.TimeText}。");
        return true;
    }
}
