namespace FantasyExploration.Engine;

// 礦岩放在哪、放多少（規格見 design/plan/world.md「礦岩」）。一區最多產一種礦，照地形標籤 Mine 的「藍圖名:權重,藍圖名:權重」抽，第一種是那裡的主礦；
// 標籤 NoOre 是「沒有礦」的權重，一起抽。抽到的那一區，每一塊岩石都有機會有礦，便宜的礦機會大、銀礦小（OreRocks.xml 的標籤 OneIn）；冰晶礦只有單獨一塊。
// 礦岩就是它所在的那種岩石，多一個 OreRock 零件：名字、字、顏色、硬度都一樣，要敲出礦來才知道（使用者定）。
// 看得出來的只有那一區的岩石整片是那種礦的顏色（Zone.RockColor）；冰晶礦反過來，只有那一塊有顏色，別的岩石維持原色（使用者定）
public static class OreBuilder
{
    // 用自己的亂數，不動那一區生成的亂數
    public const int Salt = 36;

    // 地表一區有一小叢的機率（%）：v0.1 一區平均 1 處、一區 96×96 格，照面積換算到 80×25 格是 1 ÷ 4.6（使用者定照面積換算）
    public const int Percent = 22;

    // 一小叢不超出幾格見方、最多幾塊；地表的離區的邊緣至少幾格
    public const int Size = 3, ClumpMost = Size * Size, Margin = 2;

    // 沒有 Mine 標籤的地形，地底放這些（權重照丘陵）
    private const string Common = "Coal:20";
    private const int CommonNone = 80;
    private const string None = "";

    // 沒有寫岩石的地形，地表的礦岩照這一種的硬度
    private const string PlainRock = "Shale";

    // 敲出礦之後叫什麼、是不是單獨一塊、幾塊岩石有一塊有礦，寫在這個藍圖裡
    public static string BlueprintOf(string ore) => ore + "Rock";
    private static bool IsSingle(string ore) => GameObjectFactory.Template(BlueprintOf(ore))!.GetPart<OreRock>()!.Single;
    public static int OneIn(string ore) => int.Parse(GameObjectFactory.Get(BlueprintOf(ore)).Tags["OneIn"]);

    public static Dictionary<string, int> ParseWeights(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(':')).ToDictionary(t => t[0], t => int.Parse(t[1]));

    // 那種地形的地表、地底可能有哪幾種礦與權重
    public static Dictionary<string, int> OnSurface(string land) => ParseWeights(Terrains.Tag(land, "Mine"));
    public static Dictionary<string, int> Below(string land) => ParseWeights(Terrains.Tag(land, "Mine", Common));

    // 那種地形的主礦；沒有礦是空的
    public static string MainOre(string land) => Terrains.Tag(land, "Mine").Split(':')[0];

    // 連同「沒有礦」一起抽的權重
    private static Dictionary<string, int> WithNone(Dictionary<string, int> weights, string land)
    {
        var none = Terrains.Tag(land, "Mine").Length > 0 ? Terrains.Number(land, "NoOre") : CommonNone;
        var all = new Dictionary<string, int>(weights);
        if (none > 0) all[None] = none;
        return all;
    }

    private static Random Rng(ZoneManager zm, int wx, int wy, int z) => new(zm.ZoneSeed(wx, wy, z, Salt));

    private static string Draw(Dictionary<string, int> weights, Random rng)
    {
        var left = rng.Next(weights.Values.Sum());
        return weights.First(w => (left -= w.Value) < 0).Key;
    }

    private static GameObject Hide(string ore, GameObject rock, Random rng)
    {
        if (IsSingle(ore)) rock.GetPart<Render>()!.Color = ColorOf(ore);
        rock.AddPart(new OreRock { Ore = ore, Single = IsSingle(ore) }).Fill(rock.GetStat(Stats.Hitpoints)!.BaseValue, rng);
        return rock;
    }

    private static GameObject Create(string ore, string rock, Random rng) => Hide(ore, GameObjectFactory.Create(rock, rng), rng);

    // ---- 地表 ----

    // 抽到的數字小於 Percent 就有；採礦村挑區也照它排（ZoneManager.PromisesMine）
    internal static int Roll(ZoneManager zm, int wx, int wy) => Rng(zm, wx, wy, Zone.SurfaceZ).Next(100);

    // 這一區的地表抽到哪一種，不管放不放得下；沒有是 null。採礦村說好有的那一區一定是主礦
    public static string? SurfaceKind(ZoneManager zm, int wx, int wy) => SurfaceKind(zm, wx, wy, Rng(zm, wx, wy, Zone.SurfaceZ));

    private static string? SurfaceKind(ZoneManager zm, int wx, int wy, Random rng)
    {
        var weights = OnSurface(zm.TerrainAt(wx, wy));
        if (weights.Count == 0 || zm.Ruins.At(wx, wy) != null) return null;
        var (hit, kind) = (rng.Next(100) < Percent, Draw(WithNone(weights, zm.TerrainAt(wx, wy)), rng));
        return zm.PromisesMine(wx, wy) ? weights.Keys.First() : hit && kind != None ? kind : null;
    }

    public static void Place(ZoneManager zm, Zone zone)
    {
        var rng = Rng(zm, zone.WX, zone.WY, zone.Z);
        if (SurfaceKind(zm, zone.WX, zone.WY, rng) is not { } ore) return;
        var spots = Spots(zone);
        if (spots.Count == 0) return;
        var (x, y) = spots[rng.Next(spots.Count)];
        // 這一區本來就有的岩石也照機會有礦
        if (!IsSingle(ore))
            foreach (var o in zone.AllObjects().Where(o => o.HasTag(Render.RockTag)).ToList())
                if (rng.Next(OneIn(ore)) == 0) Hide(ore, o, rng);
        Put(zone, ore, Terrains.Tag(zm.TerrainAt(zone.WX, zone.WY), "Rock", PlainRock), x, y, rng, sure: false);
        zone.RockColor = Tint(ore);
    }

    // 在左上角 (x, y) 的 3×3 格裡放一小叢岩石：從中間長出去，所以連在一起，中間也不會空著圍出走不到的一格。
    // 中間那一塊一定有礦，其他的照機會；sure 是每一塊都有
    public static void Put(Zone zone, string ore, string rock, int x, int y, Random rng, bool sure = true)
    {
        foreach (var (cx, cy) in Clump(ore, x + 1, y + 1, rng))
            zone.Add(sure || (cx, cy) == (x + 1, y + 1) || rng.Next(OneIn(ore)) == 0 ? Create(ore, rock, rng) : GameObjectFactory.Create(rock, rng), cx, cy);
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
    private static List<(int x, int y)> Clump(string ore, int x, int y, Random rng) =>
        GameState.Neighbors(x, y).OrderBy(_ => rng.Next()).Take(IsSingle(ore) ? 0 : rng.Next(ClumpMost)).Prepend((x, y)).ToList();

    // 整片岩石染成什麼顏色；單獨一塊的不染
    private static DfColor? Tint(string ore) => IsSingle(ore) ? null : ColorOf(ore);

    public static DfColor ColorOf(string ore) => GameObjectFactory.Template(ore)!.GetPart<Render>()!.Color;

    // ---- 地底 ----

    // 這一區的地底抽到哪一種；沒有是 null
    public static string? KindBelow(ZoneManager zm, int wx, int wy, int z) => KindBelow(zm, wx, wy, Rng(zm, wx, wy, z));

    private static string? KindBelow(ZoneManager zm, int wx, int wy, Random rng)
    {
        var land = zm.TerrainAt(wx, wy);
        return Draw(WithNone(Below(land), land), rng) is var ore && ore == None ? null : ore;
    }

    // 哪幾格的岩石裡有礦、整片岩石是什麼顏色；rock 是洞穴的形狀（null 是空地），路與空地都不動
    public static (GameObject?[,] Ores, DfColor? Color) Below(ZoneManager zm, int wx, int wy, int z, string?[,] rock)
    {
        var rng = Rng(zm, wx, wy, z);
        var ores = new GameObject?[Zone.Width, Zone.Height];
        if (KindBelow(zm, wx, wy, rng) is not { } ore) return (ores, null);
        var cells = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height) where rock[x, y] != null select (x, y)).ToList();
        // 單獨一塊的要看得到，只挑貼著空地的
        var face = IsSingle(ore) ? cells.Where(c => GameState.Neighbors(c.x, c.y).Any(n => rock[n.x, n.y] == null)).ToList() : new();
        var chosen = IsSingle(ore) ? new() { face[rng.Next(face.Count)] } : cells.Where(_ => rng.Next(OneIn(ore)) == 0).ToList();
        foreach (var (x, y) in chosen) ores[x, y] = Create(ore, rock[x, y]!, rng);
        return (ores, Tint(ore));
    }
}
