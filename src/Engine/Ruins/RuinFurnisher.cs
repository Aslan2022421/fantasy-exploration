namespace FantasyExploration.Engine;

// 遺跡房間裡的東西：上鎖的房間與鑰匙、坑洞、牆上的機關、墓碑壁畫雕像、棺材、以前的人留下的家具。
// 都放在走得到的地方，不擋住路，也不把往下的路鎖起來（上鎖的只有一個出口的房間，樓梯不會在裡面）
public static class RuinFurnisher
{
    public const string LockedDoor = "RuinLockedDoor", Key = "RuinKey", Pit = "RuinPit", Trap = "TrapWall", Coffin = "Coffin";

    // 一層有一個箱子的機率、有一個牆上機關的機率（SultanDungeon：80% 有一個 RandomChest；Cubbies_Scholarship 的甲蟲機關佔 45/141）；
    // 箱子那一間上鎖的機率、有坑洞的機率是自訂（Qud 的 Halls 每條走道約二十分之一是坑洞，一層約十條）
    private const int ChestPercent = 80, TrapPercent = 32, LockPercent = 50, PitPercent = 40;

    // 展示櫃（G10）：每層 20% 有一個，裡面擺一件那一階的稀有近戰武器；用自己的亂數，不動其他擺設
    public const int DisplayCaseSalt = 104;
    private const int DisplayCasePercent = 20;

    // ---- 坑洞：上下兩層都要知道在哪，所以位置只看種子 ----

    // 坑洞離樓梯、離上面掉下來的地方至少幾格
    private const int PitApart = 6;

    // 第 z 層的坑洞在哪；沒有是 null。地表與最底層沒有
    public static (int x, int y)? PitOn(ZoneManager zm, Ruin ruin, int z)
    {
        if (z <= Zone.SurfaceZ || z >= ruin.Bottom) return null;
        var rng = new Random(zm.ZoneSeed(ruin.WX, ruin.WY, z, 28));
        if (rng.Next(100) >= PitPercent) return null;
        var avoid = new[] { z - 1, z, z + 1 }.Where(l => l < ruin.Bottom).Select(l => RuinBuilder.StairsAt(zm, ruin, l)).ToList();
        while (true)
        {
            var at = (x: rng.Next(8, Zone.Width - 8), y: rng.Next(4, Zone.Height - 4));
            if (avoid.All(s => Math.Max(Math.Abs(s.x - at.x), Math.Abs(s.y - at.y)) >= PitApart)) return at;
        }
    }

    // ---- 上鎖的房間 ----

    // 箱子放在只有一個出口的房間，有一半上鎖；最底層放遺物的那一間一定鎖。鑰匙這時候還沒放（AddKey），回傳鎖起來的格子
    public static HashSet<(int x, int y)> AddLocked(Zone zone, RuinPlan plan, Ruin ruin, IEnumerable<(int x, int y)> avoid, Random rng)
    {
        var locked = new HashSet<(int x, int y)>();
        if (plan.Vault.Count > 0)
        {
            Lock(zone, plan.VaultDoor, rng);
            locked.UnionWith(plan.Vault.Append(plan.VaultDoor));
            return locked;
        }
        if (rng.Next(100) >= ChestPercent || plan.DeadEnds(avoid, 4, 90) is not { Count: > 0 } rooms) return locked;
        var room = rooms[rng.Next(rooms.Count)];
        var door = plan.DoorsOf(room)[0];
        var (x, y) = room.OrderByDescending(p => Math.Abs(p.x - door.x) + Math.Abs(p.y - door.y)).ThenBy(p => p).First();
        zone.Add(GameObjectFactory.Create("Chest", rng, ruin.Tier), x, y);
        if (rng.Next(100) >= LockPercent) return locked;
        Lock(zone, door, rng);
        locked.UnionWith(room.Append(door));
        return locked;
    }

    private static void Lock(Zone zone, (int x, int y) at, Random rng)
    {
        foreach (var old in zone.ObjectsAt(at.x, at.y).Where(o => o.HasPart<Door>()).ToList()) zone.Remove(old);
        var door = GameObjectFactory.Create(LockedDoor, rng);
        door.GetPart<Door>()!.Key = zone.Id;
        zone.Add(door, at.x, at.y);
    }

    // 鑰匙在同一層某隻怪身上，牠不會關在鎖起來的房間裡；打倒就掉出來
    public static void AddKey(Zone zone, HashSet<(int x, int y)> locked, Random rng)
    {
        if (locked.Count == 0) return;
        var holders = zone.Creatures.Where(o => !locked.Contains((o.X, o.Y))).ToList();
        var key = GameObjectFactory.Create(Key, rng);
        key.Tags["Key"] = zone.Id;
        if (holders.Count == 0)
        {
            // 一隻都沒有放成功時放在樓梯上，鎖著的房間才進得去
            var stairs = zone.AllObjects().First(o => o.HasPart<StairsUp>());
            zone.Add(key, stairs.X, stairs.Y);
            return;
        }
        var holder = holders[rng.Next(holders.Count)];
        (holder.GetPart<Inventory>() ?? holder.AddPart(new Inventory())).Add(key);
    }

    // ---- 史事 ----

    // 七段分在哪一層：建立那一段在地表的入口旁，其他六段輪流分給底下每一層
    public static List<Fact> FactsOn(ZoneManager zm, Ruin ruin, int z)
    {
        if (z == Zone.SurfaceZ) return new() { ruin.Facts[Ruin.FoundedFact] };
        var rest = Ruins.Shuffled(ruin.AllFacts.Skip(1), new Random(zm.ZoneSeed(ruin.WX, ruin.WY, Zone.SurfaceZ, 29)));
        return rest.Where((_, i) => i % ruin.Below.Count == z - Zone.SurfaceZ - 1).ToList();
    }

    // 建立的是雕像，出名、最強的時候是壁畫，毀滅、滅亡、現在是墓碑（現在那一段是後來路過的人刻的）
    private static (string Blueprint, string Intro) MonumentFor(Ruin ruin, Fact fact)
    {
        var i = ruin.AllFacts.ToList().IndexOf(fact);
        return i switch
        {
            Ruin.FoundedFact or 4 => ("RuinStatue", "底座上刻著"),
            Ruin.FamedFact or 5 => ("Mural", "壁畫底下寫著"),
            Ruin.NowFact => ("Gravestone", "後來路過的人在碑上刻著"),
            _ => ("Gravestone", "碑上刻著"),
        };
    }

    public static void AddMonuments(Zone zone, Ruin ruin, IEnumerable<Fact> facts, bool[,] reach, Random rng)
    {
        foreach (var fact in facts)
        {
            var (blueprint, intro) = MonumentFor(ruin, fact);
            // 礦坑沒有砌的牆，壁畫畫在岩壁上
            if ((blueprint == "Mural" ? WallSpots(zone, reach) : Spare(zone, reach, 5)) is not { Count: > 0 } spots) continue;
            var (x, y) = spots[rng.Next(spots.Count)];
            if (blueprint == "Mural") foreach (var wall in zone.ObjectsAt(x, y).Where(o => o.HasTag("Wall")).ToList()) zone.Remove(wall);
            var o = GameObjectFactory.Create(blueprint, rng);
            (o.GetPart<Monument>()!.FactId, o.GetPart<Monument>()!.Intro) = (fact.Id, intro);
            zone.Add(o, x, y);
        }
    }

    // ---- 牆上的機關、棺材、家具 ----

    // 放出來的是蟲類，照階級挑
    public static void AddTrap(Zone zone, Ruin ruin, bool[,] reach, Random rng)
    {
        if (rng.Next(100) >= TrapPercent || WallSpots(zone, reach) is not { Count: > 0 } spots) return;
        var (x, y) = spots[rng.Next(spots.Count)];
        foreach (var wall in zone.ObjectsAt(x, y).Where(o => o.HasTag("Wall")).ToList()) zone.Remove(wall);
        var trap = GameObjectFactory.Create(Trap, rng);
        var part = trap.GetPart<WallTrap>()!;
        // 第 4 階以上一半是噴火機關（自訂），其他照階級放蟲
        if (ruin.Tier >= 4 && rng.Next(2) == 0) part.Flame = true;
        else part.Spawn = ruin.Tier <= 2 ? "GiantCentipede" : "GiantBeetle";
        zone.Add(trap, x, y);
    }

    // 陵墓的棺材：小墓室裡靠牆各一到三具。死者爬起來的陵墓都從裡面推開了；其他的蓋著，
    // 一半有陪葬品（Qud 的石棺沒有陪葬品的機率，借 Cubbies_*Default 的 Chest 0-1）
    public static void AddCoffins(Zone zone, RuinPlan plan, Ruin ruin, bool[,] reach, Random rng)
    {
        foreach (var room in plan.Before.Where(r => r.Count is >= 9 and <= 60))
        {
            var spots = Ruins.Shuffled(room.Where(p => reach[p.x, p.y] && Free(zone, p.x, p.y) && ByWall(zone, p.x, p.y) && !ByDoor(zone, p.x, p.y)), rng);
            foreach (var (x, y) in spots.Take(rng.Next(0, 4)))
            {
                var o = GameObjectFactory.Create(ruin.Fate == RuinFate.Risen ? "OpenCoffin" : Coffin, rng);
                if (o.GetPart<Inventory>() is { } inside && rng.Next(2) == 0)
                    foreach (var item in Populations.Create("Loot", ruin.Tier, rng)) inside.Add(item);
                zone.Add(o, x, y);
            }
        }
    }

    // 以前的人留下的：堡壘是營房與飯桌，高塔是書桌，神殿有祭壇，城鎮每個地窖一張床一張桌子，礦坑是盡頭的歇腳處。
    // 一間一組（Qud 的 Furnishings），多寡自訂
    public static void AddFurniture(Zone zone, RuinPlan plan, Ruin ruin, bool[,] reach, Random rng)
    {
        var rooms = plan.Before.Where(r => r.Count >= 9 && r.Any(p => reach[p.x, p.y])).ToList();
        void Put(List<(int x, int y)> room, string blueprint, int count, bool byWall = true)
        {
            var spots = Ruins.Shuffled(room.Where(p => reach[p.x, p.y] && Free(zone, p.x, p.y) && !ByDoor(zone, p.x, p.y) && (!byWall || ByWall(zone, p.x, p.y))), rng);
            foreach (var (x, y) in spots.Take(count)) zone.Add(GameObjectFactory.Create(blueprint, rng, ruin.Tier), x, y);
        }
        if (ruin.Kind == RuinKind.Mine)
        {
            // 整條坑道是同一間，挑兩三個地方
            for (var i = rng.Next(2, 4); i > 0 && rooms.Count > 0; i--) { Put(rooms[0], "Bed", 1); Put(rooms[0], "Table", 1); }
            return;
        }
        foreach (var room in rooms)
            switch (ruin.Kind)
            {
                case RuinKind.Castle:
                    if (rng.Next(100) < 40) Put(room, "Bed", rng.Next(2, 6));
                    else if (rng.Next(2) == 0) Put(room, "Table", rng.Next(1, 4));
                    break;
                case RuinKind.Tower:
                    Put(room, "Table", rng.Next(0, 3));
                    if (rng.Next(4) == 0) Put(room, "OldBook", 1);
                    if (rng.Next(5) == 0) Put(room, "Bed", 1);
                    break;
                case RuinKind.Temple:
                    if (rng.Next(3) == 0) Put(room, rng.Next(2) == 0 ? "Bed" : "Table", rng.Next(1, 3));
                    break;
                case RuinKind.Town:
                    Put(room, "Table", rng.Next(0, 2));
                    Put(room, "Bed", rng.Next(0, 3));
                    break;
            }
        // 祭壇在內殿的正中間：大廳最右邊接著的那一間（RuinLayouts.Temple），塌掉了就放在最近的空地
        if (ruin.Kind != RuinKind.Temple) return;
        var (ax, ay) = (plan.Bounds.X1 - 5, (plan.Bounds.Y0 + plan.Bounds.Y1) / 2);
        var free = RuinPlan.All.Where(p => reach[p.x, p.y] && Free(zone, p.x, p.y)).ToList();
        if (free.Count == 0) return;
        var (x0, y0) = free.MinBy(p => Math.Abs(p.x - ax) + Math.Abs(p.y - ay));
        zone.Add(GameObjectFactory.Create("Altar", rng), x0, y0);
    }

    // 展示櫃（G10）：走得到、不堵路的空地上，裡面放一件那一階的稀有近戰武器
    public static void AddDisplayCase(Zone zone, Ruin ruin, bool[,] reach, Random rng)
    {
        if (rng.Next(100) >= DisplayCasePercent || Spare(zone, reach, 4) is not { Count: > 0 } spots) return;
        var (x, y) = spots[rng.Next(spots.Count)];
        var display = GameObjectFactory.Create("DisplayCase", rng, ruin.Tier);
        if (Populations.Create("Melee", ruin.Tier, rng, "R").FirstOrDefault() is { } weapon) display.GetPart<Inventory>()!.Add(weapon);
        zone.Add(display, x, y);
    }

    // ---- 哪裡放得下 ----

    private static bool Free(Zone zone, int x, int y) => zone.ObjectsAt(x, y) is { Count: > 0 } here && here.All(o => o.HasTag("Floor") && !o.IsWater && !o.HasPart<Pit>());
    private static bool IsWall(Zone zone, int x, int y) => zone.ObjectsAt(x, y).Any(o => o.HasTag("Wall"));
    private static bool ByWall(Zone zone, int x, int y) => RuinPlan.Sides.Any(s => IsWall(zone, x + s.dx, y + s.dy));
    private static bool ByDoor(Zone zone, int x, int y) => GameState.Neighbors(x, y).Any(n => zone.ObjectsAt(n.x, n.y).Any(o => o.HasPart<Door>() || o.HasTag("Stairs") || o.HasPart<Pit>()));

    // 放了擋路的東西也不會塞住路的空地：旁邊至少 open 格空地，而且連成一段，不在門口
    private static List<(int x, int y)> Spare(Zone zone, bool[,] reach, int open)
    {
        (int dx, int dy)[] ring = { (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1) };
        bool Walk(int x, int y) => Zone.Inside(x, y) && zone.ObjectsAt(x, y).All(o => o.GetPart<Physics>()?.Solid != true && !o.HasPart<Door>());
        return RuinPlan.All.Where(p => reach[p.x, p.y] && p.x is > 1 and < Zone.Width - 2 && p.y is > 1 and < Zone.Height - 2 && Free(zone, p.x, p.y) && !ByDoor(zone, p.x, p.y)).Where(p =>
        {
            var around = ring.Select(d => Walk(p.x + d.dx, p.y + d.dy)).ToArray();
            return around.Count(a => a) >= open && Enumerable.Range(0, 8).Count(i => around[i] && !around[(i + 1) % 8]) <= 1;
        }).ToList();
    }

    // 看得到、走得到旁邊的一面牆：剛好一邊是空地
    private static List<(int x, int y)> WallSpots(Zone zone, bool[,] reach) => RuinPlan.All.Where(p => p.x is > 0 and < Zone.Width - 1 && p.y is > 0 and < Zone.Height - 1
        && zone.ObjectsAt(p.x, p.y).Any(o => o.HasTag("Wall") && !o.HasPart<Monument>() && !o.HasPart<WallTrap>())
        && RuinPlan.Sides.Where(s => !IsWall(zone, p.x + s.dx, p.y + s.dy)).ToList() is [var side] && reach[p.x + side.dx, p.y + side.dy]
        && zone.ObjectsAt(p.x + side.dx, p.y + side.dy).All(o => o.GetPart<Physics>()?.Solid != true) && !ByDoor(zone, p.x, p.y)).ToList();
}
