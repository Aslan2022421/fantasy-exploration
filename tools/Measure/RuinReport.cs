using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 遺跡：八階各一座、名字、年份順序、種類與毀法的分布、離開局村多遠、村民講不講得出來
internal static class RuinReport
{
    public static void Print(ZoneManager zm, bool story)
    {
        var all = zm.Ruins.All.OrderBy(r => r.Tier).ToList();
        var home = zm.Villages[0];
        int Cells(Ruin r, (int x, int y) v) => Math.Max(Math.Abs(r.WX / 3 - v.x / 3), Math.Abs(r.WY / 3 - v.y / 3));
        var wrongTier = all.Count(r => zm.SurfaceTierAt(r.WX, r.WY) != r.Tier);
        var clash = all.Count(r => zm.IsVillage(r.WX, r.WY) || zm.Lairs.At(r.WX, r.WY) != null || zm.Roads.HasRoad(r.WX, r.WY));
        var badYears = all.Count(r => !(r.Kingdom.Founded <= r.Founded && r.Founded < r.Famed && r.Famed < r.Destroyed && r.Destroyed < Calendar.FirstYear && r.Kingdom.Peak <= r.Destroyed));
        Console.WriteLine($"遺跡：{all.Count} 座，階級 {string.Join(" ", all.Select(r => r.Tier))}；古國 {zm.Ruins.Kingdoms.Count} 個、首都 {all.Count(r => r.Capital)} 座");
        Console.WriteLine($"　　地形的階級不對 {wrongTier}、跟村莊據點道路撞在一起 {clash}、名字重複 {all.Count - all.Select(r => r.Name).Distinct().Count()}、年份順序不對 {badYears}；第 1 階離開局村 {Cells(all[0], home)} 格；講得出遺跡的村莊 {zm.Villages.Count(v => all.Any(r => Cells(r, v) <= GameState.RuinGossipCells))}／{zm.Villages.Count}");
        foreach (var r in all)
            Console.WriteLine($"　　{r.Tier} 階 {r.Name}（{r.Id}，{GameObjectFactory.NameOf(zm.TerrainAt(r.WX, r.WY))}，{r.Kingdom.Name}{(r.Capital ? "首都" : "")}）{r.Fate} {r.EnemyName}，往下 {r.Below.Count} 層，{r.RelicName}（{GameObjectFactory.NameOf(r.Relic)}）");
        Walk(zm, show: true);
        if (!story) return;
        foreach (var f in zm.Ruins.Facts) Console.WriteLine($"　　　[{f.Group}] {f.Text}");
    }

    // 一座一座走下去：入口走不走得到四邊、每一層接不接得上、最底層的房間是不是只有一個出口、遺物拿不拿得到、每層幾隻
    public static (int Shut, int Stuck, int NoRelic, int Wide, int NoGuard, int Crowded, int Levels, List<int> Occupants, List<int> Creatures) Walk(ZoneManager zm, bool show = false)
    {
        int shut = 0, stuck = 0, noRelic = 0, wide = 0, noGuard = 0, crowded = 0, levels = 0;
        List<int> occupants = new(), creatures = new();
        foreach (var r in zm.Ruins.All)
        {
            var top = zm.GetZone(r.WX, r.WY, Zone.SurfaceZ);
            var mouth = zm.StairsDownPosition(r.WX, r.WY, Zone.SurfaceZ);
            var reach = ZoneBuilder.Reachable(top, mouth.x, mouth.y);
            if (!Enumerable.Range(0, Zone.Width).Any(x => reach[x, 0]) || !Enumerable.Range(0, Zone.Width).Any(x => reach[x, Zone.Height - 1])
                || !Enumerable.Range(0, Zone.Height).Any(y => reach[0, y]) || !Enumerable.Range(0, Zone.Height).Any(y => reach[Zone.Width - 1, y])) shut++;
            for (var z = Zone.SurfaceZ + 1; z <= r.Bottom; z++)
            {
                levels++;
                var level = zm.GetZone(r.WX, r.WY, z);
                var up = zm.StairsDownPosition(r.WX, r.WY, z - 1);
                var open = ZoneBuilder.Reachable(level, up.x, up.y);
                occupants.Add(level.Creatures.Count(o => o.HasTag(RuinBuilder.Tag)));
                creatures.Add(level.Creatures.Count);
                if (level.Creatures.Count > Ruins.MostCreatures) crowded++;
                if (show) Console.WriteLine($"　　　{level.Location}：{occupants[^1]} 隻{r.EnemyName}、共 {creatures[^1]} 隻，走得到 {open.Cast<bool>().Count(b => b)} 格");
                if (z < r.Bottom)
                {
                    var down = zm.StairsDownPosition(r.WX, r.WY, z);
                    if (!open[down.x, down.y]) { stuck++; Console.WriteLine($"　　走不下去：{level.Id} {r.Name}"); }
                    continue;
                }
                var chest = level.AllObjects().SingleOrDefault(o => o.GetPart<Inventory>()?.Objects.Any(i => i.HasPart<Relic>()) == true);
                if (chest == null || !open[chest.X, chest.Y]) { noRelic++; Console.WriteLine($"　　拿不到遺物：{level.Id} {r.Name}"); continue; }
                if (Exits(level, chest) != 1) { wide++; Console.WriteLine($"　　放遺物的房間有 {Exits(level, chest)} 個出口：{level.Id} {r.Name}"); }
                if (level.Creatures.Count(o => o.HasTag(RuinBuilder.GuardTag) && open[o.X, o.Y]) != 1) noGuard++;
            }
        }
        return (shut, stuck, noRelic, wide, noGuard, crowded, levels, occupants, creatures);
    }

    // 房間裡的東西：不開鎖、不掉坑也走得到下樓的樓梯與鑰匙；坑洞掉得到走得出來的地方；七段史事都看得到
    public static (int Blocked, int NoKey, int BadPit, int Missing, int Locks, int Pits, int Traps, int Coffins, int Chests) Things(ZoneManager zm)
    {
        int blocked = 0, noKey = 0, badPit = 0, missing = 0, locks = 0, pits = 0, traps = 0, coffins = 0, chests = 0;
        foreach (var r in zm.Ruins.All)
        {
            var facts = new HashSet<string>();
            for (var z = Zone.SurfaceZ; z <= r.Bottom; z++)
            {
                var level = zm.GetZone(r.WX, r.WY, z);
                bool Walk(int x, int y) => level.ObjectsAt(x, y).All(o => o.GetPart<Physics>()?.Solid != true && o.GetPart<Door>() is not { Locked: true } && !o.HasPart<Pit>());
                var from = zm.StairsDownPosition(r.WX, r.WY, Math.Max(Zone.SurfaceZ, z - 1));
                var free = RoadReport.Flood(from, p => Around(p).Where(n => Walk(n.x, n.y)));
                foreach (var o in level.AllObjects())
                {
                    if (o.GetPart<Monument>() is { } m && Around((o.X, o.Y)).Any(free.Contains)) facts.Add(m.FactId);
                    if (o.HasPart<WallTrap>()) traps++;
                    if (o.Blueprint is RuinFurnisher.Coffin or "OpenCoffin") coffins++;
                    if (o.Blueprint == "Chest") chests++;
                    if (!o.HasPart<Pit>()) continue;
                    pits++;
                    var below = zm.GetZone(r.WX, r.WY, z + 1);
                    var stairs = zm.StairsDownPosition(r.WX, r.WY, z);
                    if (!RoadReport.Flood(stairs, p => Around(p).Where(n => below.ObjectsAt(n.x, n.y).All(b => b.GetPart<Physics>()?.Solid != true && b.GetPart<Door>() is not { Locked: true }))).Contains((o.X, o.Y))) badPit++;
                }
                if (z == Zone.SurfaceZ) continue;
                if (z < r.Bottom && !free.Contains(zm.StairsDownPosition(r.WX, r.WY, z))) { blocked++; Console.WriteLine($"　　往下的路鎖住了：{level.Id} {r.Name}"); }
                if (!level.AllObjects().Any(o => o.GetPart<Door>() is { Locked: true })) continue;
                locks++;
                if (!level.AllObjects().Any(o => free.Contains((o.X, o.Y)) && (o.HasTag("Key") || o.GetPart<Inventory>()?.Objects.Any(i => i.Tags.GetValueOrDefault("Key") == level.Id) == true))) { noKey++; Console.WriteLine($"　　拿不到鑰匙：{level.Id} {r.Name}"); }
            }
            missing += r.AllFacts.Count(f => !facts.Contains(f.Id));
        }
        return (blocked, noKey, badPit, missing, locks, pits, traps, coffins, chests);
    }

    // 從箱子走得到的房間（不過門）外面有幾扇門
    private static int Exits(Zone zone, GameObject chest)
    {
        bool Door(int x, int y) => zone.ObjectsAt(x, y).Any(o => o.HasPart<Door>());
        bool Solid(int x, int y) => zone.ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true);
        var room = RoadReport.Flood((chest.X, chest.Y), p => Around(p).Where(n => !Solid(n.x, n.y) && !Door(n.x, n.y)));
        return room.Count > 400 ? 99 : room.SelectMany(Around).Distinct().Count(n => Door(n.x, n.y));

    }

    private static IEnumerable<(int x, int y)> Around((int x, int y) p) => from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 }
        where (dx, dy) != (0, 0) && Zone.Inside(p.x + dx, p.y + dy) select (p.x + dx, p.y + dy);

    public static void PrintWalks(int worlds)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var both = Enumerable.Range(0, worlds).AsParallel().Select(s => new ZoneManager(s)).Select(zm => (Walk: Walk(zm), Things: Things(zm))).ToList();
        var (all, things) = (both.Select(b => b.Walk).ToList(), both.Select(b => b.Things).ToList());
        string Spread(IEnumerable<int> n) => n.Order().ToList() is var l ? $"最少 {l[0]}、一半 {l[l.Count / 2]}、平均 {l.Average():0.0}、最多 {l[^1]}" : "";
        Console.WriteLine($"{worlds} 個世界 {worlds * 8} 座 {all.Sum(w => w.Levels)} 層：入口走不到四邊 {all.Sum(w => w.Shut)}、走不下去 {all.Sum(w => w.Stuck)}、拿不到遺物 {all.Sum(w => w.NoRelic)}、放遺物的房間不只一個出口 {all.Sum(w => w.Wide)}、沒有守衛 {all.Sum(w => w.NoGuard)}、太擠 {all.Sum(w => w.Crowded)}");
        Console.WriteLine($"　　一層的主人：{Spread(all.SelectMany(w => w.Occupants))}；一層全部的怪：{Spread(all.SelectMany(w => w.Creatures))}（{watch.Elapsed.TotalSeconds:0} 秒）");
        Console.WriteLine($"　　往下的路鎖住了 {things.Sum(t => t.Blocked)}、拿不到鑰匙 {things.Sum(t => t.NoKey)}、坑洞底下走不出來 {things.Sum(t => t.BadPit)}、看不到的史事 {things.Sum(t => t.Missing)}；上鎖的層 {things.Sum(t => t.Locks)}、坑洞 {things.Sum(t => t.Pits)}、機關 {things.Sum(t => t.Traps)}、棺材 {things.Sum(t => t.Coffins)}、一般箱子 {things.Sum(t => t.Chests)}");
    }

    // 很多個世界合起來的分布，以及上面那幾項有沒有哪個世界出錯
    public static void PrintMany(int worlds)
    {
        var all = Enumerable.Range(0, worlds).AsParallel().Select(s => new ZoneManager(s).Ruins).SelectMany(r => r.All).ToList();
        string Tally<T>(Func<Ruin, T> of) where T : notnull => string.Join("、", all.GroupBy(of).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {100.0 * g.Count() / all.Count:0}%"));
        Console.WriteLine($"{worlds} 個世界 {all.Count} 座：{Tally(r => r.Kind)}；{Tally(r => r.Fate)}");
        Console.WriteLine($"　　佔著的：{Tally(r => r.EnemyName)}");
    }
}
