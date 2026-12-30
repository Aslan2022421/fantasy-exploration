namespace FantasyExploration.Engine;

// 村莊的房子：每一間各抽樣式與用途，照用途擺東西（Qud 的 Villages_BuildingStyle、Villages_BuildingTheme_Standard，只留蓋得出來的；見 design/trades.md）
public static class VillageHouses
{
    public const int StyleSalt = 51, UseSalt = 54;

    // 方屋或圓屋，機會一樣（squarehut、roundhut）
    public static bool IsRound(Random rng) => rng.Next(2) == 1;

    // 用途的份量：住家 100，其他合起來 30；其他裡坐人的 10、儲藏室 16
    private const int House = 100, Others = 30, Seating = 10, Storage = 16;

    // 村長家以外的每一間住家抽用途。住家維持原樣；坐人的靠牆擺椅子 2～4（*Seating），儲藏室擺藤籃 3～4（*Cheap,*Storage），原本的床、桌子、椅子拿掉
    public static void AddUses(Zone zone, VillagePlan plan, bool elder, Random rng)
    {
        foreach (var house in plan.Houses.Skip(elder ? 1 : 0).Where(h => h.IsHome))
        {
            var room = house.Cells.ToHashSet();
            if (rng.Next(House + Others) < House) continue;
            var seating = rng.Next(Seating + Storage) < Seating;
            foreach (var o in room.SelectMany(p => zone.ObjectsAt(p.x, p.y)).Where(o => o.Blueprint is "Bed" or "Table" or "Chair").ToList()) zone.Remove(o);
            var spots = VillageBuilder.FreeSpots(zone, room);
            for (var left = seating ? rng.Next(2, 5) : rng.Next(3, 5); left > 0 && VillageBuilder.PickSpot(spots, rng) is { } at; left--)
                VillageBuilder.Put(zone, seating ? "Chair" : "Basket", at.x, at.y, rng);
        }
    }
}
