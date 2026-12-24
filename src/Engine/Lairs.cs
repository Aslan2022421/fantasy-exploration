namespace FantasyExploration.Engine;

// 一處據點：主人是哪一種、往下幾層、外面與每一層各有幾群。Below[0] 是地下第 1 層，最後一個是最底層；一群是幾隻
public sealed record Lair(int WX, int WY, string Owner, bool Solitary, int Outside, IReadOnlyList<IReadOnlyList<int>> Below)
{
    // 主人加上全部的手下
    public int Total => 1 + Outside + Below.Sum(level => level.Sum());
    public int Bottom => Zone.SurfaceZ + Below.Count;
    public string Id => $"{WX}.{WY}";

    // 勢力：總隻數落在擲得出來的範圍（九成八的據點在 Fewest～Most 之間，tools/Measure 量的）裡的哪一段，平均分五段。獨居的沒有
    public const int Fewest = 17, Most = 104;
    public static readonly string[] Strengths = { "殘存", "衰退", "穩定", "壯大", "氾濫" };
    public string Strength => Solitary ? "" : Strengths[Math.Clamp((Total - Fewest) * Strengths.Length / (Most - Fewest), 0, Strengths.Length - 1)];
}

// 世界上的據點（照 Qud 的 JoppaWorldBuilder.BuildLairs、AddLairAt）：125 處，路與河的起點優先，其他隨機。整批由世界種子決定，不用存檔。
// 主人從那個地形本來就會出現的生物裡挑，機會一樣（Qud 的 LairOwners_ 各表也是）
public sealed class Lairs
{
    public const int Count = 125;

    // 層數照 LairDepth 的 2-4：連地表一起算，所以往下是 1～3 層。每一層 7～10 群（SultanDungeon）
    private const int LeastDepth = 2, MostDepth = 4, LeastGroups = 7, MostGroups = 10;

    public const int MostBelow = MostDepth - 1;

    private readonly Dictionary<(int x, int y), Lair> all = new();
    public IReadOnlyCollection<Lair> All => all.Values;

    public Lairs(ZoneManager zm, int seed)
    {
        var rng = new Random(seed);
        var owners = new Dictionary<string, List<string>>();
        List<string> OwnersAt(int x, int y)
        {
            var land = zm.TerrainAt(x, y);
            return owners.TryGetValue(land, out var known) ? known : owners[land] = OwnersIn(land);
        }
        // 開局村那一格世界地圖不放（舊版是離起點至少 40 格）；湖裡只放在岸邊的區
        const int size = ZoneManager.ZonesPerCell;
        var home = zm.Villages[0];
        bool Fits((int x, int y) p) => !zm.IsVillage(p.x, p.y) && (p.x / size, p.y / size) != (home.x / size, home.y / size) && OwnersAt(p.x, p.y).Count > 0
            && (zm.TerrainAt(p.x, p.y) != TerrainFeatures.Lake || Roads.Ways.Any(w => ZoneManager.Exists(p.x + w.DX, p.y + w.DY, Zone.SurfaceZ) && zm.TerrainAt(p.x + w.DX, p.y + w.DY) != TerrainFeatures.Lake));

        foreach (var p in zm.Roads.Ends.Concat(zm.RiverSources).Where(Fits)) Place(p);
        while (all.Count < Count)
        {
            var p = (rng.Next(ZoneManager.WorldWidth), rng.Next(ZoneManager.WorldHeight));
            if (!all.ContainsKey(p) && Fits(p)) Place(p);
        }

        void Place((int x, int y) p)
        {
            var kinds = OwnersAt(p.x, p.y);
            var owner = kinds[rng.Next(kinds.Count)];
            var alone = GameObjectFactory.Template(owner)!.HasTag("Solitary");
            var below = Enumerable.Range(0, rng.Next(LeastDepth, MostDepth + 1) - 1)
                .Select(_ => (IReadOnlyList<int>)(alone ? new List<int>() : Enumerable.Range(0, rng.Next(LeastGroups, MostGroups + 1)).Select(_ => Group(rng)).ToList())).ToList();
            var outside = 0;
            while (!alone && outside == 0) outside = Group(rng);
            all[p] = new Lair(p.x, p.y, owner, alone, outside, below);
        }
    }

    public Lair? At(int wx, int wy) => all.GetValueOrDefault((wx, wy));

    // 舊存檔裡已經去過的地方不再冒出據點
    internal void Remove(Lair lair) => all.Remove((lair.WX, lair.WY));

    // 一群幾隻（PopulationTables 的 Lairs_Encounters_*Default，六種挑一種）；隊長、打手這些職務我們沒有，都是同一種生物
    internal static int Group(Random rng) => rng.Next(6) switch
    {
        0 => rng.Next(1, 4),
        1 => rng.Next(2, 5) + 1,
        2 => rng.Next(2, 5) + rng.Next(1, 4),
        3 => rng.Next(100) < 40 ? 1 : 0,
        4 => rng.Next(1, 3),
        _ => rng.Next(2, 4) + rng.Next(2) + rng.Next(2) + rng.Next(2) + 1,
    };

    // 那個地形的哪些生物當得了主人：一開始就敵視人、會走動、離得開水
    public static List<string> OwnersIn(string land)
    {
        var kinds = Populations.BlueprintsIn(Terrains.Tag(land, "Creatures"));
        if (Terrains.Number(land, "PartyPercent") > 0) kinds.Add("Goblin");
        return kinds.Distinct().Where(kind =>
        {
            var o = GameObjectFactory.Template(kind)!;
            return o.GetPart<Brain>() is { Calm: false } brain && !o.Rooted && !o.WaterOnly
                && Factions.Get(brain.Faction) is { } faction && GameState.AttitudeOf(GameState.FeelingAtReputation(faction.StartReputation)) == Attitude.Hostile;
        }).ToList();
    }
}
