using FantasyExploration.Engine;

namespace FantasyExploration.Tools;

// 據點：幾個、在哪些地形、主人與勢力、洞口走不走得到、能不能一路走到最底層的寶箱
internal static class LairReport
{
    public static void Print(ZoneManager zm)
    {
        var all = zm.Lairs.All.ToList();
        string Tally(IEnumerable<string> names) => string.Join("、", names.GroupBy(n => n).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"));
        Console.WriteLine($"據點：{all.Count} 處；往下 {Tally(all.Select(l => $"{l.Below.Count} 層"))}");
        Console.WriteLine($"　　地形：{Tally(all.Select(l => GameObjectFactory.NameOf(zm.TerrainAt(l.WX, l.WY))))}");
        Console.WriteLine($"　　主人：{Tally(all.Select(l => GameObjectFactory.NameOf(l.Owner)))}");
        Console.WriteLine($"　　勢力：{Tally(all.Select(l => l.Solitary ? "獨居" : l.Strength))}");
        var starts = zm.Roads.Ends.Concat(zm.RiverSources).ToList();
        Console.WriteLine($"　　路與河的起點 {starts.Count} 處，有據點 {starts.Count(p => zm.Lairs.At(p.x, p.y) != null)}；在村莊的區裡 {all.Count(l => zm.IsVillage(l.WX, l.WY))}");
        var home = zm.Villages[0];
        Console.WriteLine($"　　離開局村最近 {all.Min(l => Math.Max(Math.Abs(l.WX - home.x), Math.Abs(l.WY - home.y)))} 區；附近講得出據點的村莊 {zm.Villages.Count(v => all.Any(l => Math.Max(Math.Abs(l.WX - v.x), Math.Abs(l.WY - v.y)) <= 4))}／{zm.Villages.Count}");

        int shut = 0, stuck = 0, noChest = 0, noOwner = 0, wetMouth = 0, outside = 0, placed = 0, planned = 0;
        foreach (var lair in all)
        {
            var zone = zm.GetZone(lair.WX, lair.WY, Zone.SurfaceZ);
            var mouth = zone.AllObjects().Single(o => o.HasPart<LairMouth>());
            var reach = ZoneBuilder.Reachable(zone, mouth.X, mouth.Y);
            bool Edge(Func<int, bool> open, int length) => Enumerable.Range(0, length).Any(open);
            if (!Edge(x => reach[x, 0], Zone.Width) || !Edge(x => reach[x, Zone.Height - 1], Zone.Width) || !Edge(y => reach[0, y], Zone.Height) || !Edge(y => reach[Zone.Width - 1, y], Zone.Height)) shut++;
            if (zone.ObjectsAt(mouth.X, mouth.Y).Any(o => o.IsWater)) wetMouth++;
            if (Members(zone, lair).Count() != lair.Outside) outside++;
            placed += Members(zone, lair).Count();
            planned += lair.Total;
            var at = (x: mouth.X, y: mouth.Y);
            for (var z = Zone.SurfaceZ + 1; z <= lair.Bottom; z++)
            {
                var level = zm.GetZone(lair.WX, lair.WY, z);
                placed += Members(level, lair).Count();
                var open = ZoneBuilder.Reachable(level, at.x, at.y);
                if (z == lair.Bottom)
                {
                    // 箱子不擋路，走得到那一格就開得到
                    var chests = level.AllObjects().Where(o => o.HasTag("Chest")).ToList();
                    if (chests.Count != 1 || !open[chests[0].X, chests[0].Y]) noChest++;
                    if (level.Creatures.Count(o => o.HasTag(LairBuilder.OwnerTag) && open[o.X, o.Y]) != 1) noOwner++;
                    break;
                }
                var down = level.AllObjects().FirstOrDefault(o => o.HasPart<StairsDown>());
                if (down == null || !open[down.X, down.Y])
                {
                    stuck++;
                    Console.WriteLine($"　　走不下去：{level.Id} {lair.Owner}，從 {at} 到 {(down == null ? "沒有樓梯" : $"({down.X}, {down.Y})")}，走得到 {open.Cast<bool>().Count(b => b)} 格");
                    break;
                }
                at = (down.X, down.Y);
            }
        }
        Console.WriteLine($"　　洞口走不到四邊 {shut}、在水裡 {wetMouth}；走不到最底層 {stuck}、最底層沒有寶箱 {noChest}、沒有主人 {noOwner}；外面那一群少了 {outside} 處；全部放下 {placed}／{planned} 隻");
    }

    private static IEnumerable<GameObject> Members(Zone zone, Lair lair) => zone.Creatures.Where(o => o.Tags.GetValueOrDefault(LairBuilder.Tag) == lair.Id);

    // 總隻數的分布：勢力分五段的範圍照這裡定
    public static void PrintTotals()
    {
        var totals = Enumerable.Range(0, 60).AsParallel().SelectMany(s => new ZoneManager(s).Lairs.All.Where(l => !l.Solitary).Select(l => l.Total).ToList()).Order().ToList();
        int At(double part) => totals[(int)(part * (totals.Count - 1))];
        Console.WriteLine($"總隻數（60 個世界 {totals.Count} 處）：最少 {totals[0]}、1% {At(0.01)}、25% {At(0.25)}、一半 {At(0.5)}、75% {At(0.75)}、99% {At(0.99)}、最多 {totals[^1]}");
    }
}
