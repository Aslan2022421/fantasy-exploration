namespace FantasyExploration.Engine;

// 生成一區（照 Qud 的 ZoneBuilder）：地表照地形的標籤（data/blueprints/WorldTerrain.xml），地下是岩石裡的洞穴。物件都照藍圖生
public static class ZoneBuilder
{
    public static Zone Surface(ZoneManager zm, int wx, int wy, Random rng)
    {
        var village = zm.IsVillage(wx, wy);
        var land = zm.TerrainAt(wx, wy);
        var zone = new Zone { WX = wx, WY = wy, Z = Zone.SurfaceZ, Name = zm.PlaceName(wx, wy), SurfaceTier = zm.SurfaceTierAt(wx, wy) };
        var (floor, marks, cover, coverPercent) = (Terrains.Tag(land, "Floor"), Terrains.Tag(land, "Marks"), Terrains.Tag(land, "Cover"), Terrains.Number(land, "CoverPercent"));
        // 往下的樓梯在哪一格由區的編號決定
        var (sx, sy) = zm.StairsDownPosition(wx, wy, zone.Z);
        var stairs = zm.HasStairsDown(wx, wy, zone.Z);
        var solid = village ? new string?[Zone.Width, Zone.Height] : SurfaceRock(land, rng);
        PlantTrees(land, solid, village, rng);
        OpenUp(solid, stairs ? (sx, sy) : null);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                // 留很多空白，地圖才不會滿是符號，生物和樹看得出來
                zone.Add(GameObjectFactory.Create(rng.Next(100) < coverPercent ? cover : rng.Next(8) < 5 ? floor : marks, rng), x, y);
                if (solid[x, y] is { } thing) zone.Add(GameObjectFactory.Create(thing, rng), x, y);
            }
        if (stairs) zone.Add(GameObjectFactory.Create("StairsDown", rng), sx, sy);

        if (village)
        {
            // 商人（V2）：開局村一定有，其他村照 ZoneSeed 的 salt 7 擲 30%；位置用另一個 salt 的亂數，不動村子的
            Random? merchantRng = null;
            if ((wx, wy) == zm.Villages[0] || new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.MerchantSalt)).Next(100) < VillageBuilder.MerchantChancePercent)
                merchantRng = new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.MerchantSalt + 1));
            VillageBuilder.Build(zone, sx, sy, rng, merchantRng);
            if ((wx, wy) == zm.Villages[0]) VillageBuilder.SellPickaxe(zone, now: true);
            VillageBuilder.AddLamps(zone, new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, VillageBuilder.LampSalt)));
            return zone;
        }
        PopulateSurface(zone, land, rng);
        foreach (var o in Enumerable.Range(0, Dice.Roll(Terrains.Tag(land, "SpecialCount", "0"), rng)).Select(_ => GameObjectFactory.Create(Terrains.Tag(land, "Special"), rng))) DropSomewhere(zone, o, rng);
        ScatterItems(zone, rng);
        return zone;
    }

    // 地表的岩石：照平滑的雜訊成片，最外圈兩格留空，隔壁區才走得過來
    private static string?[,] SurfaceRock(string land, Random rng)
    {
        var solid = new string?[Zone.Width, Zone.Height];
        var percent = Terrains.Number(land, "RockPercent");
        if (percent == 0) return solid;
        var noise = new Noise(rng.Next());
        double At(int x, int y) => noise.Fractal(x * 0.06, y * 0.12);
        var values = (from x in Enumerable.Range(2, Zone.Width - 4) from y in Enumerable.Range(2, Zone.Height - 4) select (x, y, v: At(x, y))).OrderByDescending(p => p.v).ToList();
        foreach (var (x, y, _) in values.Take(values.Count * percent / 100)) solid[x, y] = Terrains.Tag(land, "Rock");
        return solid;
    }

    // 樹林：撒幾個中心，周圍機率遞減長樹；再加零星的
    private static void PlantTrees(string land, string?[,] solid, bool village, Random rng)
    {
        var trees = Terrains.Tag(land, "Trees").Split(',');
        void Plant(int x, int y, string tree)
        {
            if (Zone.Inside(x, y) && solid[x, y] == null && !(village && VillageBuilder.Covers(x, y))) solid[x, y] = tree;
        }
        for (var c = Terrains.Number(land, "Groves"); c > 0; c--)
        {
            int cx = rng.Next(Zone.Width), cy = rng.Next(Zone.Height), r = rng.Next(3, 8);
            var tree = trees[rng.Next(trees.Length)];
            for (var x = cx - r; x <= cx + r; x++)
                for (var y = cy - r; y <= cy + r; y++)
                {
                    var d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy) * 2.0);
                    if (d <= r && rng.NextDouble() <= 0.65 * (1 - d / (r + 1))) Plant(x, y, tree);
                }
        }
        for (var i = Terrains.Number(land, "Loose"); i > 0; i--) Plant(rng.Next(Zone.Width), rng.Next(Zone.Height), trees[rng.Next(trees.Length)]);
    }

    // 樓梯那一格清空，並開一條直路通到最近的上下邊；走不到的小空洞填起來，人才不會困在裡面
    private static void OpenUp(string?[,] solid, (int x, int y)? stairs)
    {
        if (stairs is { } s)
            for (var y = s.y; Zone.Inside(s.x, y); y += s.y < Zone.Height / 2 ? -1 : 1) solid[s.x, y] = null;
        // 走得到的裡面最大的一片；其他的小空洞填成旁邊那種東西
        var group = new int[Zone.Width, Zone.Height];
        var sizes = new List<int> { 0 };
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (solid[x, y] != null || group[x, y] != 0) continue;
                var queue = new Queue<(int x, int y)>();
                queue.Enqueue((x, y));
                group[x, y] = sizes.Count;
                var size = 0;
                while (queue.TryDequeue(out var at))
                {
                    size++;
                    foreach (var n in GameState.Neighbors(at.x, at.y))
                    {
                        if (solid[n.x, n.y] != null || group[n.x, n.y] != 0) continue;
                        group[n.x, n.y] = sizes.Count;
                        queue.Enqueue(n);
                    }
                }
                sizes.Add(size);
            }
        var main = sizes.IndexOf(sizes.Max());
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                if (solid[x, y] == null && group[x, y] != main) solid[x, y] = GameState.Neighbors(x, y).Select(n => solid[n.x, n.y]).FirstOrDefault(t => t != null);
    }

    // 地下：岩石的形狀在 CaveShapes，每一個出入口（樓梯、通到隔壁區的洞口）都挖通。
    // 形狀裡會有走不到的空洞，生物、箱子、東西只放在走得到的地方
    public static Zone Cave(ZoneManager zm, int wx, int wy, int z, Random rng)
    {
        var zone = new Zone { WX = wx, WY = wy, Z = z, Name = zm.PlaceName(wx, wy), SurfaceTier = zm.SurfaceTierAt(wx, wy) };
        var openings = zm.CaveOpenings(wx, wy, z);
        var (ux, uy) = openings[0];
        var rock = CaveShapes.Build(openings, rng);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                zone.Add(GameObjectFactory.Create(rock[x, y] ?? (rng.Next(100) < 50 ? "CaveFloor" : "CaveFloorMarks"), rng), x, y);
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
        var reach = Reachable(zone, ux, uy);
        // 越深換越強的生物；沒有那一階的表就用淺一點的
        var tier = zone.Tier;
        while (!Populations.Has($"Cave {tier}")) tier--;
        foreach (var (blueprint, count) in Populations.Roll($"Cave {tier}", rng)) AddPack(zone, blueprint, count, rng, reach);
        AddChest(zone, ux, uy, reach, rng);
        ScatterItems(zone, rng, reach);
        return zone;
    }

    // 從 (x, y) 不用挖就走得到的格子
    public static bool[,] Reachable(Zone zone, int x, int y)
    {
        var seen = new bool[Zone.Width, Zone.Height];
        seen[x, y] = true;
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue((x, y));
        while (queue.TryDequeue(out var at))
            foreach (var n in GameState.Neighbors(at.x, at.y))
            {
                if (seen[n.x, n.y] || IsSolid(zone, n.x, n.y)) continue;
                seen[n.x, n.y] = true;
                queue.Enqueue(n);
            }
        return seen;
    }

    // 地表一區當成幾塊，每一塊照地形的 PartyPercent 有沒有一隊哥布林（Qud 的地表樣板一塊最多 200 格；算 10 塊是推算的）
    private const int SurfaceBlocks = 10;

    private static void PopulateSurface(Zone zone, string land, Random rng)
    {
        foreach (var (blueprint, count) in Populations.Roll(Terrains.Tag(land, "Creatures"), rng))
            for (var i = 0; i < count; i++) Place(zone, blueprint, rng, null, null);
        for (var i = 0; i < SurfaceBlocks; i++)
            if (rng.Next(100) < Terrains.Number(land, "PartyPercent")) AddPack(zone, "Goblin", Populations.Roll("Goblin Party", rng).Sum(p => p.Count), rng);
    }

    // 一群同一種的，放在一起
    public static void AddPack(Zone zone, string blueprint, int count, Random rng, bool[,]? reach = null)
    {
        GameObject? leader = null;
        for (var i = 0; i < count; i++)
        {
            var c = Place(zone, blueprint, rng, reach, leader);
            leader ??= c;
        }
    }

    // 放一隻生物：走得進去、離樓梯 8 格以上；reach 有值時只放在那些格子。
    // near 有值時放在牠旁邊 3 格內，擠不下才放別處；都放不下（很小的洞穴）就挑離樓梯最遠的，再不行回傳 null
    private static GameObject? Place(Zone zone, string blueprint, Random rng, bool[,]? reach, GameObject? near)
    {
        var c = GameObjectFactory.Create(blueprint, rng, zone.Tier);
        var stairs = zone.AllObjects().Where(o => o.HasTag("Stairs")).Select(o => (o.X, o.Y)).ToList();
        int FromStairs(int x, int y) => stairs.Count == 0 ? int.MaxValue : stairs.Min(s => Math.Abs(s.X - x) + Math.Abs(s.Y - y));
        bool Open(int x, int y) => reach?[x, y] != false && zone.CanEnter(c, x, y);
        GameObject Put((int x, int y) at)
        {
            zone.Add(c, at.x, at.y);
            c.GetStat(Stats.Energy)!.BaseValue = rng.Next(1000);
            return c;
        }

        var cells = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where Open(x, y) select (x, y)).ToList();
        if (cells.Count == 0) return null;
        var far = cells.Where(p => FromStairs(p.x, p.y) >= 8).ToList();
        if (near != null && far.Where(p => Math.Max(Math.Abs(p.x - near.X), Math.Abs(p.y - near.Y)) <= 3).ToList() is { Count: > 0 } beside)
            return Put(beside[rng.Next(beside.Count)]);
        return Put(far.Count > 0 ? far[rng.Next(far.Count)] : cells.MaxBy(p => FromStairs(p.x, p.y)));
    }

    // 地上隨機放 2～3 樣東西（照這一區階級的 Loot 表）
    private static void ScatterItems(Zone zone, Random rng, bool[,]? reach = null)
    {
        for (var count = rng.Next(2, 4); count > 0; count--)
            foreach (var o in Populations.Create("Loot", zone.Tier, rng)) DropSomewhere(zone, o, rng, reach);
    }

    // 放在走得進去、沒有樓梯和別的東西的格子
    private static void DropSomewhere(Zone zone, GameObject thing, Random rng, bool[,]? reach = null)
    {
        for (var tries = 0; tries < 2000; tries++)
        {
            int x = rng.Next(Zone.Width), y = rng.Next(Zone.Height);
            if (IsSolid(zone, x, y) || reach?[x, y] == false || zone.ObjectsAt(x, y).Any(o => o.HasTag("Stairs") || o.IsCreature || o.GetPart<Physics>()?.Takeable == true)) continue;
            zone.Add(thing, x, y);
            return;
        }
    }

    // 洞穴裡放一個箱子：離樓梯至少 8 格，而且三面以上是岩石的角落，才不會擋住路
    private static void AddChest(Zone zone, int ux, int uy, bool[,] reach, Random rng)
    {
        var corners = (from x in Enumerable.Range(1, Zone.Width - 2)
            from y in Enumerable.Range(1, Zone.Height - 2)
            where reach[x, y] && zone.ObjectsAt(x, y).Count == 1 && Math.Max(Math.Abs(x - ux), Math.Abs(y - uy)) >= 8
                  && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Count(d => IsSolid(zone, x + d.Item1, y + d.Item2)) >= 3
            select (x, y)).ToList();
        if (corners.Count == 0) return;
        var (cx, cy) = corners[rng.Next(corners.Count)];
        zone.Add(GameObjectFactory.Create("Chest", rng, zone.Tier), cx, cy);
    }

    private static bool IsSolid(Zone zone, int x, int y) => zone.ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true);
}
