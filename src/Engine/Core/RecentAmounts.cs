namespace FantasyExploration.Engine;

// 每次取得的量各自線性退回。買回貨物時，按各批尚未退回的比例扣掉。
public sealed record AmountLot(long Turn, double Amount);
public sealed class RecentAmounts : Dictionary<string, List<AmountLot>>
{
    public double At(string id, long now, int duration)
    {
        if (!TryGetValue(id, out var lots)) return 0;
        lots.RemoveAll(l => now - l.Turn >= duration);
        return lots.Sum(l => l.Amount * (1 - (now - l.Turn) / (double)duration));
    }

    public void Change(string id, long now, int duration, double delta)
    {
        var amount = At(id, now, duration);
        if (!TryGetValue(id, out var lots)) this[id] = lots = new();
        if (delta > 0) lots.Add(new(now, delta));
        else if (amount + delta <= 0) lots.Clear();
        else for (int i = 0; i < lots.Count; i++)
            lots[i] = lots[i] with { Amount = lots[i].Amount * (1 + delta / amount) };
    }
}
