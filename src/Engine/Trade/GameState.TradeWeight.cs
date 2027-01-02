namespace FantasyExploration.Engine;

public sealed partial class GameState
{
    // 按成交後的數量算整捆，賣掉的從原本那疊扣，買進的加到同種貨。
    public static int WeightAfterTrade(GameObject who, List<(GameObject Item, int Count)> incoming,
        List<(GameObject Item, int Count)> outgoing)
    {
        int weight = who.CarriedWeight;
        var piles = new Dictionary<GameObject, int>();
        foreach (var (item, count) in outgoing)
        {
            piles[item] = item.Count - count;
            weight += item.WeightFor(item.Count - count) - item.Weight;
        }
        foreach (var (item, count) in incoming)
        {
            if (item.GetPart<Physics>() is not { PerPound: > 1 })
            {
                weight += item.WeightFor(count);
                continue;
            }
            var pile = who.GetPart<Inventory>()!.Objects.FirstOrDefault(o => o.Blueprint == item.Blueprint)
                ?? piles.Keys.FirstOrDefault(o => o.Blueprint == item.Blueprint) ?? item;
            int before = piles.GetValueOrDefault(pile, pile == item ? 0 : pile.Count);
            weight += pile.WeightFor(before + count) - pile.WeightFor(before);
            piles[pile] = before + count;
        }
        return weight;
    }
}
