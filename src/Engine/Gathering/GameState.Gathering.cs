namespace FantasyExploration.Engine;

// 採集與挖礦共用的規則（照 v0.1 的 gather.js）：每種東西有全世界的上限（藍圖標籤 Cap，沒寫就沒有上限），
// 越接近上限越採不到。玩家看不到
public sealed partial class GameState
{
    // 現存多少：冒險者身上的、開過的箱子裡的、丟在地上的。賣掉、用掉的就不算了
    public int Existing(string blueprint)
    {
        int In(IEnumerable<GameObject> all) => all.Sum(o => (o.Blueprint == blueprint ? o.Count : 0) + (o.GetPart<Inventory>() is { } bag ? In(bag.Objects) : 0));
        return In(Bag.Objects) + In(Body.Equipped.Values)
            + World.Zones.Values.Sum(z => In(z.AllObjects().Where(o => o.HasTag("Opened") || o.HasTag("DroppedByPlayer"))));
    }

    // 上限係數：（1－現存÷上限）的平方；沒有上限是 1
    public double CapFactor(string blueprint) =>
        GameObjectFactory.Get(blueprint).Tags.GetValueOrDefault("Cap") is { } cap ? Math.Pow(Math.Max(0, 1 - Existing(blueprint) / double.Parse(cap)), 2) : 1;

    // 照權重乘上限係數抽一種；全部到上限是 null
    public string? DrawResource(IReadOnlyDictionary<string, int> weights, Random rng)
    {
        var table = weights.Select(w => (Id: w.Key, Weight: w.Value * CapFactor(w.Key))).Where(w => w.Weight > 0).ToList();
        if (table.Count == 0) return null;
        var left = rng.NextDouble() * table.Sum(w => w.Weight);
        foreach (var (id, weight) in table)
            if ((left -= weight) < 0) return id;
        return table[^1].Id;
    }
}
