namespace FantasyExploration.Engine;

public sealed partial class GameState
{
    public RecentAmounts Harvested { get; internal set; } = new();
    public const int HarvestRecovery = 30 * Calendar.TurnsPerDay;

    public double CapFactor(string blueprint) =>
        GameObjectFactory.Get(blueprint).Tags.GetValueOrDefault("Cap") is { } cap
            ? Math.Pow(Math.Max(0, 1 - Harvested.At(blueprint, TurnsSurvived, HarvestRecovery) / double.Parse(cap)), 2) : 1;

    // 不足一個的部分照比例抽，單顆水果接近上限時也會逐漸難採。
    private int HarvestCount(string id, int rolled)
    {
        double expected = rolled * CapFactor(id);
        int count = (int)expected;
        if (expected > count && rng.NextDouble() < expected - count) count++;
        if (count > 0 && GameObjectFactory.Get(id).Tags.ContainsKey("Cap"))
            Harvested.Change(id, TurnsSurvived, HarvestRecovery, count);
        return count;
    }
}
