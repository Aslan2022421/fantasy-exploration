namespace FantasyExploration.Engine;

// 靠採礦維生的聚落，郊外至少有一處礦坑：照抽到的數字由小到大一區一區試，第一個放得下的那一區一定有。
// 放不放得下要把那一區生成出來才知道，所以先試生成一次、看完就丟，真的走進去時生成的會一模一樣
public sealed partial class ZoneManager
{
    private readonly Dictionary<(int x, int y), (int x, int y)?> mineSites = new();
    private readonly Dictionary<(int x, int y), bool> mineTrials = new();

    // 正在試哪一區
    private (int x, int y)? trying;

    // 聚落的郊外：那 3×3 區裡沒有建築的
    public static List<(int x, int y)> OutskirtsOf(Settlement s) => (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
        let p = (x: s.Home.x + dx, y: s.Home.y + dy) where !s.Zones.Contains(p) select p).ToList();

    // 這一區是不是採礦村說好有礦坑的那一區。9 區都有建築的沒有郊外，就沒有
    public bool PromisesMine(int wx, int wy)
    {
        if (trying is { } now) return now == (wx, wy);
        if (SettlementAt(wx, wy) is not { } s || s.Zones.Contains((wx, wy)) || VillageTrades.LivelihoodOf(this, s.Home.x, s.Home.y) != "採礦") return false;
        if (!mineSites.TryGetValue(s.Home, out var site))
        {
            site = FirstFit(OutskirtsOf(s).OrderBy(p => MineBuilder.Roll(this, p.x, p.y)).ThenBy(p => p), FitsMine);
            mineSites[s.Home] = site;
        }
        return site == (wx, wy);
    }

    public static (int x, int y)? FirstFit(IEnumerable<(int x, int y)> order, Func<(int x, int y), bool> fits) => order.Where(fits).Cast<(int x, int y)?>().FirstOrDefault();

    // 那一區現在有沒有礦坑；還沒生成的是走進去時會不會有
    public bool HoldsMine(int wx, int wy) => zones.TryGetValue(MakeId(wx, wy, Zone.SurfaceZ), out var zone) ? HasMine(zone)
        : HomeOf(wx, wy) == null && MineBuilder.Expected(this, wx, wy) && FitsMine((wx, wy));

    private static bool HasMine(Zone zone) => zone.AllObjects().Any(o => o.HasPart<Mine>());

    // 要放的話放不放得下
    private bool FitsMine((int x, int y) p)
    {
        if (mineTrials.TryGetValue(p, out var known)) return known;
        trying = p;
        try { return mineTrials[p] = HasMine(ZoneBuilder.Surface(this, p.x, p.y, new Random(ZoneSeed(p.x, p.y, Zone.SurfaceZ, 0)))); }
        finally { trying = null; }
    }
}
