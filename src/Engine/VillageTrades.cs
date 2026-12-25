namespace FantasyExploration.Engine;

// 村民身上帶什麼（表在 data/populations/Village.xml，出處在 design/trades.md）
public static class VillageTrades
{
    // 用自己的亂數，不動村子生成的
    public const int GoodsSalt = 50;

    // 種東西與養牲口的村民補貨的機率（Qud 的 AppleFarmer、PigFarmer 的 GenericInventoryRestocker Chance）
    public const int FarmerRestockPercent = 71;

    // 村長與村民身上的東西，像 Qud 那三種農夫。丘陵與峽谷是果農或牧人（AppleFarmer、PigFarmer 在 Hills_Creatures 與 DesertCanyon_Creatures 兩張表裡），
    // 其他地方是種蘆葦的（WatervineFarmer）。沒有背包的（舊存檔）補上背包；已經有東西的不動
    public static void GiveGoods(Zone zone, string land, Random rng)
    {
        foreach (var o in zone.AllObjects().Where(o => o.HasPart<Talker>() && !o.IsTrader).ToList())
        {
            if (o.GetPart<Inventory>() is { Objects.Count: > 0 }) continue;
            var bag = o.GetPart<Inventory>() ?? o.AddPart(new Inventory());
            var (own, wares) = land is "WorldHills" or "WorldCanyon" ? rng.Next(2) == 0 ? ("Fruit Farmer", "Fruit Wares") : ("Herder", "Meat Wares") : ("Reed Farmer", "");
            foreach (var item in Populations.Create(own, zone.Tier, rng)) bag.Add(item);
            if (wares.Length > 0) o.AddPart(new Restocker { Table = wares, Chance = FarmerRestockPercent }).Stock(rng, zone.Tier);
        }
    }
}
