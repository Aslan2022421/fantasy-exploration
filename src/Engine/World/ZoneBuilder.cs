namespace FantasyExploration.Engine;

// 生成一區（照 Qud 的 ZoneBuilder）：地下是岩石裡的洞穴，地表在 ZoneBuilder.Surface.cs；生物、箱子、東西怎麼放兩邊共用。物件都照藍圖生
public static partial class ZoneBuilder
{
    // 用自己的亂數，不動那一區原本放的東西
    public const int CaveGlobalsSalt = 85;

    // 地下：岩石的形狀在 CaveShapes，每一個出入口（樓梯、通到隔壁區的洞口）都挖通。
    // 形狀裡會有走不到的空洞，生物、箱子、東西只放在走得到的地方
    public static Zone Cave(ZoneManager zm, int wx, int wy, int z, Random rng)
    {
        if (zm.RuinLevel(wx, wy, z) is { } ruin) return RuinBuilder.Level(zm, ruin, z, rng);
        var zone = new Zone { WX = wx, WY = wy, Z = z, Name = zm.PlaceName(wx, wy, z), SurfaceTier = zm.SurfaceTierAt(wx, wy) };
        var openings = zm.CaveOpenings(wx, wy, z);
        var (ux, uy) = openings[0];
        var rock = CaveShapes.Build(openings, rng);
        var (ores, tint) = OreBuilder.Below(zm, wx, wy, z, rock);
        zone.RockColor = tint;
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                zone.Add(ores[x, y] ?? GameObjectFactory.Create(rock[x, y] ?? (rng.Next(100) < 50 ? "CaveFloor" : "CaveFloorMarks"), rng), x, y);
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
        if (zm.Lairs.At(wx, wy) is { } lair && z <= lair.Bottom)
        {
            LairBuilder.Fill(zone, lair, reach, (ux, uy), rng, new Random(zm.ZoneSeed(wx, wy, z, HeroParties.LairSalt)), zm);
            ScatterItems(zone, rng, reach);
            WebBuilder.Place(zm, zone, reach);
            return zone;
        }
        // 越深換越強的生物；沒有那一階的表就用淺一點的
        var tier = zone.Tier;
        while (!Populations.Has($"Cave {tier}")) tier--;
        var packs = new List<List<GameObject>>();
        foreach (var (blueprint, count) in Populations.Roll($"Cave {tier}", rng))
        {
            var pack = AddPack(zone, blueprint, count, rng, reach);
            // 連著兩群同一種的是同一隊（哥布林）
            if (packs.LastOrDefault() is [var before, ..] && before.Blueprint == blueprint) packs[^1].AddRange(pack);
            else packs.Add(pack);
        }
        AddChest(zone, ux, uy, reach, rng, zone.Tier);
        ScatterItems(zone, rng, reach);
        HeroParties.Place(zm, zone, packs, reach);
        // 哪一階的洞穴都可能零星長著的，散著放
        var sparse = new Random(zm.ZoneSeed(wx, wy, z, CaveGlobalsSalt));
        foreach (var (blueprint, count) in Populations.Roll("Cave Globals", sparse))
            for (var i = 0; i < count; i++) Place(zone, blueprint, sparse, reach, null);
        WebBuilder.Place(zm, zone, reach);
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

    // 一群同一種的，放在一起；near 有值時放在牠旁邊。回傳放下去的那幾隻
    public static List<GameObject> AddPack(Zone zone, string blueprint, int count, Random rng, bool[,]? reach = null, GameObject? near = null)
    {
        var pack = new List<GameObject>();
        if (!GameObjectFactory.Get(blueprint).Tags.ContainsKey("Creature"))
        {
            AddPuddles(zone, blueprint, count, rng, reach);
            return pack;
        }
        for (var i = 0; i < count; i++)
            if (Place(zone, blueprint, rng, reach, near ?? pack.FirstOrDefault()) is { } c) pack.Add(c);
        MakeYoung(pack, rng);
        return pack;
    }

    // 一群野獸有 25% 會有幼崽（G15）：兩隻以上才有，大的群最多兩隻，至少留一隻成年的
    private const int YoungPackPercent = 25;

    internal static void MakeYoung(List<GameObject> pack, Random rng)
    {
        if (pack.Count < 2 || pack[0].GetPart<BeastLife>() == null || rng.Next(100) >= YoungPackPercent) return;
        var count = Math.Min(pack.Count >= 4 ? rng.Next(1, 3) : 1, pack.Count - 1);
        foreach (var c in pack.OrderBy(_ => rng.Next()).Take(count)) c.GetPart<BeastLife>()!.MakeYoung();
    }

    // 生成表裡的一灘一灘（黏怪窩的黏液）：從一隻黏怪腳邊開始，往旁邊一格一格長出去；沒有黏怪、沒地方了就不放
    private static void AddPuddles(Zone zone, string blueprint, int count, Random rng, bool[,]? reach)
    {
        if (zone.Creatures.LastOrDefault(c => c.HasPart<LiquidBurst>()) is not { } start) return;
        var edge = new List<(int x, int y)> { (start.X, start.Y) };
        var seen = new HashSet<(int, int)>(edge);
        while (count > 0 && edge.Count > 0)
        {
            var at = edge[rng.Next(edge.Count)];
            edge.Remove(at);
            zone.PutPool(GameObjectFactory.Create(blueprint, rng, zone.Tier), at.x, at.y, rng);
            count--;
            foreach (var n in GameState.Neighbors(at.x, at.y))
                if (reach?[n.x, n.y] != false && !IsSolid(zone, n.x, n.y) && !IsRoad(zone, n.x, n.y) && !zone.ObjectsAt(n.x, n.y).Any(o => o.HasTag("Stairs")) && seen.Add(n)) edge.Add(n);
        }
    }

    // 放一隻生物：走得進去、離樓梯 8 格以上；reach 有值時只放在那些格子。
    // near 有值時放在牠旁邊 3 格內，擠不下才放別處；都放不下（很小的洞穴）就挑離樓梯最遠的，再不行回傳 null
    private static GameObject? Place(Zone zone, string blueprint, Random rng, bool[,]? reach, GameObject? near)
    {
        var c = GameObjectFactory.Create(blueprint, rng, zone.Tier);
        var stairs = zone.AllObjects().Where(o => o.HasTag("Stairs")).Select(o => (o.X, o.Y)).ToList();
        int FromStairs(int x, int y) => stairs.Count == 0 ? int.MaxValue : stairs.Min(s => Math.Abs(s.X - x) + Math.Abs(s.Y - y));
        bool Open(int x, int y) => reach?[x, y] != false && !IsRoad(zone, x, y) && zone.CanEnter(c, x, y) && (c.Swims || !zone.IsDeep(x, y));
        GameObject Put((int x, int y) at)
        {
            zone.Add(c, at.x, at.y);
            c.GetStat(Stats.Energy)!.BaseValue = rng.Next(1000);
            return c;
        }

        // 先隨機試幾格，多半一下就中，不用把整區掃過一遍
        for (var tries = 0; near == null && tries < 40; tries++)
        {
            int x = rng.Next(Zone.Width), y = rng.Next(Zone.Height);
            if (Open(x, y) && FromStairs(x, y) >= 8) return Put((x, y));
        }
        var cells = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where Open(x, y) select (x, y)).ToList();
        if (cells.Count == 0) return null;
        var far = cells.Where(p => FromStairs(p.x, p.y) >= 8).ToList();
        if (near != null && far.Where(p => Math.Max(Math.Abs(p.x - near.X), Math.Abs(p.y - near.Y)) <= 3).ToList() is { Count: > 0 } beside)
            return Put(beside[rng.Next(beside.Count)]);
        return Put(far.Count > 0 ? far[rng.Next(far.Count)] : cells.MaxBy(p => FromStairs(p.x, p.y)));
    }

    // 地上隨機放 2～3 樣東西（照這一區階級的 Loot 表）
    public static void ScatterItems(Zone zone, Random rng, bool[,]? reach = null)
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
            if (IsSolid(zone, x, y) || IsRoad(zone, x, y) || reach?[x, y] == false || zone.ObjectsAt(x, y).Any(o => o.HasTag("Stairs") || o.IsCreature || o.GetPart<Physics>()?.Takeable == true)) continue;
            zone.Add(thing, x, y);
            return;
        }
    }

    // 洞穴裡放一個箱子：離樓梯至少 8 格，而且三面以上是岩石的角落，才不會擋住路。
    // anywhere 是一定要放：沒有那種角落就挑走得到的空地，離樓梯遠的
    public static void AddChest(Zone zone, int ux, int uy, bool[,] reach, Random rng, int tier, bool anywhere = false)
    {
        var corners = (from x in Enumerable.Range(1, Zone.Width - 2)
            from y in Enumerable.Range(1, Zone.Height - 2)
            where reach[x, y] && zone.ObjectsAt(x, y).Count == 1 && Math.Max(Math.Abs(x - ux), Math.Abs(y - uy)) >= 8
                  && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Count(d => IsSolid(zone, x + d.Item1, y + d.Item2)) >= 3
            select (x, y)).ToList();
        if (corners.Count == 0 && anywhere)
            corners = zone.AllObjects().Where(o => o.HasTag("Floor") && reach[o.X, o.Y] && zone.ObjectsAt(o.X, o.Y).Count == 1).Select(o => (o.X, o.Y))
                .OrderByDescending(p => Math.Max(Math.Abs(p.X - ux), Math.Abs(p.Y - uy))).Take(20).ToList();
        if (corners.Count == 0) return;
        var (cx, cy) = corners[rng.Next(corners.Count)];
        zone.Add(GameObjectFactory.Create("Chest", rng, tier), cx, cy);
    }

    // 路與橋上不生東西（照 Qud 的 SpawnBlocker）
    public static bool IsRoad(Zone zone, int x, int y) => zone.ObjectsAt(x, y).Any(o => o.HasTag("Road"));

    private static bool IsSolid(Zone zone, int x, int y) => zone.ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true);
}
