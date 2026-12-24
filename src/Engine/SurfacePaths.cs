namespace FantasyExploration.Engine;

// 讓地表一區走得通：四邊都走得到，沒有走不到的空地，人才不會困在裡面
public static class SurfacePaths
{
    // 走不到的空地至少幾格才開一條路過去，更小的填掉。自訂
    private const int WorthOpening = 20;

    // 樓梯那一格清空，並開一條直路通到最近的上下邊；大片走不到的空地、有路經過的開路接起來，四邊各至少有一格走得到，剩下的小空洞填起來
    public static void OpenUp(string?[,] solid, (int x, int y)? stairs, bool[,]? road = null)
    {
        if (stairs is { } s)
            for (var y = s.y; Zone.Inside(s.x, y); y += s.y < Zone.Height / 2 ? -1 : 1) solid[s.x, y] = null;
        var areas = Areas(solid);
        if (areas.Count == 0) return;
        var main = areas[0];
        foreach (var area in areas.Skip(1).Where(a => a.Count >= WorthOpening || a.Any(p => p == stairs || road?[p.x, p.y] == true))) main.AddRange(Join(solid, area, main).Concat(area));
        foreach (var edge in new Func<(int x, int y), (int x, int y)>[] { p => (0, p.y), p => (Zone.Width - 1, p.y), p => (p.x, 0), p => (p.x, Zone.Height - 1) })
        {
            var from = main.MinBy(p => Steps(p, edge(p)));
            if (from != edge(from)) main.AddRange(Join(solid, new() { from }, new() { edge(from) }));
        }
        var open = main.ToHashSet();
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                if (solid[x, y] == null && !open.Contains((x, y))) solid[x, y] = GameState.Neighbors(x, y).Select(n => solid[n.x, n.y]).FirstOrDefault(t => t != null);
    }

    private static int Steps((int x, int y) a, (int x, int y) b) => Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y));

    // 兩片空地最近的兩格之間開一條直路，回傳路上的格子
    private static List<(int x, int y)> Join(string?[,] solid, List<(int x, int y)> a, List<(int x, int y)> b)
    {
        var (from, to) = a.Select(p => (From: p, To: b.MinBy(q => Steps(p, q)))).MinBy(p => Steps(p.From, p.To));
        var path = new List<(int x, int y)>();
        for (var at = from; ; at = (at.x + Math.Sign(to.x - at.x), at.y + Math.Sign(to.y - at.y)))
        {
            solid[at.x, at.y] = null;
            path.Add(at);
            if (at == to) return path;
        }
    }

    // 互相走得到的格子算一片，大的在前面
    private static List<List<(int x, int y)>> Areas(string?[,] solid)
    {
        var seen = new bool[Zone.Width, Zone.Height];
        var areas = new List<List<(int x, int y)>>();
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                if (solid[x, y] != null || seen[x, y]) continue;
                var area = new List<(int x, int y)> { (x, y) };
                seen[x, y] = true;
                for (var i = 0; i < area.Count; i++)
                    foreach (var n in GameState.Neighbors(area[i].x, area[i].y))
                    {
                        if (solid[n.x, n.y] != null || seen[n.x, n.y]) continue;
                        seen[n.x, n.y] = true;
                        area.Add(n);
                    }
                areas.Add(area);
            }
        return areas.OrderByDescending(a => a.Count).ToList();
    }
}
