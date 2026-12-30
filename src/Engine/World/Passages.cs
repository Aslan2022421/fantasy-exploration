namespace FantasyExploration.Engine;

// 世界地圖上的路經過哪些要守的地方：隘口與大河的渡口。要先有路才認得出來。
// 隘口照舊版 v0.1.7 的 passes.js：路兩側都碰得到山、自己不是山。舊版往兩側各看 24 格，比這裡世界地圖的一格小，所以只看緊鄰的那一格
public sealed class Passages
{
    public IReadOnlySet<(int x, int y)> Passes { get; }
    public IReadOnlySet<(int x, int y)> Fords { get; }

    // 一處一處分開：連著的隘口是一處，照路的順序排；同一次過河的渡口是一處。Length 是夾在山之間幾格，渡口算 1
    public IReadOnlyList<(IReadOnlyList<(int x, int y)> Cells, int Length)> Spots { get; }

    // onMap 是世界地圖那一格的路往哪幾邊通出去
    public Passages(Geography land, Func<int, int, Roads.Sides> onMap)
    {
        var (passes, fords) = (new HashSet<(int x, int y)>(), new HashSet<(int x, int y)>());
        foreach (var (x, y) in Geography.Cells.Where(p => land.IsLand(p.x, p.y)))
        {
            // 只通一邊的是路的盡頭，沒有穿過去
            var ways = Roads.Ways.Where(w => onMap(x, y).HasFlag(w.Side)).ToList();
            if (ways.Count < 2) continue;
            if (!land.IsMountain(x, y) && Pairs(ways).Any(p => Squeezed(land, (x, y), p))) passes.Add((x, y));
        }
        var spots = Runs(passes, onMap).Select(r => ((IReadOnlyList<(int x, int y)>)r, r.Count)).ToList();
        // 路有時沿著河走幾格：這一段河上的路至少兩頭上岸才是過河，渡口是上岸的那幾格
        var left = Geography.Cells.Where(p => land.IsRiver(p.x, p.y) && onMap(p.x, p.y) != Roads.Sides.None).ToHashSet();
        while (left.Count > 0)
        {
            var stretch = new List<(int x, int y)> { left.First() };
            left.Remove(stretch[0]);
            for (var i = 0; i < stretch.Count; i++)
                foreach (var n in Along(stretch[i], onMap))
                    if (left.Remove(n)) stretch.Add(n);
            var landings = stretch.SelectMany(p => Along(p, onMap).Where(n => !land.IsRiver(n.x, n.y)).Select(_ => p)).ToList();
            if (landings.Count < 2) continue;
            var big = landings.Where(p => land.IsBigRiver(p.x, p.y)).Distinct().ToList();
            fords.UnionWith(big);
            if (big.Count > 0) spots.Add((big, 1));
        }
        (Passes, Fords, Spots) = (passes, fords, spots);
    }

    // 路連著的隘口併成一處，從其中一頭走到另一頭
    private static IEnumerable<List<(int x, int y)>> Runs(IEnumerable<(int x, int y)> passes, Func<int, int, Roads.Sides> onMap)
    {
        var left = passes.ToHashSet();
        // 頭尾兩格只跟一格相連，從那裡開始
        foreach (var start in passes.OrderBy(p => Along(p, onMap).Count(left.Contains)).ThenBy(p => p).ToList())
        {
            if (!left.Remove(start)) continue;
            var run = new List<(int x, int y)> { start };
            for (var i = 0; i < run.Count; i++)
                foreach (var n in Along(run[i], onMap))
                    if (left.Remove(n)) run.Add(n);
            yield return run;
        }
    }

    // 蓋在世界地圖那一格的聚落守不守得到：隘口或渡口就在那一格，或在緊鄰的八格
    public bool GuardedFrom(int x, int y) => GameState.Neighbors(x, y).Append((x, y)).Any(p => Passes.Contains(p) || Fords.Contains(p));

    private static IEnumerable<(int x, int y)> Along((int x, int y) p, Func<int, int, Roads.Sides> onMap) =>
        Roads.Ways.Where(w => onMap(p.x, p.y).HasFlag(w.Side)).Select(w => (p.x + w.DX, p.y + w.DY));

    // 路從哪一邊進、哪一邊出
    private static IEnumerable<(int dx, int dy)> Pairs(List<(Roads.Sides Side, Roads.Sides Back, int DX, int DY)> ways) =>
        from i in Enumerable.Range(0, ways.Count) from j in Enumerable.Range(i + 1, ways.Count - i - 1)
        select (Math.Sign(ways[j].DX - ways[i].DX), Math.Sign(ways[j].DY - ways[i].DY));

    // 跟路垂直的兩側都是山；轉彎的路看斜角
    private static bool Squeezed(Geography land, (int x, int y) p, (int dx, int dy) way) =>
        IsHigh(land, p.x - way.dy, p.y + way.dx) && IsHigh(land, p.x + way.dy, p.y - way.dx);

    private static bool IsHigh(Geography land, int x, int y) =>
        x >= 0 && y >= 0 && x < ZoneManager.MapWidth && y < ZoneManager.MapHeight && land.IsMountain(x, y);
}
