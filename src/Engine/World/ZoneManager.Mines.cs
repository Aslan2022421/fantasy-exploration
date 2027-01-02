namespace FantasyExploration.Engine;

// 哪一區有哪種礦岩。還沒生成的區用同一個種子試生成一次、看完就丟：真的走進去時會一模一樣，也不算去過。
// 靠採礦維生的聚落，郊外至少有一小叢主礦：照抽到的數字由小到大一區一區試，第一個放得下的那一區一定有
public sealed partial class ZoneManager
{
    private readonly Dictionary<(int x, int y), (int x, int y)?> mineSites = new();
    private readonly Dictionary<(int x, int y), bool> mineTrials = new();
    private readonly Dictionary<(int x, int y, int z), HashSet<string>> oreTrials = new();

    // 正在試哪一區放不放得下主礦
    private (int x, int y)? trying;

    // 聚落的郊外：那 3×3 區裡沒有建築的
    public static List<(int x, int y)> OutskirtsOf(Settlement s) => (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
        let p = (x: s.Home.x + dx, y: s.Home.y + dy) where !s.Zones.Contains(p) select p).ToList();

    // 這一區是不是採礦村說好有主礦的那一區。9 區都有建築的沒有郊外，就沒有
    public bool PromisesMine(int wx, int wy)
    {
        if (trying is { } now) return now == (wx, wy);
        if (SettlementAt(wx, wy) is not { } s || s.Zones.Contains((wx, wy)) || VillageTrades.LivelihoodOf(this, s.Home.x, s.Home.y) != VillageTrades.Mining) return false;
        if (!mineSites.TryGetValue(s.Home, out var site))
        {
            site = FirstFit(OutskirtsOf(s).OrderBy(p => OreBuilder.Roll(this, p.x, p.y)).ThenBy(p => p), FitsMine);
            mineSites[s.Home] = site;
        }
        return site == (wx, wy);
    }

    public static (int x, int y)? FirstFit(IEnumerable<(int x, int y)> order, Func<(int x, int y), bool> fits) => order.Where(fits).Cast<(int x, int y)?>().FirstOrDefault();

    private static HashSet<string> OresIn(Zone zone) => zone.AllObjects().Select(o => o.GetPart<OreRock>()?.Ore).OfType<string>().ToHashSet();

    // 地區價只看種子抽到的礦種，不讀玩家挖過的區。
    private readonly Dictionary<(int, int), HashSet<string>> originalOres = new();

    public bool OriginalOre(int wx, int wy, string ore)
    {
        if (!originalOres.TryGetValue((wx, wy), out var kinds))
        {
            kinds = new();
            for (int x = wx - 1; x <= wx + 1; x++)
                for (int y = wy - 1; y <= wy + 1; y++)
                {
                    if (HomeOf(x, y) == null && MarketHome(x, y) == null && OreBuilder.SurfaceKind(this, x, y) is { } surface)
                        kinds.Add(surface);
                    const int z = Zone.SurfaceZ + 1;
                    if (HasStairsDown(x, y, Zone.SurfaceZ) && RuinLevel(x, y, z) == null && OreBuilder.KindBelow(this, x, y, z) is { } below)
                        kinds.Add(below);
                }
            originalOres[(wx, wy)] = kinds;
        }
        return kinds.Contains(ore);
    }

    // 那一區的地表現在有沒有那種礦岩；還沒生成的是走進去時會不會有
    public bool HoldsOre(int wx, int wy, string ore)
    {
        if (zones.TryGetValue(MakeId(wx, wy, Zone.SurfaceZ), out var zone)) return OresIn(zone).Contains(ore);
        // 先看抽到哪一種，抽到了才試生成
        return HomeOf(wx, wy) == null && MarketHome(wx, wy) == null && OreBuilder.SurfaceKind(this, wx, wy) == ore
            && Trial(wx, wy, Zone.SurfaceZ).Contains(ore);
    }

    // 採礦村郊外的地表，主礦都挖光了。不是採礦村、9 區都有建築而沒有郊外的不算
    public bool MinedOut(Settlement s) => VillageTrades.LivelihoodOf(this, s.Home.x, s.Home.y) == VillageTrades.Mining && OutskirtsOf(s) is { Count: > 0 } around
        && !around.Any(p => HoldsOre(p.x, p.y, OreBuilder.MainOre(TerrainAt(p.x, p.y))));

    // 從那一區的地表下得去的第一層地底，現在有沒有那種礦岩
    public bool HoldsOreBelow(int wx, int wy, string ore)
    {
        const int z = Zone.SurfaceZ + 1;
        if (!HasStairsDown(wx, wy, Zone.SurfaceZ) || RuinLevel(wx, wy, z) != null) return false;
        if (zones.TryGetValue(MakeId(wx, wy, z), out var zone)) return OresIn(zone).Contains(ore);
        return OreBuilder.KindBelow(this, wx, wy, z) == ore && Trial(wx, wy, z).Contains(ore);
    }

    private HashSet<string> Trial(int wx, int wy, int z)
    {
        if (oreTrials.TryGetValue((wx, wy, z), out var known)) return known;
        var rng = new Random(ZoneSeed(wx, wy, z, 0));
        return oreTrials[(wx, wy, z)] = OresIn(z == Zone.SurfaceZ ? ZoneBuilder.Surface(this, wx, wy, rng) : ZoneBuilder.Cave(this, wx, wy, z, rng));
    }

    // 說好要放主礦的話放不放得下
    private bool FitsMine((int x, int y) p)
    {
        if (mineTrials.TryGetValue(p, out var known)) return known;
        trying = p;
        try { return mineTrials[p] = OresIn(ZoneBuilder.Surface(this, p.x, p.y, new Random(ZoneSeed(p.x, p.y, Zone.SurfaceZ, 0)))).Count > 0; }
        finally { trying = null; }
    }
}
