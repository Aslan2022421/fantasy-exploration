namespace FantasyExploration.Engine;

// 世界上的遺跡（照 Qud 的 JoppaWorldBuilder.AddSultanHistoryLocations）：第 1～8 階各一座，放在那一階的地形；第 1 階離開局村 3～8 格世界地圖。
// 整批由世界種子決定，不用存檔。古國、年份與史事的文字在 RuinHistory
public sealed class Ruins
{
    public const int Count = 8;

    // 第 1 階離開局村幾格世界地圖（getLocationWithinNFromTerrainBlueprintTier(3, 8)）
    public const int Nearest = 3, Farthest = 8;

    // 往下最多幾層（第 8 階是連地表 6～8 層）
    public const int MostBelow = 7;

    // 一層 7～10 群（SultanDungeon）；一層的主人最多幾隻、連洞穴生物最多幾隻（據點一層平均約 25 隻，使用者定不超過它）
    private const int LeastGroups = 7, MostGroups = 10;
    public const int MostOccupants = 20, MostCreatures = 25;

    private readonly Dictionary<(int x, int y), Ruin> all = new();
    public IReadOnlyCollection<Ruin> All => all.Values;
    public IReadOnlyList<Kingdom> Kingdoms { get; }

    // 全部的史事，遺跡的在前、古國的在後，各自照先後
    public IReadOnlyList<Fact> Facts { get; }

    public Ruins(ZoneManager zm, int seed)
    {
        var rng = new Random(seed);
        var spots = new List<(int x, int y)>();
        for (var tier = 1; tier <= Count; tier++) spots.Add(Spot(zm, tier, spots, rng));
        var made = new Ruin[Count];
        // 沒放過的種類與毀法優先，八座才會各種都有
        var kinds = new List<RuinKind>();
        var fates = new List<RuinFate>();
        foreach (var i in Shuffled(Enumerable.Range(0, Count), rng))
        {
            var (x, y) = spots[i];
            var (tier, land) = (i + 1, zm.TerrainAt(x, y));
            var kind = Rarest(Enum.GetValues<RuinKind>().Where(k => k != RuinKind.Mine || !IsWet(land)), kinds, rng);
            var fate = Rarest(Enum.GetValues<RuinFate>().Where(f => Enemies(f, tier, land).Count > 0), fates, rng);
            var enemies = Enemies(fate, tier, land);
            var enemy = enemies[rng.Next(enemies.Count)];
            var alone = GameObjectFactory.Template(enemy)!.HasTag("Solitary");
            var below = Enumerable.Range(0, Depth(tier, rng)).Select(_ => (IReadOnlyList<int>)(alone ? new List<int>() : Groups(rng))).ToList();
            var relics = RelicBases(tier);
            made[i] = new Ruin(x, y, tier, kind, fate, enemy, "", relics[rng.Next(relics.Count)], alone, below);
        }
        var (kingdoms, ruins) = new RuinHistory(zm, rng).Write(made);
        Kingdoms = kingdoms;
        foreach (var ruin in ruins) all[(ruin.WX, ruin.WY)] = ruin;
        Facts = ruins.SelectMany(r => r.Facts).Concat(kingdoms.SelectMany(k => k.Facts)).ToList();
    }

    public Ruin? At(int wx, int wy) => all.GetValueOrDefault((wx, wy));

    // 舊存檔裡已經去過的地方不再冒出遺跡
    internal void Remove(Ruin ruin) => all.Remove((ruin.WX, ruin.WY));

    // ---- 放在哪 ----

    // 先挑地形再挑那種地形的哪一格，同一階的幾種地形機會才一樣；這個世界沒有那一階的地形就用最接近的。
    // 只放在走得到的地方，不跟村莊或別座遺跡同一格世界地圖，那一區沒有據點也沒有路；湖裡只放岸邊，不放在海裡
    private static (int x, int y) Spot(ZoneManager zm, int tier, List<(int x, int y)> taken, Random rng)
    {
        const int size = ZoneManager.ZonesPerCell;
        var villages = zm.Villages.Concat(taken).Select(v => (v.x / size, v.y / size)).ToHashSet();
        var home = (x: zm.Villages[0].x / size, y: zm.Villages[0].y / size);
        var cells = (from x in Enumerable.Range(0, ZoneManager.MapWidth) from y in Enumerable.Range(0, ZoneManager.MapHeight)
            where !villages.Contains((x, y)) && zm.CanReach(x * size, y * size)
            let away = Math.Max(Math.Abs(x - home.x), Math.Abs(y - home.y))
            where tier != 1 || away is >= Nearest and <= Farthest
            select (x, y)).ToList();
        var lands = cells.GroupBy(c => Math.Abs(zm.SurfaceTierAt(c.x * size, c.y * size) - tier)).OrderBy(g => g.Key)
            .SelectMany(near => Shuffled(near.GroupBy(c => zm.TerrainAt(c.x * size, c.y * size)), rng));
        foreach (var land in lands)
            foreach (var (mx, my) in Shuffled(land, rng))
            {
                // 正中央那一區優先（Qud 都放那裡）
                var zones = (from dx in Enumerable.Range(0, size) from dy in Enumerable.Range(0, size) select (x: mx * size + dx, y: my * size + dy))
                    .OrderBy(p => (p.x % size, p.y % size) == (1, 1) ? 0 : 1).ThenBy(_ => rng.Next()).ToList();
                foreach (var p in zones)
                    if (zm.Lairs.At(p.x, p.y) == null && !zm.Roads.HasRoad(p.x, p.y) && (!TerrainFeatures.IsOpenWater(land.Key) || OnShore(zm, p.x, p.y))) return p;
            }
        throw new InvalidOperationException($"第 {tier} 階找不到地方放遺跡");
    }

    // 湖裡旁邊就是陸地的區，或珊瑚礁
    internal static bool OnShore(ZoneManager zm, int x, int y) => zm.TerrainAt(x, y) is var land && (land == TerrainFeatures.Reef || !TerrainFeatures.IsSea(land)
        && Roads.Ways.Any(w => ZoneManager.Exists(x + w.DX, y + w.DY, Zone.SurfaceZ) && !TerrainFeatures.IsOpenWater(zm.TerrainAt(x + w.DX, y + w.DY))));

    private static bool IsWet(string land) => TerrainFeatures.IsWater(land) || land is "WorldMarsh" or "WorldReedMarsh";

    internal static List<T> Shuffled<T>(IEnumerable<T> items, Random rng) => items.OrderBy(_ => rng.Next()).ToList();

    // 用得最少的裡面隨機挑一個，並記下來
    private static T Rarest<T>(IEnumerable<T> able, List<T> used, Random rng) where T : struct
    {
        var pick = able.GroupBy(t => used.Count(u => u.Equals(t))).MinBy(g => g.Key)!.ToList();
        var chosen = pick[rng.Next(pick.Count)];
        used.Add(chosen);
        return chosen;
    }

    // ---- 裡面有什麼 ----

    // 地下幾層：Qud 的層數連地表一起算，這裡扣掉地表
    private static int Depth(int tier, Random rng) => tier switch
    {
        1 => 4,
        <= 5 => rng.Next(4, 6),
        6 => rng.Next(4, 7),
        7 => rng.Next(5, 7),
        _ => rng.Next(5, MostBelow + 1),
    };

    private static List<int> Groups(Random rng)
    {
        var groups = Enumerable.Range(0, rng.Next(LeastGroups, MostGroups + 1)).Select(_ => Lairs.Group(rng)).ToList();
        while (groups.Sum() > MostOccupants) groups[groups.IndexOf(groups.Max())]--;
        return groups;
    }

    // 各種毀法在那一階、那種地形可能是誰：等級跟那一階差不多的，水裡的只在有水的地方
    public static List<string> Enemies(RuinFate fate, int tier, string land)
    {
        var water = TerrainFeatures.IsOpenWater(land);
        (string Kind, int From, int To, bool Fits)[] able = fate switch
        {
            RuinFate.Taken => new[] { ("Goblin", 1, 2, true), ("Orc", 3, 4, true), ("Ogre", 5, 8, true) },
            RuinFate.Beast => new[] { ("HillGiant", 4, 6, !water && land != TerrainFeatures.River), ("Hydra", 6, 8, water || land == "WorldDeepJungle") },
            RuinFate.Risen => new[] { ("Skeleton", 3, 5, true), ("Zombie", 4, 6, true), ("Mummy", 5, 8, true), ("Ghoul", 5, 8, true) },
            _ => new[]
            {
                ("CaveSpider", 1, 2, true), ("GiantCentipede", 1, 3, true), ("GiantBeetle", 3, 5, true), ("Slime", 3, 6, true),
                ("BlackPanther", 6, 6, land == "WorldDeepJungle"), ("GiantCrab", 6, 7, water), ("Troll", 5, 8, !water),
            },
        };
        return able.Where(e => tier >= e.From && tier <= e.To && e.Fits).Select(e => e.Kind).ToList();
    }

    // 遺物的底：同階的武器、弓、護甲、盾（第 6 階起用精金，我們的裝備只到第 5 階）。
    // 遺跡照種子現算、不存檔，這份清單多一件，舊存檔的遺物就會變成別件，所以標籤 NoRelic 的不算
    public static List<string> RelicBases(int tier)
    {
        var wanted = Math.Min(tier, 5).ToString();
        return GameObjectFactory.Names.Where(n => GameObjectFactory.Get(n) is var bp && bp.Tags.GetValueOrDefault("Tier") == wanted && bp.Tags.GetValueOrDefault("Mods") is { Length: > 0 }
                && !bp.Tags.ContainsKey("NoRelic"))
            .Order(StringComparer.Ordinal).ToList();
    }
}
