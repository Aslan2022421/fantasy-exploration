namespace FantasyExploration.Engine;

// 生成一區（照 Qud 的 ZoneBuilder）：地表是草原與樹林，地下是岩石裡的洞穴。物件都照藍圖生
public static class ZoneBuilder
{
    public static Zone Surface(ZoneManager zm, int wx, int wy, Random rng)
    {
        var village = zm.IsVillage(wx, wy);
        var zone = new Zone { WX = wx, WY = wy, Z = Zone.SurfaceZ, Name = zm.PlaceName(wx, wy) };
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                // 一半的地面留空，地圖才不會滿是符號，生物和樹看得出來
                var roll = rng.Next(100);
                zone.Add(GameObjectFactory.Create(roll < 50 ? "Dirt" : roll < 70 ? "Grass" : "DirtMarks", rng), x, y);
            }

        // 樹林：撒幾個中心，周圍機率遞減長樹
        for (var c = 0; c < 9; c++)
        {
            int cx = rng.Next(Zone.Width), cy = rng.Next(Zone.Height), r = rng.Next(3, 8);
            var tree = rng.Next(2) == 0 ? "PineTree" : "OakTree";
            for (var x = cx - r; x <= cx + r; x++)
                for (var y = cy - r; y <= cy + r; y++)
                {
                    if (!Zone.Inside(x, y) || IsSolid(zone, x, y) || (village && VillageBuilder.Covers(x, y))) continue;
                    var d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy) * 2.0);
                    if (d > r || rng.NextDouble() > 0.65 * (1 - d / (r + 1))) continue;
                    zone.Add(GameObjectFactory.Create(tree, rng), x, y);
                }
        }
        for (var i = 0; i < 40; i++)
        {
            int x = rng.Next(Zone.Width), y = rng.Next(Zone.Height);
            if (!IsSolid(zone, x, y) && !(village && VillageBuilder.Covers(x, y))) zone.Add(GameObjectFactory.Create(rng.Next(2) == 0 ? "PineTree" : "OakTree", rng), x, y);
        }

        // 往下的樓梯：有沒有、在哪一格都由區的編號決定，那格的樹清掉
        var (sx, sy) = zm.StairsDownPosition(wx, wy, zone.Z);
        if (zm.HasStairsDown(wx, wy, zone.Z))
        {
            foreach (var o in zone.ObjectsAt(sx, sy).Where(o => o.HasTag("Tree")).ToList()) zone.Remove(o);
            zone.Add(GameObjectFactory.Create("StairsDown", rng), sx, sy);
        }

        if (village)
        {
            // 商人（V2）：開局村一定有，其他村照 ZoneSeed 的 salt 7 擲 30%；位置用另一個 salt 的亂數，不動村子的
            Random? merchantRng = null;
            if ((wx, wy) == zm.Villages[0] || new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.MerchantSalt)).Next(100) < VillageBuilder.MerchantChancePercent)
                merchantRng = new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.MerchantSalt + 1));
            VillageBuilder.Build(zone, sx, sy, rng, merchantRng);
            VillageBuilder.AddLamps(zone, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.LampSalt)));
            return zone;
        }
        Populate(zone, rng, ("Wolf", 3), ("Goblin", 2), ("Goat", 3));
        ScatterItems(zone, rng);
        return zone;
    }

    // 地下：整片岩石，從第一個出入口隨機走幾條路挖出洞穴，再把每一個出入口（樓梯、通到隔壁區的洞口）都挖通
    public static Zone Cave(ZoneManager zm, int wx, int wy, int z, Random rng)
    {
        var zone = new Zone { WX = wx, WY = wy, Z = z, Name = zm.PlaceName(wx, wy) };
        var openings = zm.CaveOpenings(wx, wy, z);
        var (ux, uy) = openings[0];
        var open = new bool[Zone.Width, Zone.Height];
        open[ux, uy] = true;
        for (var w = 0; w < 5; w++)
        {
            int x = Math.Clamp(ux, 1, Zone.Width - 2), y = Math.Clamp(uy, 1, Zone.Height - 2);
            open[x, y] = true;
            for (var step = 0; step < 300; step++)
            {
                var dir = rng.Next(4);
                x = Math.Clamp(x + (dir == 0 ? 1 : dir == 1 ? -1 : 0), 1, Zone.Width - 2);
                y = Math.Clamp(y + (dir == 2 ? 1 : dir == 3 ? -1 : 0), 1, Zone.Height - 2);
                open[x, y] = true;
                if (rng.Next(100) < 30)
                    open[Math.Clamp(x + rng.Next(-1, 2), 1, Zone.Width - 2), Math.Clamp(y + rng.Next(-1, 2), 1, Zone.Height - 2)] = true;
            }
        }
        foreach (var o in openings.Skip(1)) Tunnel(open, o, (ux, uy), rng);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                zone.Add(GameObjectFactory.Create(!open[x, y] ? "Rock" : rng.Next(100) < 50 ? "CaveFloor" : "CaveFloorMarks", rng), x, y);
        if (zm.HasStairsDown(wx, wy, z - 1))
        {
            var (x, y) = zm.StairsDownPosition(wx, wy, z - 1);
            zone.Add(GameObjectFactory.Create("StairsUp", rng), x, y);
        }
        if (zm.HasStairsDown(wx, wy, z))
        {
            var (x, y) = zm.StairsDownPosition(wx, wy, z);
            zone.Add(GameObjectFactory.Create("StairsDown", rng), x, y);
        }
        Populate(zone, rng, ("Goblin", 4));
        AddChest(zone, ux, uy, rng);
        ScatterItems(zone, rng);
        return zone;
    }

    // 從 from 彎彎曲曲挖到 to：四步裡有三步朝目標，一步隨便走；沿路旁邊的格子有一半跟著挖開。
    // 只有起點可以在地圖邊緣，其他都離邊緣一格，才不會挖出隔壁區沒有對上的洞口
    private static void Tunnel(bool[,] open, (int x, int y) from, (int x, int y) to, Random rng)
    {
        open[from.x, from.y] = true;
        int x = Math.Clamp(from.x, 1, Zone.Width - 2), y = Math.Clamp(from.y, 1, Zone.Height - 2);
        int tx = Math.Clamp(to.x, 1, Zone.Width - 2), ty = Math.Clamp(to.y, 1, Zone.Height - 2);
        open[x, y] = true;
        while ((x, y) != (tx, ty))
        {
            int dx = Math.Sign(tx - x), dy = Math.Sign(ty - y);
            var alongX = dx != 0 && (dy == 0 || rng.Next(Math.Abs(tx - x) + Math.Abs(ty - y)) < Math.Abs(tx - x));
            if (rng.Next(4) == 0) (alongX, dx, dy) = (rng.Next(2) == 0, rng.Next(2) * 2 - 1, rng.Next(2) * 2 - 1);
            if (alongX) x = Math.Clamp(x + dx, 1, Zone.Width - 2);
            else y = Math.Clamp(y + dy, 1, Zone.Height - 2);
            open[x, y] = true;
            if (rng.Next(2) == 0)
                open[Math.Clamp(x + rng.Next(-1, 2), 1, Zone.Width - 2), Math.Clamp(y + rng.Next(-1, 2), 1, Zone.Height - 2)] = true;
        }
    }

    // 撒生物：隨機挑走得進去、不在樓梯旁邊的格子
    private static void Populate(Zone zone, Random rng, params (string Blueprint, int Count)[] table)
    {
        var stairs = zone.AllObjects().Where(o => o.HasTag("Stairs")).Select(o => (o.X, o.Y)).ToList();
        foreach (var (bp, count) in table)
            for (var i = 0; i < count; i++)
            {
                var c = GameObjectFactory.Create(bp, rng, zone.Tier);
                for (var tries = 0; tries < 500; tries++)
                {
                    int x = rng.Next(Zone.Width), y = rng.Next(Zone.Height);
                    if (stairs.Any(s => Math.Abs(s.X - x) + Math.Abs(s.Y - y) < 8) || !zone.CanEnter(c, x, y)) continue;
                    zone.Add(c, x, y);
                    c.GetStat(Stats.Energy)!.BaseValue = rng.Next(1000);
                    break;
                }
            }
    }

    // 地上隨機放 2～3 樣東西（照這一區階級的 Loot 表），放在走得進去、沒有樓梯的格子
    private static void ScatterItems(Zone zone, Random rng)
    {
        var count = rng.Next(2, 4);
        for (var tries = 0; count > 0 && tries < 2000; tries++)
        {
            int x = rng.Next(Zone.Width), y = rng.Next(Zone.Height);
            if (IsSolid(zone, x, y) || zone.ObjectsAt(x, y).Any(o => o.HasTag("Stairs") || o.IsCreature || o.GetPart<Physics>()?.Takeable == true)) continue;
            foreach (var o in Populations.Create("Loot", zone.Tier, rng)) zone.Add(o, x, y);
            count--;
        }
    }

    // 洞穴裡放一個箱子：離樓梯至少 8 格，而且三面以上是岩石的角落，才不會擋住路
    private static void AddChest(Zone zone, int ux, int uy, Random rng)
    {
        var corners = (from x in Enumerable.Range(1, Zone.Width - 2)
            from y in Enumerable.Range(1, Zone.Height - 2)
            where !IsSolid(zone, x, y) && zone.ObjectsAt(x, y).Count == 1 && Math.Max(Math.Abs(x - ux), Math.Abs(y - uy)) >= 8
                  && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Count(d => IsSolid(zone, x + d.Item1, y + d.Item2)) >= 3
            select (x, y)).ToList();
        if (corners.Count == 0) return;
        var (cx, cy) = corners[rng.Next(corners.Count)];
        zone.Add(GameObjectFactory.Create("Chest", rng, zone.Tier), cx, cy);
    }

    private static bool IsSolid(Zone zone, int x, int y) => zone.ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true);
}
