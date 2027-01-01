namespace FantasyExploration.Engine;

// 村民閒下來做什麼（使用者定：盡量減少沒有意義的走動）：有事才出門，做了就做一陣子，沒事留在原地或回家坐著，不在村裡隨便走。
// 白天去工作（GameState.Working）或喝酒（GameState.Tavern）；傍晚去旅店，跟旁邊坐著的人聊天，九點到十點陸續回家；坐不下的直接回家。
// 工作、喝酒多久是自訂的
public sealed partial class GameState
{
    private const int WorkTurns = 3 * Calendar.TurnsPerHour, WorkSpread = 2 * Calendar.TurnsPerHour,
        DrinkTurns = 3 * Calendar.TurnsPerHour / 2, DrinkSpread = Calendar.TurnsPerHour;

    // 旅店在睡覺時間之前這麼多回合內陸續散場（使用者定，21:00～22:00）
    private const int LeaveEarly = Calendar.TurnsPerHour;

    // 不是守著一個地方的村民
    internal static bool IsVillager(GameObject c) => c.BlueprintTag("Shopper") != null && !c.IsTrader && !c.HasTag("Notable");

    // 從現在做到第幾回合：白天最晚到天黑收工，傍晚到快睡覺
    private int BusyTill(int turns, int spread)
    {
        var (now, t) = ((int)Actions.Turns, Now.TurnOfDay);
        if (!Now.IsDay) return now + Math.Max(1, Bedtime - LeaveEarly + rng.Next(LeaveEarly) - t);
        return now + Math.Min(turns + rng.Next(spread), Now.TurnsUntilNight);
    }

    // 工作、喝酒做到一半：留在那裡。做完了收拾，坐旅店的把位子讓出來
    internal bool StayBusy(GameObject c, Brain brain)
    {
        if (brain.BusyUntil == 0) return false;
        var working = c.GetEffect<WorkingEffect>();
        var sitting = c.GetEffect<SittingEffect>();
        if (Actions.Turns < brain.BusyUntil && !ShouldSleep(c, brain) && (sitting?.Seat != null || working != null))
        {
            ChatBeside(c);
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
        // 挖到一半，旁邊的礦岩沒了
        var cutShort = working == null && sitting == null && Actions.Turns < brain.BusyUntil;
        brain.KeepBusy(0);
        if (working != null) c.RemoveEffect(working);
        // 做好的馬上送去店裡
        if (sitting == null) return !ShouldSleep(c, brain) && (GoDeliver(c, brain) || cutShort && GoMining(c, brain));
        c.RemoveEffect(sitting);
        // 喝完先去做別的，不馬上又坐回去
        return !ShouldSleep(c, brain) && (GoWorking(c, brain) || GoHome(c, brain));
    }

    // 去做下一件事
    internal bool SpendTime(GameObject c, Brain brain) =>
        IsEvening(brain) ? GoDrinking(c, brain) || GoHome(c, brain) : GoSomewhere(c, brain) || GoHome(c, brain);

    // ---- 聊天 ----

    // 坐在旅店、幾格以內也坐著的人算在旁邊：桌子兩側的椅子隔兩格
    private const int ChatRange = 2;

    private static bool InTavernSeat(GameObject o) => IsVillager(o) && !o.IsDead && !o.IsCompanion && !o.HasEffect<AsleepEffect>()
        && o.GetEffect<SittingEffect>()?.Seat?.Blueprint == VillageBuilder.TavernChair;

    // 一起聊天的人；沒有坐在旅店、旁邊沒有人是 null
    internal static GameObject? ChatPartner(GameObject c) => c.Zone != null && InTavernSeat(c)
        ? c.Zone.Creatures.FirstOrDefault(o => o != c && Gap(c, o.X, o.Y) <= ChatRange && InTavernSeat(o)) : null;

    private static void ChatBeside(GameObject c)
    {
        if (ChatPartner(c) is not { } other) return;
        foreach (var o in new[] { c, other })
            if (!o.HasEffect<ChattingEffect>()) o.ApplyEffect(new ChattingEffect());
    }
}

// 坐在旅店跟旁邊的人聊天：只用來看得出他在聊天，自己站起來、旁邊沒人了就停
public sealed class ChattingEffect : Effect, IHandle<EndTurnEvent>
{
    public ChattingEffect() => Duration = Indefinite;

    public override string Name => "聊天";
    public override bool CountsDown => false;

    public bool HandleEvent(EndTurnEvent e)
    {
        if (GameState.ChatPartner(Parent) == null) Parent.RemoveEffect(this);
        return true;
    }
}
