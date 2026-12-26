using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 聚落的大小：只看生成出來的樣子（有房子、有帳篷的區），不問引擎打算怎麼排。
// 大中小各幾個、大的在哪幾國、有建築的區有沒有邊靠邊相連、市集幾區、郊外有沒有據點與遺跡、洞口在不在郊外、從中心走不走得到每個人每扇門與每一區
internal static class SettlementReport
{
    private const int Side = ZoneManager.ZonesPerCell, W = Side * Zone.Width, H = Side * Zone.Height;

    private sealed record Row(int Seed, (int x, int y) At, bool First, int Nation, int Houses, int Markets, bool Joined, bool Square, int Places, bool CaveOutside,
        int Lost, int CutOff, int Elders, int Chests, int Strangers, string Name)
    {
        public int Built => Houses + Markets;
    }

    public static void Print(int seed, int worlds)
    {
        var rows = Enumerable.Range(seed, worlds).AsParallel().AsOrdered().SelectMany(s =>
        {
            var zm = new ZoneManager(s);
            return zm.Villages.Select((v, i) => Look(zm, s, v, i == 0)).ToList();
        }).ToList();
        string Tally<T>(IEnumerable<T> all) => string.Join("、", all.GroupBy(n => n).OrderBy(g => g.Key).Select(g => $"{g.Key}×{g.Count()}"));
        var byWorld = rows.GroupBy(r => r.Seed).ToList();
        Console.WriteLine($"聚落大小：{worlds} 個世界 {rows.Count} 座，每個世界 {byWorld.Min(g => g.Count())}～{byWorld.Max(g => g.Count())} 座");
        Console.WriteLine($"　有建築的區（房子＋市集，×幾座）：{Tally(rows.Select(r => $"{r.Houses}＋{r.Markets}"))}");
        foreach (var (name, zones) in new[] { ("小", 1), ("中", 2), ("大", 4) })
            Console.WriteLine($"　{name}（{zones} 區）：每個世界幾個（×幾個世界）{Tally(byWorld.Select(g => g.Count(r => r.Built == zones)))}");
        Console.WriteLine($"　中的占總數 {100.0 * rows.Count(r => r.Built == 2) / rows.Count:0.0}%");
        void Bad(string what, Func<Row, bool> of) =>
            Console.WriteLine($"　{what} {rows.Count(of)}{string.Concat(rows.Where(of).Take(5).Select(r => $"（種子 {r.Seed} 的 {r.At.x},{r.At.y}）"))}");
        Console.WriteLine($"　同一國有兩個大的：{byWorld.Count(g => g.Where(r => r.Built == 4).GroupBy(r => r.Nation).Any(n => n.Count() > 1))} 個世界");
        Bad("開局村不是小的", r => r.First && r.Built != 1);
        Bad("市集不是「小的沒有、其他一區」", r => r.Markets != (r.Built == 1 ? 0 : 1));
        Bad("有建築的區沒有邊靠邊相連", r => !r.Joined);
        Bad("大的不是正方形", r => r.Built == 4 && !r.Square);
        Bad("同一格裡有據點或遺跡", r => r.Places > 0);
        Bad("洞口不在自己的郊外", r => !r.CaveOutside);
        Bad("村長或村長的箱子不是剛好一個", r => r.Elders != 1 || r.Chests != 1);
        Bad("有人不是這個聚落的派系", r => r.Strangers > 0);
        Bad("有走不到的人或門", r => r.Lost > 0);
        Bad("有從中心走不到的區", r => r.CutOff > 0);
        Console.WriteLine($"　走不到的人與門 {rows.Sum(r => r.Lost)} 個、走不到的區 {rows.Sum(r => r.CutOff)} 個；郊外叫什麼：{Tally(rows.Select(r => r.Name))}");
    }

    // 看木地板：古城的岩石跟村莊的牆是同一種
    private static bool HasHouses(Zone z) => z.AllObjects().Any(o => o.Blueprint == "WoodFloor");
    private static bool HasTents(Zone z) => z.AllObjects().Any(o => o.Blueprint == MarketBuilder.Canvas);

    private static Row Look(ZoneManager zm, int seed, (int x, int y) v, bool first)
    {
        var spots = (from x in Enumerable.Range(0, Side) from y in Enumerable.Range(0, Side) select (x, y)).ToList();
        var zones = new Zone[Side, Side];
        foreach (var (x, y) in spots) zones[x, y] = zm.GetZone(v.x - 1 + x, v.y - 1 + y, Zone.SurfaceZ);
        var houses = spots.Where(p => HasHouses(zones[p.x, p.y])).ToHashSet();
        var tents = spots.Where(p => HasTents(zones[p.x, p.y])).ToHashSet();
        var built = houses.Concat(tents).ToHashSet();
        var joined = RoadReport.Flood((1, 1), p => Roads.Ways.Select(w => (p.x + w.DX, p.y + w.DY)).Where(built.Contains)).Count == built.Count;
        var square = built.Max(p => p.x) - built.Min(p => p.x) == 1 && built.Max(p => p.y) - built.Min(p => p.y) == 1;

        // 九區拼成一張，八個方向走；門推得開
        IReadOnlyList<GameObject> Here(int x, int y) => zones[x / Zone.Width, y / Zone.Height].ObjectsAt(x % Zone.Width, y % Zone.Height);
        // 還沒走到、走得過去的格子；外面多一圈當邊界
        var left = new bool[W + 2, H + 2];
        for (var x = 0; x < W; x++)
            for (var y = 0; y < H; y++) left[x + 1, y + 1] = Here(x, y).All(o => o.IsCreature || o.HasPart<Door>() || o.GetPart<Physics>()?.Solid != true);
        var start = (from x in Enumerable.Range(Zone.Width, Zone.Width) from y in Enumerable.Range(Zone.Height, Zone.Height)
            orderby Math.Max(Math.Abs(x - W / 2), Math.Abs(y - H / 2)) select (x, y)).First(p => left[p.x + 1, p.y + 1] && Here(p.x, p.y).All(o => o.Blueprint != "WoodFloor"));
        var reach = new HashSet<(int x, int y)> { start };
        var queue = new Queue<(int x, int y)>(reach);
        left[start.x + 1, start.y + 1] = false;
        while (queue.TryDequeue(out var at))
            for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                {
                    if (!left[at.x + dx + 1, at.y + dy + 1]) continue;
                    left[at.x + dx + 1, at.y + dy + 1] = false;
                    reach.Add((at.x + dx, at.y + dy));
                    queue.Enqueue((at.x + dx, at.y + dy));
                }
        var things = built.SelectMany(p => zones[p.x, p.y].AllObjects().Select(o => (o, at: (p.x * Zone.Width + o.X, p.y * Zone.Height + o.Y)))).ToList();
        var folk = things.Where(t => t.o.HasPart<Talker>()).ToList();
        var lost = folk.Concat(things.Where(t => t.o.HasPart<Door>())).Count(t => !reach.Contains(t.at));
        var entered = reach.Select(p => (p.x / Zone.Width, p.y / Zone.Height)).ToHashSet();
        var outside = zm.VillageCave(v.x, v.y) is { } c && (c.x / Side, c.y / Side) == (v.x / Side, v.y / Side) && !built.Contains((c.x - v.x + 1, c.y - v.y + 1));
        var faction = Factions.OfVillage(v.x, v.y);
        var land = GameObjectFactory.NameOf(zm.TerrainAt(v.x, v.y));
        var name = spots.Where(p => !built.Contains(p)).Select(p => zones[p.x, p.y].Name).GroupBy(n => n == land ? "地形的名字" : n.Replace(land, "地形")).MaxBy(g => g.Count())!.Key;
        return new Row(seed, v, first, zm.NationAt(v.x, v.y).Id, houses.Count, tents.Count, joined, square,
            spots.Count(p => zm.Lairs.At(v.x - 1 + p.x, v.y - 1 + p.y) != null || zm.Ruins.At(v.x - 1 + p.x, v.y - 1 + p.y) != null), outside,
            lost, Side * Side - entered.Count, folk.Count(t => t.o.GetPart<Talker>()!.QuestGiver), things.Count(t => t.o.Blueprint == "Chest"),
            folk.Count(t => t.o.GetPart<Brain>()!.Faction != faction), name);
    }

    // 用字畫出大中小各一座的九區；人寫 @，路寫 ,
    public static void Draw(int seed)
    {
        var zm = new ZoneManager(seed);
        var all = zm.Villages.Select(v => (At: v, Row: Look(zm, seed, v, false))).ToList();
        foreach (var size in new[] { 1, 2, 4 })
        {
            if (all.Where(a => a.Row.Built == size).ToList() is not [var pick, ..]) continue;
            Console.WriteLine($"--- 種子 {seed} 的 {pick.At}：{size} 區");
            for (var y = 0; y < H; y++)
            {
                if (y % Zone.Height == 0) Console.WriteLine(new string('-', W + Side - 1));
                Console.WriteLine(string.Join("|", Enumerable.Range(0, Side).Select(i => Line(zm.GetZone(pick.At.x - 1 + i, pick.At.y - 1 + y / Zone.Height, Zone.SurfaceZ), y % Zone.Height))));
            }
        }
    }

    private static string Line(Zone zone, int y) => string.Concat(Enumerable.Range(0, Zone.Width).Select(x =>
    {
        var here = zone.ObjectsAt(x, y);
        return here.Any(o => o.HasPart<Talker>()) ? "@" : here.All(o => o.HasTag("Floor")) ? ZoneBuilder.IsRoad(zone, x, y) ? "," : " " : here[^1].GetPart<Render>()!.RenderString;
    }));
}
