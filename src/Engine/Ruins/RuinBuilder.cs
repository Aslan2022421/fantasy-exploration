namespace FantasyExploration.Engine;

// 把遺跡的平面圖放成物件：地表是入口與毀損的地上部分，往下每一層是一張圖（RuinLayouts、RuinDamage）加上怪、寶箱、遺物。
// 每一隻主人都記著是哪一座遺跡的（標籤 Ruin），守著遺物的另有 RuinGuard
public static class RuinBuilder
{
    public const string Tag = "Ruin", GuardTag = "RuinGuard";
    public const string Wall = "RuinWall", Floor = "RuinFloor", Marks = "RuinFloorMarks", Rubble = "Rubble", Moss = "RuinMoss", OldDoor = "OldDoor";

    // 上下樓梯至少隔幾格（橫的），才要走過大半層；自訂
    private const int StairsApart = 25;

    // 吸血鬼（G12）：地下第 4 層起，每層 5% 有一隻；用自己的鹽，不影響其他生成
    private const int VampireSalt = 105, VampireDepth = 4, VampirePercent = 5;

    // 往下的樓梯在哪：地表在建築中間，底下每一層離上面那一座夠遠
    public static (int x, int y) StairsAt(ZoneManager zm, Ruin ruin, int z)
    {
        (int x, int y) at = (0, 0);
        for (var level = Zone.SurfaceZ; level <= z; level++)
        {
            var rng = new Random(zm.ZoneSeed(ruin.WX, ruin.WY, level, 27));
            var last = at;
            do at = level == Zone.SurfaceZ ? (rng.Next(36, 45), rng.Next(10, 15)) : (rng.Next(6, Zone.Width - 6), rng.Next(4, Zone.Height - 4));
            while (level > Zone.SurfaceZ && Math.Abs(at.x - last.x) < StairsApart);
        }
        return at;
    }

    // ---- 地表 ----

    // 地上的部分佔多大。礦坑地上是幾間礦工的屋子
    private static (int X0, int Y0, int X1, int Y1) Footprint(RuinKind kind) => kind switch
    {
        RuinKind.Castle => (21, 4, 58, 20),
        RuinKind.Tower => (28, 5, 52, 19),
        RuinKind.Temple => (17, 5, 62, 19),
        RuinKind.Tomb => (24, 6, 56, 18),
        RuinKind.Town => (12, 2, 67, 22),
        _ => (24, 4, 56, 20),
    };

    // 蓋在地形上面：牆寫進 solid，回傳哪幾格要鋪什麼地板。河裡的那幾格讓給河
    public static string?[,] OnSurface(Ruin ruin, string land, string?[,] solid, bool[,] wet, (int x, int y) mouth, Random rng)
    {
        var plan = RuinLayouts.Draw(ruin.Kind == RuinKind.Mine ? RuinKind.Town : ruin.Kind, Footprint(ruin.Kind), rng);
        RuinDamage.Apply(plan, ruin.Fate, (rng.Next(2) == 0 ? 3 : Zone.Width - 4, rng.Next(4, 21)), mouth, surface: true);
        foreach (var (x, y) in GameState.Neighbors(mouth.x, mouth.y).Append(mouth)) if (!plan.IsOpen(x, y)) plan.Cells[x, y] = RuinCell.Floor;
        var floors = new string?[Zone.Width, Zone.Height];
        foreach (var (x, y) in RuinPlan.All)
        {
            if (plan[x, y] == RuinCell.Rock || (land == TerrainFeatures.River && wet[x, y])) continue;
            (wet[x, y], solid[x, y]) = (false, plan[x, y] == RuinCell.Wall ? Wall : null);
            floors[x, y] = FloorOf(plan, x, y, rng);
        }
        LairBuilder.DryGround(solid, wet, mouth);
        return floors;
    }

    private static string FloorOf(RuinPlan plan, int x, int y, Random rng) =>
        plan[x, y] == RuinCell.Rubble ? Rubble : plan.Overgrown[x, y] && rng.Next(4) > 0 ? Moss : rng.Next(6) == 0 ? Marks : Floor;

    // 地上的雕像與一群怪，在建築附近；獨居的怪獸待在最底層
    public static void AddOutside(ZoneManager zm, Zone zone, Ruin ruin, (int x, int y) mouth, Random rng)
    {
        var (x0, y0, x1, y1) = Footprint(ruin.Kind);
        var reach = ZoneBuilder.Reachable(zone, mouth.x, mouth.y);
        foreach (var (x, y) in RuinPlan.All) reach[x, y] &= x >= x0 - 3 && x <= x1 + 3 && y >= y0 - 2 && y <= y1 + 2;
        RuinFurnisher.AddMonuments(zone, ruin, RuinFurnisher.FactsOn(zm, ruin, Zone.SurfaceZ), reach, rng);
        if (ruin.Solitary) return;
        AddGroup(zone, ruin, Math.Max(1, Lairs.Group(rng)), rng, reach);
        if (ruin.Fate == RuinFate.Risen) OpenGraves(zone, reach, rng);
    }

    private static List<GameObject> AddGroup(Zone zone, Ruin ruin, int count, Random rng, bool[,] reach)
    {
        var pack = ZoneBuilder.AddPack(zone, ruin.Enemy, count, rng, reach);
        foreach (var o in pack) o.Tags[Tag] = ruin.Id;
        return pack;
    }

    // ---- 地下 ----

    public static Zone Level(ZoneManager zm, Ruin ruin, int z, Random rng)
    {
        var zone = new Zone { WX = ruin.WX, WY = ruin.WY, Z = z, Name = ruin.Name, SurfaceTier = ruin.Tier, TierOverride = ruin.Tier };
        var openings = zm.CaveOpenings(ruin.WX, ruin.WY, z);
        var up = zm.StairsDownPosition(ruin.WX, ruin.WY, z - 1);
        var plan = RuinLayouts.Draw(ruin.Kind, RuinLayouts.Whole, rng);
        var bottom = z == ruin.Bottom;
        var deepest = bottom ? plan.Rooms()[0] : null;
        RuinDamage.Apply(plan, ruin.Fate, up, deepest != null ? deepest[deepest.Count / 2] : zm.StairsDownPosition(ruin.WX, ruin.WY, z), surface: false);
        // 這一層的坑洞，與上面那一層的坑洞掉下來的地方
        var (pit, landing) = (RuinFurnisher.PitOn(zm, ruin, z), RuinFurnisher.PitOn(zm, ruin, z - 1));
        if (pit is { } hole) plan.ClearAround(hole);
        var ways = openings.Concat(new[] { pit, landing }.OfType<(int x, int y)>()).ToList();
        foreach (var at in ways) plan.Reach(at);
        plan.Join();
        plan.TidyDoors();
        if (bottom) plan.ChooseVault(up, ways);
        Lay(zone, plan, ruin, rng);
        zone.Add(GameObjectFactory.Create("StairsUp", rng), up.x, up.y);
        if (zm.HasStairsDown(ruin.WX, ruin.WY, z))
        {
            var (x, y) = zm.StairsDownPosition(ruin.WX, ruin.WY, z);
            zone.Add(GameObjectFactory.Create("StairsDown", rng), x, y);
        }
        if (pit is { } deep) zone.Add(GameObjectFactory.Create(RuinFurnisher.Pit, rng), deep.x, deep.y);
        Fill(zm, zone, plan, ruin, up, ways, rng);
        return zone;
    }

    private static void Lay(Zone zone, RuinPlan plan, Ruin ruin, Random rng)
    {
        var rock = CaveShapes.Rocks[rng.Next(CaveShapes.Rocks.Length)];
        foreach (var (x, y) in RuinPlan.All)
        {
            if (plan[x, y] == RuinCell.Rock) { zone.Add(GameObjectFactory.Create(rock, rng), x, y); continue; }
            if (plan[x, y] == RuinCell.Wall) { AddWall(zone, plan, x, y, ruin.Fate != RuinFate.Abandoned, rng); continue; }
            var floor = FloorOf(plan, x, y, rng);
            if (ruin.Kind == RuinKind.Mine && floor is (Floor or Marks)) floor = rng.Next(2) == 0 ? "CaveFloor" : "CaveFloorMarks";
            zone.Add(GameObjectFactory.Create(floor, rng), x, y);
            if (plan[x, y] == RuinCell.Door) zone.Add(GameObjectFactory.Create(OldDoor, rng), x, y);
        }
    }

    // 牆照旁邊接著哪幾面牆換字；四邊都沒有接的是柱子，塌得太厲害的地方（pillars 是 false）只當成殘牆
    private static void AddWall(Zone zone, RuinPlan plan, int x, int y, bool pillars, Random rng)
    {
        var wall = GameObjectFactory.Create(Wall, rng);
        var look = wall.GetPart<Render>()!;
        // 兩格厚的牆，背對背的兩格不畫成相連：要有一格空地同時挨著兩邊
        look.RenderString = SurfaceShapes.Joint((dx, dy) => plan[x + dx, y + dy] is RuinCell.Wall or RuinCell.Door
            && GameState.Neighbors(x, y).Any(n => plan.IsOpen(n.x, n.y) && Math.Abs(n.x - x - dx) <= 1 && Math.Abs(n.y - y - dy) <= 1));
        if (pillars && look.RenderString == SurfaceShapes.Pillar) look.DisplayName = "石柱";
        zone.Add(wall, x, y);
    }

    // 先放遺物與鎖起來的房間，裡面不再放別的；再放怪、鑰匙、擺設
    private static void Fill(ZoneManager zm, Zone zone, RuinPlan plan, Ruin ruin, (int x, int y) up, List<(int x, int y)> ways, Random rng)
    {
        var reach = ZoneBuilder.Reachable(zone, up.x, up.y);
        if (plan.Vault.Count > 0) AddTreasure(zone, plan, ruin, rng);
        var locked = RuinFurnisher.AddLocked(zone, plan, ruin, ways, rng);
        foreach (var (x, y) in locked) reach[x, y] = false;
        foreach (var hole in zone.AllObjects().Where(o => o.HasPart<Pit>())) reach[hole.X, hole.Y] = false;
        foreach (var count in ruin.Below[zone.Depth - 1]) AddGroup(zone, ruin, count, rng, reach);
        AddWild(zone, plan, ruin, reach, rng);
        if (zone.Depth >= VampireDepth)
        {
            var vrng = new Random(zm.ZoneSeed(zone.WX, zone.WY, zone.Z, VampireSalt));
            if (vrng.Next(100) < VampirePercent) ZoneBuilder.AddPack(zone, "Vampire", 1, vrng, reach);
        }
        RuinFurnisher.AddKey(zone, locked, rng);
        RuinFurnisher.AddMonuments(zone, ruin, RuinFurnisher.FactsOn(zm, ruin, zone.Z), reach, rng);
        RuinFurnisher.AddTrap(zone, ruin, reach, rng);
        if (ruin.Kind == RuinKind.Tomb) RuinFurnisher.AddCoffins(zone, plan, ruin, reach, rng);
        else
        {
            RuinFurnisher.AddFurniture(zone, plan, ruin, reach, rng);
            if (ruin.Fate == RuinFate.Risen) OpenGraves(zone, reach, rng);
        }
        RuinFurnisher.AddDisplayCase(zone, ruin, reach, new Random(zm.ZoneSeed(zone.WX, zone.WY, zone.Z, RuinFurnisher.DisplayCaseSalt)));
        if (ruin.Kind == RuinKind.Mine) AddOre(zone, plan, ruin, reach, rng);
        ZoneBuilder.ScatterItems(zone, rng, reach);
        WebBuilder.Place(zm, zone, reach);
    }

    // 死者爬起來的地方：幾具從裡面推開的棺木，多寡自訂
    private static void OpenGraves(Zone zone, bool[,] reach, Random rng)
    {
        var free = RuinPlan.All.Where(p => reach[p.x, p.y] && zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor"))).ToList();
        foreach (var (x, y) in Ruins.Shuffled(free, rng).Take(rng.Next(4, 9))) zone.Add(GameObjectFactory.Create("OpenCoffin", rng), x, y);
    }

    // 寶箱離門口最遠，裡面有遺物；守著的那一隻就在旁邊
    private static void AddTreasure(Zone zone, RuinPlan plan, Ruin ruin, Random rng)
    {
        var (dx, dy) = plan.VaultDoor;
        var (x, y) = plan.Vault.OrderByDescending(p => Math.Abs(p.x - dx) + Math.Abs(p.y - dy)).ThenBy(p => p).First();
        var chest = GameObjectFactory.Create("RelicChest", rng, ruin.Tier);
        chest.GetPart<Inventory>()!.Add(Relics.Create(ruin, rng));
        zone.Add(chest, x, y);
        var inside = new bool[Zone.Width, Zone.Height];
        foreach (var p in plan.Vault) inside[p.x, p.y] = p != (x, y);
        if (AddGroup(zone, ruin, 1, rng, inside) is [var guard]) guard.Tags[GuardTag] = ruin.Id;
    }

    // 幾間只有一個出口的房間住著那一階的洞穴生物（SultanDungeon 的 abandoned）；獨居的怪獸沒有同伴，整層都是牠們。
    // 總數不超過 Ruins.MostCreatures
    private const int WildRooms = 3;

    private static void AddWild(Zone zone, RuinPlan plan, Ruin ruin, bool[,] reach, Random rng)
    {
        var room = Ruins.MostCreatures - zone.Creatures.Count;
        var tier = ruin.Tier;
        while (!Populations.Has($"Cave {tier}")) tier--;
        if (ruin.Solitary)
        {
            for (var left = rng.Next(7, 11); left > 0 && room > 0; left--)
            {
                var kinds = Populations.Roll($"Cave {tier}", rng);
                if (kinds.Count == 0) continue;
                var (blueprint, count) = kinds[rng.Next(kinds.Count)];
                room -= ZoneBuilder.AddPack(zone, blueprint, Math.Min(count, room), rng, reach).Count;
            }
            return;
        }
        var stairs = zone.AllObjects().Where(o => o.HasTag("Stairs")).Select(o => (o.X, o.Y));
        foreach (var den in Ruins.Shuffled(plan.DeadEnds(stairs.Concat(plan.Vault), 6, 200), rng).Take(WildRooms))
        {
            var inside = new bool[Zone.Width, Zone.Height];
            foreach (var (x, y) in den) inside[x, y] = reach[x, y];
            foreach (var (blueprint, count) in Populations.Roll($"Cave {tier}", rng).Take(1))
                if (room > 0) room -= ZoneBuilder.AddPack(zone, blueprint, Math.Min(count, room), rng, inside).Count;
        }
    }

    // 礦：散在坑道的牆邊，越深越值錢，多寡自訂
    private static readonly string[] Ores = { "CopperOre", "IronOre", "SilverOre", "FrostCrystal" };

    private static void AddOre(Zone zone, RuinPlan plan, Ruin ruin, bool[,] reach, Random rng)
    {
        var first = Array.IndexOf(Ores, RuinHistory.OreOf(ruin.Tier));
        var deep = (double)zone.Depth / ruin.Below.Count;
        var beside = RuinPlan.All.Where(p => reach[p.x, p.y] && RuinPlan.Sides.Any(s => plan[p.x + s.dx, p.y + s.dy] == RuinCell.Rock) && zone.ObjectsAt(p.x, p.y).All(o => o.HasTag("Floor"))).ToList();
        foreach (var (x, y) in Ruins.Shuffled(beside, rng).Take(rng.Next(6, 11)))
        {
            // 最底層多半是好一級的礦
            var grade = Math.Min(Ores.Length - 1, first + (rng.NextDouble() < deep * 0.6 ? 1 : 0));
            zone.Add(GameObjectFactory.Create(Ores[grade], rng), x, y);
        }
    }
}
