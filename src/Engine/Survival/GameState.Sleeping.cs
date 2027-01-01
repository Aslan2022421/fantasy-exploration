namespace FantasyExploration.Engine;

// 冒險者睡床（照 Qud 的 Bed.AttemptSleep、Asleep）：睡著是效果，時間一回合一回合跑，跟等待共用 TickAuto。
// 敵人靠近不會叫醒；受傷、床沒了會醒。自訂（使用者定）：按任何鍵就提早醒來，時間只算到醒來那一回合
public sealed partial class GameState
{
    internal AsleepEffect? VoluntarySleep => Player.GetEffect<AsleepEffect>() is { Voluntary: true } sleep ? sleep : null;

    // 不能在這張床上睡的原因；可以睡是 null
    public string? CannotSleep(GameObject bed)
    {
        if (PlayerDead || !Beside(bed) || !bed.HasPart<Bed>()) return "你從這裡做不到。";
        if (Player.HasEffect<BurningEffect>()) return "你著火了，不能睡覺。";
        if (bed.IsBroken) return $"{bed.PlainName}壞了，不能睡。";
        if (Zone.ObjectsAt(bed.X, bed.Y).Any(o => o != Player && o.IsCreature && !o.IsDead)) return $"{bed.BaseName}上有別人。";
        return VisibleFoes is { Count: > 0 } foes ? $"看到{string.Join("、", foes.Select(f => f.Name).Distinct())}，不能睡覺。" : null;
    }

    // 付過錢的客床等於長休：固定睡 8 小時，恢復疲勞（GameState.Lodging）。其他的床睡到 turns 回合之後。在床旁邊會先走上去，走的時間算在裡面，醒來才是選單寫的時刻；走不上去、走過去之後不能睡了就算了
    public bool Sleep(GameObject bed, int turns)
    {
        if (CannotSleep(bed) is { } why) { Log.Add(why); return false; }
        var rented = IsRented(bed);
        var wake = TurnsSurvived + (rented ? LongRestTurns : turns);
        if ((bed.X, bed.Y) != (Player.X, Player.Y))
        {
            PlayerStep(bed.X - Player.X, bed.Y - Player.Y);
            if (PlayerDead || (bed.X, bed.Y) != (Player.X, Player.Y)) return false;
        }
        else if (BlockedByEnclosure()) return false;
        if (!rented) Trespass(bed);
        if (CannotSleep(bed) is { } now) { Log.Add(now); return false; }
        var sleep = new AsleepEffect
        {
            Voluntary = true, Duration = Effect.Indefinite, OnBed = true, BedX = bed.X, BedY = bed.Y,
            RestTurns = (int)Math.Max(1, wake - TurnsSurvived), KeepsFatigue = !rented, LongRest = rented,
        };
        if (!Player.ApplyEffect(sleep)) return false;
        if (rented) UseRentedBed(bed);
        BeginAuto(AutoKind.Sleep, sleep.RestTurns);
        return true;
    }

    // 睡了一回合：還睡著就繼續；醒了是睡完，或是受傷、床沒了（那時候已經寫過）
    internal bool SleepTicked()
    {
        if (VoluntarySleep != null) return true;
        FinishAuto(Player.GetPart<Fatigue>() is { } fatigue ? $"你結束睡覺。你現在{fatigue.StageName}。" : "你結束睡覺。");
        return false;
    }

    // 停下睡覺就是醒來，不暈眩。身上還有別的不能行動的，時間照樣跑到能動為止
    internal void WakePlayer()
    {
        if (VoluntarySleep is not { } sleep) return;
        Player.RemoveEffect(sleep);
        if (Player.CannotAct) Spend(ActionManager.ActionCost);
    }

    // 床壞了或不在了：睡在上面的醒來，不暈眩
    public void BedGone(GameObject bed)
    {
        if (!bed.HasPart<Bed>() || bed.Zone is not { } zone) return;
        foreach (var sleeper in zone.ObjectsAt(bed.X, bed.Y).ToList())
        {
            if (sleeper.GetEffect<AsleepEffect>() is not { OnBed: true } sleep || (sleep.BedX, sleep.BedY) != (bed.X, bed.Y)) continue;
            if (sleeper == Player && autoKind == AutoKind.Sleep) InterruptAuto(bed.IsBroken ? "床壞了" : "床不在了");
            else sleeper.RemoveEffect(sleep);
        }
    }
}
