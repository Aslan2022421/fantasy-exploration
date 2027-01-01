namespace FantasyExploration.Engine;

// 村民閒下來做什麼（使用者定：盡量減少沒有意義的走動）：有事才出門，做了就做一陣子，沒事留在原地或回家坐著，不在村裡隨便走。
// 白天去工作（GameState.Working）或喝酒（GameState.Tavern）；傍晚去旅店，坐不下的到廣場兩個兩個聊天，快十點才回家。
// 工作、喝酒多久是自訂的
public sealed partial class GameState
{
    private const string ToChat = "Chat";

    private const int WorkTurns = 3 * Calendar.TurnsPerHour, WorkSpread = 2 * Calendar.TurnsPerHour,
        DrinkTurns = 3 * Calendar.TurnsPerHour / 2, DrinkSpread = Calendar.TurnsPerHour;

    // 傍晚的喝酒與聊天，在睡覺時間之前這麼多回合內陸續散場
    private const int LeaveEarly = Calendar.TurnsPerHour / 2;

    // 不是守著一個地方的村民
    internal static bool IsVillager(GameObject c) => c.BlueprintTag("Shopper") != null && !c.IsTrader && !c.HasTag("Notable");

    // 從現在做到第幾回合：白天最晚到天黑收工，傍晚到快睡覺
    private int BusyTill(int turns, int spread)
    {
        var (now, t) = ((int)Actions.Turns, Now.TurnOfDay);
        if (!Now.IsDay) return now + Math.Max(1, Bedtime - LeaveEarly + rng.Next(LeaveEarly) - t);
        return now + Math.Min(turns + rng.Next(spread), Now.TurnsUntilNight);
    }

    // 工作、喝酒、聊天做到一半：留在那裡。做完了收拾，坐旅店的把位子讓出來
    internal bool StayBusy(GameObject c, Brain brain)
    {
        if (brain.BusyUntil == 0) return false;
        var working = c.GetEffect<WorkingEffect>();
        var sitting = c.GetEffect<SittingEffect>();
        if (Actions.Turns < brain.BusyUntil && !ShouldSleep(c, brain) && (sitting?.Seat != null || working != null && (working.Does != Chatting || HasPartner(c))))
        {
            brain.Pause(rng.Next(10));
            return true;
        }
        // 白天就坐在旅店的，天黑了繼續坐，不起來換椅子
        if (sitting?.Seat?.Blueprint == VillageBuilder.TavernChair && IsEvening(brain) && Now.TurnOfDay < Bedtime - LeaveEarly && OpenTavern(c.Zone!) != null)
        {
            brain.KeepBusy(BusyTill(0, 1));
            brain.Pause(rng.Next(10));
            return true;
        }
        brain.KeepBusy(0);
        if (working != null) c.RemoveEffect(working);
        // 做好的馬上送去店裡
        if (sitting == null) return !ShouldSleep(c, brain) && GoDeliver(c, brain);
        c.RemoveEffect(sitting);
        // 喝完先去做別的，不馬上又坐回去
        return !ShouldSleep(c, brain) && (GoWorking(c, brain) || GoHome(c, brain));
    }

    // 去做下一件事
    internal bool SpendTime(GameObject c, Brain brain) =>
        IsEvening(brain) ? GoDrinking(c, brain) || GoChatting(c, brain) || GoHome(c, brain) : GoSomewhere(c, brain) || GoHome(c, brain);

    // ---- 聊天 ----

    private const string Chatting = "聊天";

    // 旁邊有人一起聊，或對方還在走過來
    private bool HasPartner(GameObject c) =>
        c.Zone!.Creatures.Any(o => o != c && !o.IsDead && (o.GetEffect<WorkingEffect>()?.Does == Chatting ? Gap(c, o.X, o.Y) <= 1
            : o.GetPart<Brain>() is { Errand: ToChat } b && Gap(c, b.ErrandX, b.ErrandY) <= 1));

    // 傍晚找一個也閒著的人，兩個一起走到廣場上
    private bool GoChatting(GameObject c, Brain brain)
    {
        if (!IsVillager(c) || !IsEvening(brain) || Now.TurnOfDay >= Bedtime - Calendar.TurnsPerHour || c.Zone is not { Z: Zone.SurfaceZ } zone || !World.HasHouses(zone.WX, zone.WY)) return false;
        var free = zone.Creatures.Where(o => o != c && IsVillager(o) && !o.IsDead && !o.IsCompanion && !o.HasEffect<AsleepEffect>()
            && o.GetPart<Brain>() is { Wanders: true, BusyUntil: 0, Errand: "", TargetId: 0, StrollSteps: 0 } b && IsEvening(b)).ToList();
        if (free.Count == 0) return false;
        var spots = VillagePlan.Of(World, zone.WX, zone.WY).Square.Cells.Where(p => zone.CanEnter(c, p.x, p.y) && zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor"))).ToList();
        var pairs = spots.SelectMany(p => spots.Where(q => q.y == p.y && q.x == p.x + 1).Select(q => (p, q))).ToList();
        if (pairs.Count == 0) return false;
        var (mine, other) = pairs[rng.Next(pairs.Count)];
        var partner = free.MinBy(o => Gap(o, other.x, other.y))!;
        partner.GetPart<Brain>()!.SetErrand(ToChat, other.x, other.y);
        partner.GetPart<Brain>()!.Pause(0);
        Begin(c, brain, ToChat, mine.x, mine.y);
        return true;
    }

    private void StartChatting(GameObject c, Brain brain)
    {
        if (c.GetEffect<WorkingEffect>() is { } before) c.RemoveEffect(before);
        c.ApplyEffect(new WorkingEffect { Does = Chatting, AtX = c.X, AtY = c.Y });
        brain.KeepBusy(BusyTill(0, 1));
    }
}
