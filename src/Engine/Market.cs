namespace FantasyExploration.Engine;

// 市集（照 Qud 的 Six Day Stilt）：全世界一座，佔世界地圖一格，3×3 區都是。正中央那一區現在是空地，其他 8 區在 MarketBuilder。
// 位置由世界種子決定；第 46 版以前的存檔沒有市集（ZoneManager.NoMarket）
public sealed class Market
{
    // 名字與放在哪種地形，要改只改這裡。Qud 放在鹽沙漠（Saltdunes），我們先放沙漠
    public const string Name = "市集", Terrain = "WorldDesert";

    // 離開局村幾格世界地圖：Qud 的 QudWorldMap.rpm 裡 Joppa 在 (11, 22)、Six Day Stilt 在 (5, 2)，差 20 格。沙漠到不了那麼遠時挑最接近的
    public const int Away = 20;

    // 路接到這裡的機率：Qud 不是村莊的固定地點都是 5%（JoppaWorldBuilder.BuildRoadSystems）
    public const int RoadPercent = 5;

    // 攤商、客人、帳篷裡的東西都是這一派
    public const string Faction = "Market";

    // 世界地圖上知道這裡之後換成的那一格
    public const string MapBlueprint = "WorldMarket";

    // 亂數編號：位置與路、各區怎麼排、種族、名字
    public const int PlaceSalt = 96, ZoneSalt = 97, FolkSalt = 98, NameSalt = 99;

    private const int Size = ZoneManager.ZonesPerCell;

    // 世界地圖的哪一格
    public (int x, int y) Cell { get; }

    // 正中央那一區
    public (int x, int y) Center => (Cell.x * Size + 1, Cell.y * Size + 1);

    // 從世界地圖下來、路接進來都在南邊中間那一區（Worlds.xml 的 LandingZone="1,2"），落在路上這一格附近（SixDayTents 的 PullDownLocation）
    public (int x, int y) Landing => (Cell.x * Size + 1, Cell.y * Size + 2);
    public static readonly (int x, int y) LandingSpot = (38, 20);

    private Market((int x, int y) cell) => Cell = cell;

    public bool Contains(int wx, int wy) => wx / Size == Cell.x && wy / Size == Cell.y;

    // 九區的世界座標
    public IEnumerable<(int x, int y)> Zones => ZonesOf(Cell);

    private static IEnumerable<(int x, int y)> ZonesOf((int x, int y) cell) =>
        from dx in Enumerable.Range(0, Size) from dy in Enumerable.Range(0, Size) select (cell.x * Size + dx, cell.y * Size + dy);

    // 挑一格：地形對、九區都沒有據點、遺跡與路，旁邊一圈也沒有村莊（村莊的洞口在村子外面一兩區）。
    // 村莊、據點、遺跡、路都排好了才挑，所以不會動到它們。整個世界都沒有合適的地方是 null
    internal static Market? Place(ZoneManager zm, Roads roads)
    {
        var rng = new Random(zm.ZoneSeed(0, 0, 0, PlaceSalt));
        static int Far((int x, int y) a, (int x, int y) b) => Math.Max(Math.Abs(a.x - b.x), Math.Abs(a.y - b.y));
        var villages = zm.Villages.Select(v => (x: v.x / Size, y: v.y / Size)).ToList();
        bool Empty((int x, int y) p) => zm.Lairs.At(p.x, p.y) == null && zm.Ruins.At(p.x, p.y) == null && !roads.HasRoad(p.x, p.y);
        var fits = (from x in Enumerable.Range(0, ZoneManager.MapWidth) from y in Enumerable.Range(0, ZoneManager.MapHeight) select (x, y))
            .Where(c => zm.TerrainAt(c.x * Size, c.y * Size) == Terrain && villages.All(v => Far(v, c) > 1) && ZonesOf(c).All(Empty)).ToList();
        if (fits.Count == 0) return null;
        var best = fits.GroupBy(c => Math.Abs(Far(c, villages[0]) - Away)).MinBy(g => g.Key)!.ToList();
        var market = new Market(best[rng.Next(best.Count)]);
        if (rng.Next(100) < RoadPercent)
            // 只從南邊那一區出去，不穿過帳篷；也不穿過別的地方
            roads.Join(market.Landing, p => p != market.Landing && market.Contains(p.x, p.y) || zm.IsVillage(p.x, p.y) || zm.Lairs.At(p.x, p.y) != null || zm.Ruins.At(p.x, p.y) != null);
        return market;
    }
}
