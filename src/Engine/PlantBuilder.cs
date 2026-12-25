namespace FantasyExploration.Engine;

// 地表長哪些採得到的植株：地形標籤 Plant（藍圖名）、PlantCount（幾株）
public static class PlantBuilder
{
    // 用自己的亂數，不動那一區生成的亂數
    public const int Salt = 35;

    // 植株藍圖有這個標籤的也長在淺水裡
    public const string InWater = "GrowsInWater";

    // 隨機撒在只有地面的格子，一格一株；放不下就少放
    public static void Place(Zone zone, string land, Random rng)
    {
        if (Terrains.Tag(land, "Plant") is not { Length: > 0 } plant) return;
        var water = GameObjectFactory.Get(plant).Tags.ContainsKey(InWater);
        // 樓梯、生物、物品、樹、水池都不是地面；深水是地面但擋路
        bool Bare(GameObject o) => o.HasTag("Floor") && !o.HasTag("Road") && o.GetPart<Physics>()?.Solid != true && (water || !o.IsWater);
        var free = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height)
            where zone.ObjectsAt(x, y).All(Bare) select (x, y)).ToList();
        for (var count = Dice.Roll(Terrains.Tag(land, "PlantCount", "0"), rng); count > 0 && free.Count > 0; count--)
        {
            var i = rng.Next(free.Count);
            zone.Add(GameObjectFactory.Create(plant, rng), free[i].x, free[i].y);
            free.RemoveAt(i);
        }
    }
}
