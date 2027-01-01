namespace FantasyExploration.Engine;

// 種麥的村子，穀倉的糧箱（沒有穀倉的是磨坊的藤籃）裝著麥子：郊外的農夫收下的麥子，超過自己留的都送回村裡（GameState.Farming），一天送一次。
// 磨坊與釀酒工坊的人從這裡拿（GameState.Processing）。
// 簡化：村民的差事只在同一區走，所以送回來的那一段路看不到，直接算進糧箱；做了會跨區走的村民再換
public sealed class WheatStore : Part, IHandle<EndTurnEvent>
{
    public const string Wheat = "Wheat", Plant = "WheatPlant";

    private const int NotYet = -1;

    // 上次送到是哪一天（Calendar.Ticks 算的天數）
    public int LastDay { get; set; } = NotYet;

    // 上次不到一份、留到下一天再算的零頭；每個糧箱記一樣的
    public double Leftover { get; set; }

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.Zone is not { World: { Game: { } game } world } zone || game.Zone != zone) return true;
        var day = (int)(game.Now.Ticks / Calendar.TurnsPerDay);
        if (day == LastDay) return true;
        // 整個穀倉一起算，冒險者不在的那幾天也算
        var days = LastDay == NotYet ? 0 : day - LastDay;
        var stores = zone.AllObjects().Select(o => o.GetPart<WheatStore>()).OfType<WheatStore>().ToList();
        foreach (var s in stores) s.LastDay = day;
        if (days <= 0 || zone.World.HomeOf(zone.WX, zone.WY) is not { } home) return true;
        var grown = days * PerDay(world, home) + Leftover;
        var left = (int)grown;
        foreach (var s in stores) s.Leftover = grown - (int)grown;
        foreach (var s in stores) left -= s.Fill(left, e.Rng);
        return true;
    }

    // 放進 count 份；一個糧箱最多放到跟農夫身上帶的一樣多，放不下的不算。回傳放了幾份
    internal int Fill(int count, Random rng)
    {
        var bag = Parent.GetPart<Inventory>()!;
        count = Math.Min(count, GameState.MostCarried - bag.Objects.Where(o => o.Blueprint == Wheat).Sum(o => o.Count));
        if (count <= 0) return 0;
        var got = GameObjectFactory.Create(Wheat, rng);
        got.GetPart<Stacker>()!.Count = count;
        bag.Add(got);
        return count;
    }

    // 郊外的麥田平均一天收幾份。去過的郊外數真的有幾株，田沒了或沒有農夫就沒有；
    // 簡化：沒去過的郊外還沒生成，照一區平均有幾塊田、每塊都放得下來算
    public static double PerDay(ZoneManager zm, (int x, int y) home)
    {
        var (fewest, most) = Dice.Range(GameObjectFactory.Template(Plant)!.GetPart<Harvestable>()!.Amount);
        var cycle = VillageOutskirts.FieldRegrowDays * 100.0 / (100 - Harvestable.TendedRipePercent);
        var plants = (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
            let at = (x: home.x + dx, y: home.y + dy)
            where zm.SettlementAt(at.x, at.y) != null && zm.HomeOf(at.x, at.y) == null
            select PlantsIn(zm, at.x, at.y, Factions.OfVillage(home.x, home.y))).Sum();
        return plants * (fewest + most) / 2.0 / cycle;
    }

    private static double PlantsIn(ZoneManager zm, int wx, int wy, string owner)
    {
        if (!zm.Zones.TryGetValue(ZoneManager.MakeId(wx, wy, Zone.SurfaceZ), out var zone))
            return VillageOutskirts.FieldWidth * VillageOutskirts.FieldHeight * (1 + VillageOutskirts.MostFields) / 2.0;
        var farmer = GameObjectFactory.Get(Plant).Tags[Harvestable.HarvesterTag];
        return zone.Creatures.Any(o => o.Blueprint == farmer && !o.IsDead && !o.IsCompanion) ? zone.AllObjects().Count(o => o.Blueprint == Plant && o.Owner == owner) : 0;
    }
}
