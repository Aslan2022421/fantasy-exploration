namespace FantasyExploration.Engine;

// 地表長哪些採得到的植株：地形標籤 Plant（藍圖名）、PlantCount（幾株）
public static class PlantBuilder
{
    // 用自己的亂數，不動那一區生成的亂數
    public const int Salt = 35;

    // 植株藍圖有這個標籤的也長在淺水裡
    public const string InWater = "GrowsInWater";

    // 長得出植物的地面：不是路、不擋路；水裡只有長在水裡的才行。樓梯、生物、物品、樹、水池都不是地面；深水是地面但擋路
    internal static bool IsSoil(GameObject o, bool inWater) =>
        o.HasTag("Floor") && !o.HasTag("Road") && o.GetPart<Physics>()?.Solid != true && (inWater || !o.IsWater);

    // 隨機撒在只有地面的格子，一格一株；放不下就少放
    public static void Place(Zone zone, string land, Random rng)
    {
        if (Terrains.Tag(land, "Plant") is not { Length: > 0 } plant) return;
        var water = GameObjectFactory.Get(plant).Tags.ContainsKey(InWater);
        var free = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height)
            where zone.ObjectsAt(x, y).All(o => IsSoil(o, water)) select (x, y)).ToList();
        for (var count = Dice.Roll(Terrains.Tag(land, "PlantCount", "0"), rng); count > 0 && free.Count > 0; count--)
        {
            var i = rng.Next(free.Count);
            zone.Add(GameObjectFactory.Create(plant, rng), free[i].x, free[i].y);
            free.RemoveAt(i);
        }
    }

    // 長在水邊的（地形標籤 BankPlant），照 v0.1.7 的 objects.js：herbRange 2 格內有河或湖的泥土上，每一格 herbDensity 8%。
    // 水池是地形之後才放的（Provisions），所以在那之後才叫
    public const int BankSalt = 90, BankRange = 2, BankPercent = 8;

    public static void PlaceBank(Zone zone, string land, Random rng)
    {
        if (Terrains.Tag(land, "BankPlant") is not { Length: > 0 } plant) return;
        var soil = new[] { "Floor", "Marks", "Cover" }.Select(t => Terrains.Tag(land, t)).ToHashSet();
        var water = new bool[Zone.Width, Zone.Height];
        foreach (var o in zone.AllObjects())
            if (o.IsWater || o.GetPart<LiquidVolume>() is { IsPool: true }) water[o.X, o.Y] = true;
        bool Near(int x, int y) => (from dx in Enumerable.Range(-BankRange, 2 * BankRange + 1) from dy in Enumerable.Range(-BankRange, 2 * BankRange + 1)
            select (x: x + dx, y: y + dy)).Any(p => Zone.Inside(p.x, p.y) && water[p.x, p.y]);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                if (!water[x, y] && zone.ObjectsAt(x, y) is [var only] && soil.Contains(only.Blueprint) && Near(x, y) && rng.Next(100) < BankPercent)
                    zone.Add(GameObjectFactory.Create(plant, rng), x, y);
    }
}
