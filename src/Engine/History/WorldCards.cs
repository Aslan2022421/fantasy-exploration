using System.Xml.Linq;

namespace FantasyExploration.Engine;

// 空格的一個選項（data/world/Card.xml）。Needs 是那個地方要真的有什麼才抽得到
public sealed record CardOption(string Slot, string Id, string Text, int Mood, IReadOnlySet<string> Themes, IReadOnlySet<string> Never,
    IReadOnlySet<string> Hopes, IReadOnlySet<string> Buts, IReadOnlyList<string> Foes, IReadOnlySet<string> Needs);

// 一個國家抽到的：國內找得到什麼、危險、日常、希望什麼、眼前的麻煩、麻煩的原因。
// Foe 是跟原因有關的怪物（藍圖名，沒有是空的）；Village 是麻煩落在哪個村莊；Site 是那群怪物佔著哪一區；Neighbor 是接壤最長的鄰國
public sealed record NationCard(Nation Nation, CardOption Found, CardOption Danger, CardOption Life, CardOption Hope, CardOption But, CardOption Cause,
    string Foe, Nation? Neighbor, (int x, int y)? Village, (int x, int y)? Site);

// 一個村莊抽到的：在什麼樣的地方、是什麼樣的村子
public sealed record VillageCard(NationCard Nation, (int x, int y) At, CardOption Where, CardOption Place);

// 開新的一局時用亂數填好的空格，據點、村莊、歷史、書都照它設置（空格的分法參考《奇幻探索物語 Quest》「構築一個世界」）。
// 由世界種子決定，不用存檔。前面填了什麼會影響後面：有關的比較容易一起出現，氣氛差太多的不會放在一起。
// 國家的先抽好，據點才照著放；村莊的要看附近有沒有據點，用到才抽
public sealed class WorldCards
{
    // 每有一個相同的主題，機會乘幾倍；同一個地方的描述，氣氛最多差多少（Mood 是 -2 太平～2 可怕）
    private const int ThemeWeight = 3, MostMoodGap = 2;

    // 用自己的亂數
    public const int NationSalt = 37, VillageSalt = 38;

    // 麻煩離村莊最遠幾區：村民講得到的那麼遠（GameState.NearbyLair）
    public const int SiteZones = ZoneManager.ZonesPerCell + 1;

    private static List<CardOption> options = new();
    public static IReadOnlyList<CardOption> Options => options;

    public static void LoadDirectory(string dir) => options = Directory.GetFiles(dir, "*.xml").Order().SelectMany(f => XDocument.Load(f).Root!.Elements()).Select(e =>
    {
        string[] Words(string name) => ((string?)e.Attribute(name) ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return new CardOption(e.Name.LocalName, (string)e.Attribute("Id")!, e.Value.Trim(), (int?)e.Attribute("Mood") ?? 0, Words("Themes").ToHashSet(), Words("Never").ToHashSet(),
            Words("Hopes").ToHashSet(), Words("Buts").ToHashSet(), Words("Foes"), Words("Needs").ToHashSet());
    }).ToList();

    private readonly ZoneManager zm;
    private readonly Dictionary<(int x, int y), VillageCard> villages = new();

    // 照國家的編號
    public IReadOnlyList<NationCard> Nations { get; }

    public NationCard At(int wx, int wy) => Nations[zm.NationAt(wx, wy).Id];

    public WorldCards(ZoneManager zm)
    {
        this.zm = zm;
        Nations = zm.Nations.All.Select(FillNation).ToList();
    }

    // ---- 國家 ----

    private NationCard FillNation(Nation nation)
    {
        var rng = new Random(zm.ZoneSeed(nation.Id, 0, 0, NationSalt));
        var neighbor = zm.Nations.NeighborOf(nation);
        // 麻煩落在離首都最近的村莊；開局村所在的國家落在開局村
        var mine = zm.Villages.Where(v => zm.NationAt(v.x, v.y) == nation).ToList();
        (int x, int y)? village = mine.Count == 0 ? null : mine.Contains(zm.Villages[0]) ? zm.Villages[0] : mine.MinBy(v => Away(Cell(v), nation.Capital));
        var lands = zm.Nations.LandsOf(nation).ToHashSet();
        bool Has(string need) => need switch
        {
            "village" => village != null,
            "neighbor" => neighbor != null,
            "road" => village is { } v && OnRoad(v),
            "mine" => lands.Any(l => Terrains.Tag(l, "Mine").Length > 0),
            "oldcity" => lands.Concat(neighbor == null ? Array.Empty<string>() : zm.Nations.LandsOf(neighbor)).Any(IsOldCity),
            _ => throw new InvalidOperationException($"國家不認得的條件 {need}"),
        };
        var picked = new List<CardOption>();
        var (found, danger, life) = (Next("found", Has, picked, rng), Next("danger", Has, picked, rng), Next("life", Has, picked, rng));
        // 希望、麻煩、原因要兜得起來，三個一起挑；先挑麻煩再挑原因，配法多的才不會老是中
        var knots = (from but in Of("but") where but.Needs.All(Has) && picked.All(p => Fits(p, but))
            from cause in Of("cause") where cause.Buts.Contains(but.Id) && cause.Needs.All(Has) && (cause.Foes.Count == 0 || village != null)
            from wish in Of("hope") where but.Hopes.Contains(wish.Id) && (cause.Hopes.Count == 0 || cause.Hopes.Contains(wish.Id)) && (cause.Foes.Count > 0 || !wish.Text.Contains("{foe}"))
            select (wish, but, cause)).ToList();
        var trouble = Draw(knots.Select(k => k.but).Distinct().ToList(), picked, rng);
        var why = Draw(knots.Where(k => k.but == trouble).Select(k => k.cause).Distinct().ToList(), picked, rng);
        var hope = Draw(knots.Where(k => k.but == trouble && k.cause == why).Select(k => k.wish).ToList(), picked, rng);
        var foe = why.Foes.Count == 0 ? "" : why.Foes[rng.Next(why.Foes.Count)];
        return new NationCard(nation, found, danger, life, hope, trouble, why, foe, neighbor, village, foe == "" ? null : PickSite(village!.Value, why.Id == "fort", rng));
    }

    // 怪物佔的那一區：離村莊不遠、不在任何聚落那一格世界地圖、不在水上；near 是要挨著路。四周全是水的村莊沒有
    private (int x, int y)? PickSite((int x, int y) v, bool near, Random rng)
    {
        var around = (from dx in Enumerable.Range(-SiteZones, 2 * SiteZones + 1) from dy in Enumerable.Range(-SiteZones, 2 * SiteZones + 1) select (x: v.x + dx, y: v.y + dy))
            .Where(p => ZoneManager.Exists(p.x, p.y, Zone.SurfaceZ) && (zm.OldLairSpots ? !zm.IsVillage(p.x, p.y) && Cell(p) != Cell(v) : zm.SettlementAt(p.x, p.y) == null) && zm.CanReach(p.x, p.y) && !TerrainFeatures.IsWater(zm.TerrainAt(p.x, p.y))).ToList();
        if (near && around.Where(OnRoad).ToList() is { Count: > 0 } beside) around = beside;
        return around.Count == 0 ? null : around[rng.Next(around.Count)];
    }

    // ---- 村莊 ----

    // 那一區村莊抽到的；不是村莊是 null
    public VillageCard? Village(int wx, int wy)
    {
        if (!zm.IsVillage(wx, wy)) return null;
        if (villages.TryGetValue((wx, wy), out var known)) return known;
        var (nation, rng, at) = (At(wx, wy), new Random(zm.ZoneSeed(wx, wy, 0, VillageSalt)), Cell((wx, wy)));
        var around = (from dx in new[] { -1, 0, 1 } from dy in new[] { -1, 0, 1 } select (x: at.x + dx, y: at.y + dy))
            .Where(c => c.x >= 0 && c.y >= 0 && c.x < ZoneManager.MapWidth && c.y < ZoneManager.MapHeight).ToList();
        string Land((int x, int y) c) => zm.TerrainAt(c.x * ZoneManager.ZonesPerCell, c.y * ZoneManager.ZonesPerCell);
        var lairs = zm.Lairs.All.Where(l => Away((l.WX, l.WY), (wx, wy)) <= SiteZones).ToList();
        var peers = zm.Villages.Where(v => zm.NationAt(v.x, v.y) == nation.Nation).ToList();
        bool Has(string need) => need switch
        {
            "border" => around.Any(c => zm.Nations.At(c.x, c.y) != nation.Nation),
            "hills" => around.Any(c => Land(c) == "WorldHills"),
            "river" => around.Any(c => Land(c) == TerrainFeatures.River),
            "lake" => around.Any(c => Land(c) is TerrainFeatures.Lake or TerrainFeatures.SmallLake),
            // R23：珊瑚礁也算靠水
            "reef" => around.Any(c => Land(c) == TerrainFeatures.Reef),
            "oldcity" => around.Any(c => IsOldCity(Land(c))),
            "road" => OnRoad((wx, wy)),
            "lair" => lairs.Count > 0,
            "dead" => lairs.Any(l => IsDead(l.Owner)),
            "remote" => peers.Count > 1 && peers.MaxBy(v => Away(Cell(v), nation.Nation.Capital)) == (wx, wy),
            _ => throw new InvalidOperationException($"村莊不認得的條件 {need}"),
        };
        var picked = new List<CardOption> { nation.Found, nation.Danger, nation.Life };
        // 眼前的麻煩只拿來避開打架的，不算氣氛
        if (nation.Village == (wx, wy)) picked.Add(nation.But);
        var (where, place) = (Next("where", Has, picked, rng), Next("place", Has, picked, rng));
        return villages[(wx, wy)] = new VillageCard(nation, (wx, wy), where, place);
    }

    // ---- 共用 ----

    private bool OnRoad((int x, int y) p) => zm.Roads.At(p.x, p.y) != Roads.Sides.None;
    private static bool IsOldCity(string land) => land is "WorldRuins" or "WorldAncientCity";
    public static bool IsDead(string blueprint) => blueprint is "Skeleton" or "Zombie" or "Mummy" or "Ghoul";
    private static (int x, int y) Cell((int x, int y) zone) => (zone.x / ZoneManager.ZonesPerCell, zone.y / ZoneManager.ZonesPerCell);
    private static int Away((int x, int y) a, (int x, int y) b) => Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y));

    private static IEnumerable<CardOption> Of(string slot) => options.Where(o => o.Slot == slot);
    private static bool Fits(CardOption a, CardOption b) => !a.Never.Contains(b.Id) && !b.Never.Contains(a.Id);

    // 抽一格，記進 picked。全都不合時放寬氣氛，再不行就只看條件
    private static CardOption Next(string slot, Func<string, bool> has, List<CardOption> picked, Random rng)
    {
        var can = Of(slot).Where(o => o.Needs.All(has)).ToList();
        var fit = can.Where(o => picked.All(p => Fits(p, o))).ToList();
        var even = fit.Where(o => picked.All(p => Math.Abs(p.Mood - o.Mood) <= MostMoodGap)).ToList();
        var one = Draw(even.Count > 0 ? even : fit.Count > 0 ? fit : can, picked, rng);
        picked.Add(one);
        return one;
    }

    private static CardOption Draw(List<CardOption> from, List<CardOption> before, Random rng)
    {
        double Weight(CardOption o) => Math.Pow(ThemeWeight, o.Themes.Count(t => before.Any(b => b.Themes.Contains(t))));
        var left = rng.NextDouble() * from.Sum(Weight);
        foreach (var o in from)
            if ((left -= Weight(o)) < 0) return o;
        return from[^1];
    }
}
