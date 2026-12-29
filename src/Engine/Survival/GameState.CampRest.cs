namespace FantasyExploration.Engine;

// 營火旁的短休與長休：吃完就睡，睡著時跟在床鋪上一樣，每回合恢復一樣多的疲勞。
// 睡到一半醒來，就只恢復睡到的那幾回合；短休一開始就算用掉一次，長休睡滿才補回來
public sealed partial class GameState
{
    public const int ShortRestTurns = Calendar.TurnsPerHour, LongRestTurns = 8 * Calendar.TurnsPerHour;

    // 長休之前還能短休幾次
    public int ShortRestsLeft => Fatigue.MostShortRests - (Player.GetPart<Fatigue>()?.ShortRests ?? 0);

    // 現在不能在營火旁休息的原因；可以是 null
    public string? CannotCampRest(bool longRest)
    {
        if (PlayerDead) return "你倒下了。";
        if (Player.HasEffect<BurningEffect>()) return "你著火了，不能休息。";
        if (VisibleFoes is { Count: > 0 } foes) return $"看到{string.Join("、", foes.Select(f => f.Name).Distinct())}，不能休息。";
        if (ThreatNear) return "附近有敵人，不能休息。";
        if (Zone.ObjectsAt(Player.X, Player.Y).Any(o => o.HasPart<Campfire>())) return "你站在火上，不能在這裡睡。";
        return !longRest && ShortRestsLeft <= 0 ? $"你已經短休 {Fatigue.MostShortRests} 次了，要先長休。" : null;
    }

    // 開始休息；不能休息就寫原因。回傳有沒有睡下去
    public bool CampRest(bool longRest)
    {
        if (CannotCampRest(longRest) is { } why) { Log.Add(why); return false; }
        if (BlockedByEnclosure()) return false;
        // 睡幾回合照時間算，不照輪到自己幾次（迅捷高的輪到比較多次），所以倒數寫在 RestTurns
        var sleep = new AsleepEffect
        {
            Voluntary = true, Duration = Effect.Indefinite, OnBed = true, BedX = Player.X, BedY = Player.Y,
            RestTurns = longRest ? LongRestTurns : ShortRestTurns, LongRest = longRest,
        };
        if (!Player.ApplyEffect(sleep)) return false;
        if (!longRest) Player.GetPart<Fatigue>()?.TookShortRest();
        BeginAuto(AutoKind.Sleep, sleep.RestTurns);
        return true;
    }
}
