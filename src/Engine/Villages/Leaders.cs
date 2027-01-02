namespace FantasyExploration.Engine;

// 聚落的首領（使用者定）：村莊是村長，城鎮是市長，要地與要塞是指揮官，城堡是國王。用同一張藍圖，只換稱呼（Settlement.Leader）。
// 國王住在城堡裡，床、箱子與平常站的地方都在那裡；其他首領住中心那一區的第一間
public static class Leaders
{
    public const string Blueprint = "VillageElder";

    // 國王站哪裡、箱子放哪裡用的亂數
    private const int Salt = 135;

    // 首領住在哪一區；城堡沒蓋成的，國王也住中心
    public static (int x, int y) ZoneOf(ZoneManager zm, Settlement s) => s.Kind != SettlementKind.Castle ? s.Home
        : s.Zones.Where(z => WorkHouses.Civic(zm, z.x, z.y).Contains(WorkHouses.Castle) && VillagePlan.Of(zm, z.x, z.y).HouseOf(WorkHouses.Castle) != null)
            .Cast<(int x, int y)?>().FirstOrDefault() ?? s.Home;

    // 藍圖上寫的是村長，換成這個聚落的稱呼；種族寫在前面，不動
    public static void Entitle(ZoneManager zm, Zone zone)
    {
        foreach (var look in zone.Creatures.Where(o => o.Blueprint == Blueprint).Select(o => o.GetPart<Render>()!))
            look.DisplayName = look.DisplayName.Replace(GameObjectFactory.NameOf(Blueprint), zm.LeaderTitle(zone.WX, zone.WY));
    }

    // 國王搬進城堡。以前的存檔裡他住中心那一區，連人搬過來，箱子留在原處
    public static void Enthrone(ZoneManager zm, Zone zone, VillagePlan plan)
    {
        var (rng, castle) = (new Random(zm.ZoneSeed(zone.WX, zone.WY, zone.Z, Salt)), plan.HouseOf(WorkHouses.Castle)!);
        var old = Uncrowned(zm, zm.SettlementAt(zone.WX, zone.WY)!);
        if (old == null && VillageBuilder.PickSpot(VillageBuilder.FreeSpots(zone, castle.Cells), rng) is { } chest) VillageBuilder.Put(zone, "Chest", chest.x, chest.y, rng);
        var (walls, others) = VillageBuilder.FreeSpots(zone, castle.Cells);
        var spots = others.Count > 0 ? others : walls;
        var (x, y) = spots.Count > 0 ? spots[rng.Next(spots.Count)] : castle.Walls.Center;
        if (old == null) { VillageBuilder.Place(zone, Blueprint, x, y, rng); return; }
        var brain = old.GetPart<Brain>()!;
        brain.EndErrand();
        brain.ForgetSpots();
        brain.SleepsAt(-1, -1, up: false);
        foreach (var rest in old.Effects.Where(e => e is AsleepEffect or SittingEffect).ToList()) old.RemoveEffect(rest);
        old.Zone!.Remove(old);
        zone.Add(old, x, y);
    }

    // 還住在中心那一區的國王；已經在城堡、或中心還沒生成的是 null
    private static GameObject? Uncrowned(ZoneManager zm, Settlement s) =>
        zm.Zones.GetValueOrDefault(ZoneManager.MakeId(s.Home.x, s.Home.y, Zone.SurfaceZ))?.Creatures.FirstOrDefault(o => o.Blueprint == Blueprint && !o.IsDead);

    // 讀檔之後：以前的存檔裡每一種首領都叫村長、國王住中心
    internal static void Settle(ZoneManager zm)
    {
        foreach (var s in zm.Zones.Values.Where(z => z.Z == Zone.SurfaceZ).Select(z => zm.SettlementAt(z.WX, z.WY)).OfType<Settlement>().Distinct().ToList())
        {
            var at = ZoneOf(zm, s);
            if (at != s.Home) MoveKing(zm, s, at);
            if (zm.Zones.TryGetValue(ZoneManager.MakeId(at.x, at.y, Zone.SurfaceZ), out var home)) Entitle(zm, home);
        }
    }

    private static void MoveKing(ZoneManager zm, Settlement s, (int x, int y) at)
    {
        var waiting = Uncrowned(zm, s) != null;
        if (!zm.Zones.TryGetValue(ZoneManager.MakeId(at.x, at.y, Zone.SurfaceZ), out var zone))
        {
            // 城堡那一區還沒生成的，生成的時候就搬
            if (waiting) zm.GetZone(at.x, at.y, Zone.SurfaceZ);
            return;
        }
        var plan = VillagePlan.Of(zm, at.x, at.y);
        // 只去過城堡那一區的：中心以後生成時不會有首領，這裡補一個。擺過床就是已經有過國王
        var missing = !zm.Zones.ContainsKey(ZoneManager.MakeId(s.Home.x, s.Home.y, Zone.SurfaceZ))
            && !plan.LeaderHouse.Cells.Any(p => zone.ObjectsAt(p.x, p.y).Any(o => o.Blueprint == "Bed"));
        if (!waiting && !missing) return;
        Enthrone(zm, zone, plan);
        VillageBuilder.AssignRaces(zone, zm.NationAt(at.x, at.y), new Random(zm.ZoneSeed(at.x, at.y, Zone.SurfaceZ, Races.FolkSalt)));
        Person.NamePeople(zone, zm, new Random(zm.ZoneSeed(at.x, at.y, Zone.SurfaceZ, Names.PeopleSalt)));
        VillageBuilder.AssignBeds(zone, plan, elder: false, new Random(zm.ZoneSeed(at.x, at.y, Zone.SurfaceZ, VillageBuilder.BedSalt)));
    }
}
