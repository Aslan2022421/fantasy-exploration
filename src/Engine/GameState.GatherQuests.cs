namespace FantasyExploration.Engine;

// 託採藥、採礦（使用者定）：這裡不產的去找回來，交的是背包裡一般的東西，交越多拿越多。
// 最少與最多幾份照舊版 v37 的份數範圍；每一份照原價給錢，另外每份多 1 點經驗（也是 v37），再加上一般的任務報酬
public sealed partial class GameState
{
    public const int HerbsMost = 10, OreMost = 6, GatherXpEach = 1;

    // 離村子幾格世界地圖以內採得到才託（Landmarks.Most 是 18 區）
    private const int GatherCells = Landmarks.Most / ZoneManager.ZonesPerCell;

    // 每種地形採得到的藥草與礦石
    private static IEnumerable<string> GatheredIn(string land)
    {
        var plant = Terrains.Tag(land, "Plant");
        var herbs = plant.Length > 0 ? new[] { GameObjectFactory.Template(plant)!.GetPart<Harvestable>()!.Product } : Array.Empty<string>();
        return herbs.Concat(Mine.ParseWeights(Terrains.Tag(land, "Mine")).Keys).Where(b => GameObjectFactory.Template(b)!.Category is "草藥" or "礦石");
    }

    public static bool IsOre(string blueprint) => GameObjectFactory.Template(blueprint)!.Category == "礦石";

    private Quest? GatherQuest(Random r)
    {
        const int size = ZoneManager.ZonesPerCell;
        var here = GatheredIn(World.TerrainAt(Town.WX, Town.WY)).Concat(VillageTrades.ProductsOf(World, Town.WX, Town.WY)).ToHashSet();
        // 每一種最近在哪裡，由近到遠找
        var found = new Dictionary<string, (int x, int y)>();
        foreach (var (x, y) in (from dx in Enumerable.Range(-GatherCells, 2 * GatherCells + 1) from dy in Enumerable.Range(-GatherCells, 2 * GatherCells + 1)
            let at = (x: Town.WX + dx * size, y: Town.WY + dy * size)
            where ZoneManager.Exists(at.x, at.y, Zone.SurfaceZ)
            orderby Math.Max(Math.Abs(dx), Math.Abs(dy)), Math.Abs(dx) + Math.Abs(dy), dx, dy select at))
            foreach (var b in GatheredIn(World.TerrainAt(x, y)))
                if (!here.Contains(b) && !found.ContainsKey(b) && (!IsOre(b) || HasMine(x, y))) found[b] = (x, y);
        if (found.Count == 0) return null;
        var (want, source) = found.OrderBy(f => f.Key, StringComparer.Ordinal).ElementAt(r.Next(found.Count));
        var (ore, name) = (IsOre(want), GameObjectFactory.NameOf(want));
        var q = new Quest
        {
            Kind = QuestKind.Gather, Item = want, TargetName = name, Need = ore ? OreLeast : HerbsLeast, Most = ore ? OreMost : HerbsMost,
            Place = $"{Compass(source.x - Town.WX, source.y - Town.WY)}邊的{GameObjectFactory.NameOf(World.TerrainAt(source.x, source.y))}", Title = $"找{name}回來",
        };
        q.Text = $"村子缺{name}。{q.Place}{(ore ? "挖" : "採")}得到，帶 {q.Need}～{q.Most} {UnitOf(q)}回來，交越多拿越多。";
        return q;
    }

    // 這一格世界地圖（中間那一區是 (x, y)）有沒有還能挖的礦坑。還沒生成的區照放礦坑的機率算，跟生成時抽的一樣
    private bool HasMine(int x, int y) => (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3) select (x: x + dx, y: y + dy)).Any(p =>
        World.Zones.TryGetValue(ZoneManager.MakeId(p.x, p.y, Zone.SurfaceZ), out var zone) ? zone.AllObjects().Any(o => o.HasPart<Mine>())
            : World.HomeOf(p.x, p.y) == null && new Random(World.ZoneSeed(p.x, p.y, Zone.SurfaceZ, MineBuilder.Salt)).Next(100) < MineBuilder.Percent);

    public static string UnitOf(Quest q) => IsOre(q.Item) ? "顆" : "份";

    // 背包裡交得出幾份；important 是連標成重要的也算
    public int GatheredFor(Quest q, bool important) => Bag.Objects.Where(o => o.Blueprint == q.Item && (important || !o.IsImportant)).Sum(o => o.Count);

    // 交幾份拿多少
    public static int GatherPay(Quest q, int count) => (int)Math.Round(GameObjectFactory.Template(q.Item)!.ValueEach * count);
    public static int GatherXp(int count) => QuestXp + GatherXpEach * count;

    // 從背包拿 count 份交出去，標成重要的最後才拿
    private void TakeGathered(Quest q, int count)
    {
        foreach (var o in Bag.Objects.Where(o => o.Blueprint == q.Item).OrderBy(o => o.IsImportant).ToList())
        {
            if (count <= 0) return;
            var part = o.Split(Math.Min(count, o.Count));
            if (part == o) Bag.Objects.Remove(o);
            count -= part.Count;
        }
    }
}
