namespace FantasyExploration.Engine;

// 礦岩放在哪、放多少（規格見 design/plan/world.md「礦岩」）。種類照地形標籤 Mine 的「藍圖名:權重,藍圖名:權重」抽，第一種是那裡的主礦；
// 礦岩的藍圖是礦的名字加 Rock，生命與護甲照它所在的岩石
public static class OreBuilder
{
    // 用自己的亂數，不動那一區生成的亂數
    public const int Salt = 36;

    // 地表一區有一小叢的機率（%）：v0.1 一區平均 1 處、一區 96×96 格，照面積換算到 80×25 格是 1 ÷ 4.6（使用者定照面積換算）
    public const int Percent = 22;

    // 一小叢不超出幾格見方、最多幾塊；地表的離區的邊緣至少幾格
    public const int Size = 3, ClumpMost = Size * Size, Margin = 2;

    // 一條礦脈畫幾格、最寬幾格：DF 平均約 100 格在 48×48 格裡，照面積換到 80×25 格。只有落在岩石上的才算
    public const int VeinCells = 87, VeinWidth = 4;

    // 沒有 Mine 標籤的地形，地底放這些（權重照丘陵）
    private const string Common = "Stone:80,Coal:20";

    // 沒有寫岩石的地形，地表的礦岩照這一種的硬度
    private const string PlainRock = "Shale";

    public static string BlueprintOf(string ore) => ore + "Rock";
    private static bool IsSingle(string ore) => GameObjectFactory.Template(BlueprintOf(ore))!.GetPart<OreRock>()!.Single;

    public static Dictionary<string, int> ParseWeights(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':')).ToDictionary(t => t[0], t => int.Parse(t[1]));

    // 那種地形的地表、地底可能有哪幾種礦與權重
    public static Dictionary<string, int> OnSurface(string land) => ParseWeights(Terrains.Tag(land, "Mine"));
    public static Dictionary<string, int> Below(string land) => ParseWeights(Terrains.Tag(land, "Mine", Common));

    // 那種地形的主礦；沒有礦是空的
    public static string MainOre(string land) => Terrains.Tag(land, "Mine").Split(':')[0];

    private static Random Rng(ZoneManager zm, int wx, int wy, int z) => new(zm.ZoneSeed(wx, wy, z, Salt));

    private static string Draw(Dictionary<string, int> weights, Random rng)
    {
        var left = rng.Next(weights.Values.Sum());
        return weights.First(w => (left -= w.Value) < 0).Key;
    }

    private static GameObject Create(string ore, string rock, Random rng)
    {
        var o = GameObjectFactory.Create(BlueprintOf(ore), rng);
        var host = GameObjectFactory.Template(rock)!;
        foreach (var stat in new[] { Stats.Hitpoints, Stats.AV }) o.GetStat(stat)!.BaseValue = host.GetStat(stat)!.BaseValue;
        o.GetPart<OreRock>()!.Fill(o.GetStat(Stats.Hitpoints)!.BaseValue, rng);
        return o;
    }

    // ---- 地表 ----

    // 抽到的數字小於 Percent 就有；採礦村挑區也照它排（ZoneManager.PromisesMine）
    internal static int Roll(ZoneManager zm, int wx, int wy) => Rng(zm, wx, wy, Zone.SurfaceZ).Next(100);

    // 這一區的地表抽到哪一種，不管放不放得下；沒有是 null。採礦村說好有的那一區一定是主礦
    public static string? SurfaceKind(ZoneManager zm, int wx, int wy) => SurfaceKind(zm, wx, wy, Rng(zm, wx, wy, Zone.SurfaceZ));

    private static string? SurfaceKind(ZoneManager zm, int wx, int wy, Random rng)
    {
        var weights = OnSurface(zm.TerrainAt(wx, wy));
        if (weights.Count == 0 || zm.Ruins.At(wx, wy) != null) return null;
        var (hit, kind) = (rng.Next(100) < Percent, Draw(weights, rng));
        return zm.PromisesMine(wx, wy) ? weights.Keys.First() : hit ? kind : null;
    }

    public static void Place(ZoneManager zm, Zone zone)
    {
        var rng = Rng(zm, zone.WX, zone.WY, zone.Z);
        if (SurfaceKind(zm, zone.WX, zone.WY, rng) is not { } ore) return;
        var spots = Spots(zone);
        if (spots.Count == 0) return;
        var (x, y) = spots[rng.Next(spots.Count)];
        Put(zone, ore, Terrains.Tag(zm.TerrainAt(zone.WX, zone.WY), "Rock", PlainRock), x, y, rng);
    }

    // 在左上角 (x, y) 的 3×3 格裡放一小叢：從中間長出去，所以連在一起，中間也不會空著圍出走不到的一格
    public static void Put(Zone zone, string ore, string rock, int x, int y, Random rng)
    {
        foreach (var (cx, cy) in Clump(ore, x + 1, y + 1, (_, _) => true, rng)) zone.Add(Create(ore, rock, rng), cx, cy);
    }

    // 放得下的左上角：九格是空地，外面一圈都走得過去。圈上的 16 格頭尾相連，原本穿過這九格的路都能沿著圈繞，
    // 所以不會把區切開，也不會讓樓梯走不到
    private static List<(int x, int y)> Spots(Zone zone)
    {
        var free = new bool[Zone.Width, Zone.Height];
        var walk = new bool[Zone.Width, Zone.Height];
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
            {
                var here = zone.ObjectsAt(x, y);
                free[x, y] = here.All(o => o.HasTag("Floor") && !o.IsWater && !o.HasTag("Road") && o.GetPart<Physics>()?.Solid != true);
                walk[x, y] = here.All(o => o.GetPart<Physics>()?.Solid != true && !o.HasPart<Door>() && !o.HasPart<Pit>());
            }
        var spots = new List<(int x, int y)>();
        for (var x = Margin; x + Size <= Zone.Width - Margin; x++)
            for (var y = Margin; y + Size <= Zone.Height - Margin; y++)
                if (Fits(x, y)) spots.Add((x, y));
        return spots;

        bool Fits(int x, int y)
        {
            for (var dx = -1; dx <= Size; dx++)
                for (var dy = -1; dy <= Size; dy++)
                {
                    var inside = dx >= 0 && dy >= 0 && dx < Size && dy < Size;
                    if (!(inside ? free : walk)[x + dx, y + dy]) return false;
                }
            return true;
        }
    }

    // 一小叢的格子：中間那一格，加上它旁邊隨便幾格；單獨一塊的只有中間
    private static List<(int x, int y)> Clump(string ore, int x, int y, Func<int, int, bool> free, Random rng) =>
        GameState.Neighbors(x, y).Where(p => free(p.x, p.y)).OrderBy(_ => rng.Next()).Take(IsSingle(ore) ? 0 : rng.Next(ClumpMost)).Prepend((x, y)).ToList();

    // ---- 地底 ----

    // 一區地底的礦：一條礦脈、一小叢別種的。抽到只放單獨一塊的（冰晶礦）就放一塊，礦脈改抽別種；一區最多一塊
    private static (string? Vein, string? Clump, string? Single) BelowKinds(ZoneManager zm, int wx, int wy, Random rng)
    {
        var weights = Below(zm.TerrainAt(wx, wy));
        string? single = null;
        string? Next()
        {
            if (weights.Count == 0) return null;
            var ore = Draw(weights, rng);
            weights.Remove(ore);
            return ore;
        }
        var vein = Next();
        if (vein != null && IsSingle(vein)) (single, vein) = (vein, Next());
        var clump = Next();
        if (clump != null && IsSingle(clump)) (single, clump) = (clump, null);
        return (vein, clump, single);
    }

    // 這一區的地底抽到哪幾種，不管有沒有落在岩石上
    public static List<string> KindsBelow(ZoneManager zm, int wx, int wy, int z)
    {
        var (vein, clump, single) = BelowKinds(zm, wx, wy, Rng(zm, wx, wy, z));
        return new[] { vein, clump, single }.OfType<string>().ToList();
    }

    // 哪一格的岩石換成礦岩；rock 是洞穴的形狀（null 是空地），只換掉岩石，路與空地都不動
    public static GameObject?[,] Below(ZoneManager zm, int wx, int wy, int z, string?[,] rock)
    {
        var rng = Rng(zm, wx, wy, z);
        var (vein, clump, single) = BelowKinds(zm, wx, wy, rng);
        var ores = new GameObject?[Zone.Width, Zone.Height];
        bool Free(int x, int y) => rock[x, y] != null && ores[x, y] == null;
        void Set(string ore, int x, int y) => ores[x, y] = Create(ore, rock[x, y]!, rng);
        if (vein != null)
            foreach (var (x, y) in Vein(rng).Where(p => Free(p.x, p.y))) Set(vein, x, y);
        foreach (var ore in new[] { clump, single }.OfType<string>())
        {
            var spots = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where Free(x, y) select (x, y)).ToList();
            if (spots.Count == 0) break;
            var (cx, cy) = spots[rng.Next(spots.Count)];
            foreach (var (x, y) in Clump(ore, cx, cy, Free, rng)) Set(ore, x, y);
        }
        return ores;
    }

    // 一條礦脈經過的格子：從隨便一格往隨便一個方向走，慢慢轉彎、忽寬忽窄，碰到區的邊緣就折回來
    private static HashSet<(int x, int y)> Vein(Random rng)
    {
        var cells = new HashSet<(int x, int y)>();
        double x = rng.Next(Zone.Width), y = rng.Next(Zone.Height), angle = rng.NextDouble() * 2 * Math.PI;
        for (var width = rng.Next(1, VeinWidth + 1); cells.Count < VeinCells; width = Math.Clamp(width + rng.Next(-1, 2), 1, VeinWidth))
        {
            var (dx, dy) = (Math.Cos(angle), Math.Sin(angle));
            var flat = Math.Abs(dx) >= Math.Abs(dy);
            for (var i = 0; i < width; i++)
            {
                var (cx, cy) = ((int)Math.Round(x) + (flat ? 0 : i), (int)Math.Round(y) + (flat ? i : 0));
                if (Zone.Inside(cx, cy) && cells.Count < VeinCells) cells.Add((cx, cy));
            }
            // 一步剛好跨一格，不會斷開
            var step = Math.Max(Math.Abs(dx), Math.Abs(dy));
            var (nx, ny) = (x + dx / step, y + dy / step);
            if (nx < 0 || nx > Zone.Width - 1) angle = Math.PI - angle;
            else if (ny < 0 || ny > Zone.Height - 1) angle = -angle;
            else (x, y, angle) = (nx, ny, angle + (rng.NextDouble() - 0.5) * 0.6);
        }
        return cells;
    }
}
