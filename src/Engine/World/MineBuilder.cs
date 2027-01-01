namespace FantasyExploration.Engine;

// 地表的礦坑：地形標籤 Mine 寫「藍圖名:權重,藍圖名:權重」，第一種是主要的礦，礦坑的藍圖是它的名字加 Mine
public static class MineBuilder
{
    // 用自己的亂數，不動那一區生成的亂數
    public const int Salt = 36;

    // 一區有礦坑的機率（%）：v0.1 一區平均 1 處、一區 96×96 格，照面積換算到 80×25 格是 1 ÷ 4.6（使用者定照面積換算）
    public const int Percent = 22;

    // 離區的邊緣至少幾格
    public const int Margin = 2;

    // 這一區還沒生成時也答得出來：抽到了，或是採礦村說好有的那一區
    public static bool Expected(ZoneManager zm, int wx, int wy) => Roll(zm, wx, wy) < Percent || Promised(zm, wx, wy);

    // 靠採礦維生的聚落，郊外至少有一處：每一區都沒抽到時，抽到最小的那一區一定放。9 區都有建築的沒有郊外，就沒有
    public static bool Promised(ZoneManager zm, int wx, int wy)
    {
        if (zm.SettlementAt(wx, wy) is not { } s || s.Zones.Contains((wx, wy)) || VillageTrades.LivelihoodOf(zm, s.Home.x, s.Home.y) != "採礦") return false;
        var outskirts = (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
            let p = (x: s.Home.x + dx, y: s.Home.y + dy)
            where !s.Zones.Contains(p) orderby Roll(zm, p.x, p.y), p.x, p.y select p).ToList();
        return Roll(zm, outskirts[0].x, outskirts[0].y) >= Percent && outskirts[0] == (wx, wy);
    }

    // 跟 Place 第一次抽的一樣
    private static int Roll(ZoneManager zm, int wx, int wy) => new Random(zm.ZoneSeed(wx, wy, Zone.SurfaceZ, Salt)).Next(100);

    // always 是不管有沒有抽到都放
    public static void Place(Zone zone, string land, Random rng, bool always = false)
    {
        var yields = Terrains.Tag(land, "Mine");
        if (yields.Length == 0 || (rng.Next(100) >= Percent && !always)) return;
        var spots = Spots(zone);
        if (spots.Count == 0) return;
        var (x, y) = spots[rng.Next(spots.Count)];
        Put(zone, yields, x, y, rng);
    }

    // 在左上角 (x, y) 放一處
    public static void Put(Zone zone, string yields, int x, int y, Random rng)
    {
        var layers = rng.Next(Mine.MinLayers, Mine.MaxLayers + 1);
        for (var dy = 0; dy < Mine.Size; dy++)
            for (var dx = 0; dx < Mine.Size; dx++)
            {
                var o = GameObjectFactory.Create(yields.Split(':')[0] + "Mine", rng);
                var mine = o.GetPart<Mine>()!;
                mine.Open(y * Zone.Width + x, layers, yields);
                o.GetPart<Render>()!.RenderString = mine.Pattern.Split('/')[dy][dx].ToString();
                zone.Add(o, x + dx, y + dy);
            }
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
        for (var x = Margin; x + Mine.Size <= Zone.Width - Margin; x++)
            for (var y = Margin; y + Mine.Size <= Zone.Height - Margin; y++)
                if (Fits(x, y)) spots.Add((x, y));
        return spots;

        bool Fits(int x, int y)
        {
            for (var dx = -1; dx <= Mine.Size; dx++)
                for (var dy = -1; dy <= Mine.Size; dy++)
                {
                    var inside = dx >= 0 && dy >= 0 && dx < Mine.Size && dy < Mine.Size;
                    if (!(inside ? free : walk)[x + dx, y + dy]) return false;
                }
            return true;
        }
    }
}
