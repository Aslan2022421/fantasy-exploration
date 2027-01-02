namespace FantasyExploration.Engine;

public sealed partial class GameState
{
    // 只動用對方手上真的有的當地貨。先試算，保留原先選的數量，不讓冒險者倒貼錢幣。
    public List<(GameObject Item, int Count)> BarterOffer(GameObject trader,
        List<(GameObject Item, int Count)> buy, List<(GameObject Item, int Count)> sell)
    {
        var offer = new List<(GameObject Item, int Count)>();
        if (trader.IsCompanion || TradingTown is not { } town || trader.GetPart<Inventory>() is not { } bag) return offer;
        int funds = Math.Max(0, FundsAfter(trader, buy, sell));
        var trial = buy.ToList();
        int due = -TradeBalance(trial, sell, trader);
        if (due <= funds) return offer;
        foreach (var item in bag.Objects.Where(o => o.HasTag(EverydayTag) && !o.IsImportant && !o.HasTag("Quest")
            && !sell.Any(s => s.Item.Blueprint == o.Blueprint) && Produces(town.Home, o.Blueprint)).OrderByDescending(o => o.ValueEach))
        {
            int max = item.Count - buy.Where(p => p.Item == item).Sum(p => p.Count);
            if (max <= 0 || item.ValueEach <= 0) continue;
            int Left(int count) => -TradeBalance(trial.Append((item, count)), sell, trader);
            int lo = 1, hi = max;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (Left(mid) > funds) lo = mid + 1;
                else hi = mid;
            }
            if (Left(lo) < 0) lo--;
            if (lo == 0 || Left(lo) >= due) continue;
            due = Left(lo);
            trial.Add((item, lo));
            offer.Add((item, lo));
            if (due <= funds) break;
        }
        return offer;
    }
}
