namespace FantasyExploration.Engine;

// 有自己的床的人（VillageBuilder.AssignBeds）晚上怎麼過（使用者同意，時刻是自訂的）：
// 天黑（18:15）收工，去旅店喝酒或回家（GameState.Leisure）；22:00 睡自己的床，睡到天亮（5:00）。
// 衛兵分兩班：守夜的天黑到天亮站崗，早上睡到 13:00；白天那班天黑就去睡。
// 旅店也分兩班（使用者定）：老闆 22:00 去睡，夜班的顧櫃台到老闆下樓，6:30 去睡，一樣睡 8 小時。
// 床在二樓的走樓梯上去。沒有自己的床的（郊外的、以前存檔裡的）照舊找空床，在 GameState.VillageLife
public sealed partial class GameState
{
    public const int Bedtime = 22 * Calendar.TurnsPerHour, NightWatchUp = 13 * Calendar.TurnsPerHour;
    private const int Dawn = 5 * Calendar.TurnsPerHour;

    // 夜班的幾點去睡、幾點起來：老闆最晚 6:00 醒，留半小時讓他下樓
    private const int ClerkBedtime = 6 * Calendar.TurnsPerHour + Calendar.TurnsPerHour / 2, ClerkUp = ClerkBedtime + 8 * Calendar.TurnsPerHour;

    // 睡到一半被叫醒、打醒的，醒著 1 小時才回去睡（使用者定）
    public const int AwakeTurns = Calendar.TurnsPerHour;

    private const string ToStairs = "Stairs", ToHome = "Home";

    // 離床幾格以內算在家
    private const int AtHome = 3;

    private bool ShouldSleep(GameObject c, Brain brain)
    {
        var t = Now.TurnOfDay;
        if (brain.BedX < 0) return false;
        if (c.Blueprint == VillageBuilder.InnClerk) return t >= ClerkBedtime && t < ClerkUp;
        if (c.Blueprint != WorkHouses.Guard) return t >= Bedtime || t < Dawn;
        return brain.NightWatch ? t >= Dawn && t < NightWatchUp : !Now.IsDay;
    }

    // 天黑到睡覺之前
    internal bool IsEvening(Brain brain) => brain.BedX >= 0 && !Now.IsDay;

    // 該睡就去睡，該上工就下樓，站崗的回崗位；沒有要做的是 false
    internal bool KeepHours(GameObject c, Brain brain)
    {
        if (brain.BedX < 0 || c.Zone is not { } zone) return false;
        var upstairs = zone.Z < Zone.SurfaceZ;
        if (ShouldSleep(c, brain))
        {
            if (Actions.Turns < brain.AwakeUntil)
            {
                c.GetEffect<ProneEffect>()?.StandUpToWalk();
                brain.Pause(rng.Next(10));
                return true;
            }
            if (brain.BedUp != upstairs) return TakeStairs(c, brain);
            // 床讓人（或羊）佔了：在床邊等，不去外面走來走去
            if (!BedFree(c, zone, brain.BedX, brain.BedY))
            {
                if (!GoHome(c, brain)) brain.Pause(rng.Next(10));
                return true;
            }
            Begin(c, brain, ToBed, brain.BedX, brain.BedY);
            return true;
        }
        if (upstairs && brain.BedUp) return TakeStairs(c, brain);
        // 天黑了還沒回家的不閒站著
        if (brain.Wanders && IsVillager(c) && IsEvening(brain) && !brain.BedUp && !InOwnHome(c, brain) && SpendTime(c, brain)) return true;
        if (c.Blueprint != WorkHouses.Guard || brain.NightWatch == Now.IsDay) return false;
        if ((c.X, c.Y) == (brain.HomeX, brain.HomeY) || !WalkTo(c, brain.HomeX, brain.HomeY)) brain.Pause(rng.Next(10));
        return true;
    }

    private static bool BedFree(GameObject c, Zone zone, int x, int y) =>
        zone.ObjectsAt(x, y).Any(o => o.HasPart<Bed>() && !o.IsBroken) && ((c.Zone, c.X, c.Y) == (zone, x, y) || zone.CanEnter(c, x, y));

    // 躺上自己的床；大家不會剛好同一刻醒來
    private void LieDown(GameObject c, Brain brain)
    {
        var wake = c.Blueprint == VillageBuilder.InnClerk ? ClerkUp : c.Blueprint == WorkHouses.Guard && brain.NightWatch ? NightWatchUp : Dawn;
        var turns = (wake - Now.TurnOfDay + Calendar.TurnsPerDay) % Calendar.TurnsPerDay + rng.Next(Calendar.TurnsPerHour);
        c.GetEffect<SittingEffect>()?.StandUp();
        c.ApplyEffect(new AsleepEffect { Voluntary = true, Duration = Effect.Indefinite, RestTurns = turns, OnBed = true, BedX = brain.BedX, BedY = brain.BedY });
    }

    // 自己的床在哪一間；不在房子裡的是 null
    private House? HomeOf(Zone zone, Brain brain) => World.HasHouses(zone.WX, zone.WY) ? VillagePlan.Of(World, zone.WX, zone.WY).HouseAt(brain.BedX, brain.BedY) : null;

    // 人在自己家的屋裡；隔著牆站在床旁邊不算
    private bool InOwnHome(GameObject c, Brain brain) =>
        HomeOf(c.Zone!, brain) is { } house ? house.Covers(c.X, c.Y) && !house.OnWall(c.X, c.Y) : Gap(c, brain.BedX, brain.BedY) <= AtHome;

    // 沒事的回家：家裡有空椅子就坐下，沒有就在床的旁邊待著。已經在家是 false
    internal bool GoHome(GameObject c, Brain brain)
    {
        if (brain.BedX < 0 || c.Zone is not { } zone || brain.BedUp || c.HasEffect<SittingEffect>()) return false;
        // 家裡別人正要去坐的椅子不搶
        if (!ShouldSleep(c, brain) && HomeOf(zone, brain) is { } house
            && zone.AllObjects().FirstOrDefault(o => o.Blueprint == "Chair" && !o.IsBroken && house.Covers(o.X, o.Y) && zone.CanEnter(c, o.X, o.Y)
                && !zone.Creatures.Any(p => p != c && p.GetPart<Brain>() is { Errand: ToChair } b && (b.ErrandX, b.ErrandY) == (o.X, o.Y))) is { } chair)
        {
            Begin(c, brain, ToChair, chair.X, chair.Y);
            return true;
        }
        // 該睡了、床讓人佔著的，在床邊等
        if (ShouldSleep(c, brain) ? Gap(c, brain.BedX, brain.BedY) <= AtHome : InOwnHome(c, brain)) return false;
        var spots = Neighbors(brain.BedX, brain.BedY).Where(p => zone.CanEnter(c, p.x, p.y)).ToList();
        if (spots.Count == 0) return false;
        var (x, y) = spots[rng.Next(spots.Count)];
        Begin(c, brain, ToHome, x, y);
        return true;
    }

    // ---- 上下樓 ----

    private static bool OnRightFloor(Zone zone, Brain brain, bool sleeps) => zone.Z < Zone.SurfaceZ == (sleeps && brain.BedUp);

    private bool TakeStairs(GameObject c, Brain brain)
    {
        var up = c.Zone!.Z == Zone.SurfaceZ;
        if (c.Zone.AllObjects().FirstOrDefault(o => up ? o.HasPart<StairsUp>() : o.HasPart<StairsDown>()) is not { } stairs) return false;
        Begin(c, brain, ToStairs, stairs.X, stairs.Y);
        return true;
    }

    // 到了樓梯：走到另一層
    private void ClimbHere(GameObject c)
    {
        var (zone, up) = (c.Zone!, c.Zone!.Z == Zone.SurfaceZ);
        if (zone == Zone && Visible[c.X, c.Y]) Log.Add($"{c.Name}{(up ? "上" : "下")}樓去了。");
        ChangeFloor(c, World.GetZone(zone.WX, zone.WY, up ? InnUpstairs.Z : Zone.SurfaceZ));
    }

    // 換到另一層。那一層停著沒在跑時，直接到要去的地方：該睡的在床上，其他的在平常站的地方
    private void ChangeFloor(GameObject c, Zone next)
    {
        var brain = c.GetPart<Brain>()!;
        var sleeps = ShouldSleep(c, brain);
        var (x, y) = next.AllObjects().FirstOrDefault(o => o.HasTag("Stairs")) is { } stairs ? (stairs.X, stairs.Y) : (c.X, c.Y);
        if (!IsRunning(next)) (x, y) = sleeps && brain.BedUp ? (brain.BedX, brain.BedY) : brain.HomeX >= 0 && !brain.Wanders ? (brain.HomeX, brain.HomeY) : (x, y);
        var spot = Around(x, y).Where(p => next.CanEnter(c, p.x, p.y)).Cast<(int x, int y)?>().FirstOrDefault();
        if (spot is not { } to) return;
        if (sleeps) HandOver(c);
        Resettle(c, next, to.x, to.y);
        if (sleeps && to == (brain.BedX, brain.BedY) && next.Z < Zone.SurfaceZ) LieDown(c, brain);
    }

    private static void Resettle(GameObject c, Zone next, int x, int y)
    {
        c.GetPart<Brain>()!.EndErrand();
        c.Zone!.Remove(c);
        next.Add(c, x, y);
    }

    // 冒險者在的這一層以外，另一層停著的人到了該換層的時候
    internal void FloorsEachTurn()
    {
        if (Zone.IsWorldMap || Zone.Z > Zone.SurfaceZ || OtherFloor(Zone) is not { } other || IsRunning(other)) return;
        foreach (var c in Residents(other))
            if (c.GetPart<Brain>()! is var brain && !OnRightFloor(other, brain, ShouldSleep(c, brain)))
            {
                if (c.GetEffect<AsleepEffect>() is { } sleep) c.RemoveEffect(sleep);
                ChangeFloor(c, Zone);
            }
    }

    // 同一間旅店的另一層；還沒生成的是 null
    private Zone? OtherFloor(Zone zone) => World.Zones.GetValueOrDefault(ZoneManager.MakeId(zone.WX, zone.WY, zone.Z == Zone.SurfaceZ ? InnUpstairs.Z : Zone.SurfaceZ));

    private static List<GameObject> Residents(Zone zone) =>
        zone.Creatures.Where(o => !o.IsDead && !o.IsCompanion && o.GetPart<Brain>() is { BedX: >= 0, TargetId: 0 }).ToList();

    // 冒險者走進停著的一區：那裡的人照現在的時刻，該睡的在床上，該起來的起來了
    internal void SettleFolk(Zone zone)
    {
        if (zone.IsWorldMap || zone.Z > Zone.SurfaceZ || IsRunning(zone)) return;
        foreach (var c in Residents(zone).Concat(OtherFloor(zone) is { } other && !IsRunning(other) ? Residents(other) : new()))
        {
            var brain = c.GetPart<Brain>()!;
            var sleeps = ShouldSleep(c, brain);
            if (!sleeps && c.GetEffect<AsleepEffect>() is { Voluntary: true } sleep) c.RemoveEffect(sleep);
            if (!OnRightFloor(c.Zone!, brain, sleeps))
            {
                ChangeFloor(c, World.GetZone(zone.WX, zone.WY, sleeps && brain.BedUp ? InnUpstairs.Z : Zone.SurfaceZ));
                continue;
            }
            if (!sleeps || c.HasEffect<AsleepEffect>() || !BedFree(c, c.Zone!, brain.BedX, brain.BedY)) continue;
            Resettle(c, c.Zone!, brain.BedX, brain.BedY);
            LieDown(c, brain);
        }
    }
}
