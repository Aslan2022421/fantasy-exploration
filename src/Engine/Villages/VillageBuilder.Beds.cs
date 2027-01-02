namespace FantasyExploration.Engine;

// 住在這裡的人每人一張床（使用者同意；Qud 是一間住家一張，搶不到的不睡）：首領睡自己家（國王睡城堡），村民平分到其他住家，
// 開店的睡自己店裡，衛兵睡兵營，旅店老闆與夜班的睡二樓同一間。床記在各人身上（Brain.BedX、BedY、BedUp）
public static partial class VillageBuilder
{
    // 用自己的亂數，不動村子生成的
    public const int BedSalt = 131;

    // 有人睡的床：其他人不會來睡
    public const string TakenBed = "TakenBed";

    public static void AssignBeds(Zone zone, VillagePlan plan, bool elder, Random rng)
    {
        List<GameObject> BedsIn(House house, string blueprint) => house.Cells.SelectMany(p => zone.ObjectsAt(p.x, p.y)).Where(o => o.Blueprint == blueprint && !o.HasTag(TakenBed)).ToList();
        void Give(GameObject who, House house, string blueprint = "Bed")
        {
            if (BedsIn(house, blueprint) is [var spare, ..]) Take(who, spare);
            else if (PickSpot(FreeSpots(zone, house.Cells), rng) is { } at)
            {
                Put(zone, blueprint, at.x, at.y, rng);
                Take(who, zone.ObjectsAt(at.x, at.y).First(o => o.Blueprint == blueprint));
            }
        }
        void Take(GameObject who, GameObject bed)
        {
            bed.Tags[TakenBed] = "1";
            who.GetPart<Brain>()!.SleepsAt(bed.X, bed.Y, up: false);
        }

        // 坐人的與儲藏室沒有床，不住人；全都是那兩種時才每間都住
        var homes = plan.Houses.Where((h, i) => h.IsHome && !(elder && i == 0)).ToList();
        if (homes.Where(h => BedsIn(h, "Bed").Count > 0).ToList() is { Count: > 0 } lived) homes = lived;
        var next = 0;
        foreach (var who in zone.Creatures.Where(o => o.HasPart<Talker>() && o.GetPart<Brain>()!.BedX < 0))
        {
            if (who.Blueprint == Innkeeper && InnUpstairs.Of(plan) is { } up) who.GetPart<Brain>()!.SleepsAt(up.KeeperBed.x, up.KeeperBed.y, up: true);
            else if (who.Blueprint == InnClerk && InnUpstairs.Of(plan) is { } above) who.GetPart<Brain>()!.SleepsAt(above.ClerkBed.x, above.ClerkBed.y, up: true);
            else if (who.Blueprint == Leaders.Blueprint) Give(who, plan.LeaderHouse);
            else if (who.Blueprint == WorkHouses.Guard) { if (plan.HouseOf(WorkHouses.Barracks) is { } barracks) Give(who, barracks, WorkHouses.GuardBed); }
            else if (who.IsTrader && plan.HouseOf(who.Blueprint) is { } shop) Give(who, shop);
            else if (homes.Count > 0) Give(who, homes[next++ % homes.Count]);
        }
    }
}
