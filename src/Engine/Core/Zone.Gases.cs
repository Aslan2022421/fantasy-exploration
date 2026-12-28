namespace FantasyExploration.Engine;

// 這一區的氣體與噴孢菇：另外記著，走一步、找一次路不用掃整區。大多數的區一個都沒有
public sealed partial class Zone
{
    private readonly List<GameObject> gases = new(), puffers = new();

    private void TrackGas(GameObject o)
    {
        if (o.HasPart<Gas>()) gases.Add(o);
        if (o.HasPart<SporePuffer>()) puffers.Add(o);
    }

    private void ForgetGas(GameObject o)
    {
        gases.Remove(o);
        puffers.Remove(o);
    }

    // 看得到的格子裡有沒有氣體（畫面有才需要一直重畫）
    public bool AnyGas(bool[,] visible) => gases.Any(o => visible[o.X, o.Y]);

    // 生物走進有氣體的那一格。區還沒接上遊戲時（生成中、讀檔中）不算
    private void EnterGas(GameObject who)
    {
        if (gases.Count == 0 || World?.Game?.Actions.Rng is not { } rng) return;
        foreach (var o in gases.Where(o => (o.X, o.Y) == (who.X, who.Y)).ToList()) o.GetPart<Gas>()!.Touch(who, rng);
    }

    // 擋不擋氣體：擋路的東西都擋，深水不擋（Qud 的 Cell.IsSolidFor）
    public bool BlocksGas(int x, int y) => ObjectsAt(x, y).Any(o => o.GetPart<Physics>()?.Solid == true && !o.IsWater);

    // 尋路時那一格多難走：水、氣體、噴孢菇旁邊，取最大的（Qud 的 INavigationWeightEvent.MinWeight）
    public int NavWeight(GameObject mover, int x, int y)
    {
        var weight = WaterWeight(mover, x, y);
        foreach (var o in gases)
            if (Math.Max(Math.Abs(o.X - x), Math.Abs(o.Y - y)) is <= 1 and var far) weight = Math.Max(weight, o.GetPart<Gas>()!.WeightFor(mover, far == 1));
        foreach (var o in puffers)
            if (weight < SporePuffer.WeightBeside && Math.Max(Math.Abs(o.X - x), Math.Abs(o.Y - y)) == 1 && World?.Game?.AttitudeOf(o, mover) is not Attitude.Friendly)
                weight = SporePuffer.WeightBeside;
        // 冒險者自動走路碰到不敵對的生物：加權重，有別的路就繞開（R1）
        if (World?.Game is { } game && mover.HasTag("Player") && CreatureAt(x, y) is { } other && other != mover)
            weight = Math.Max(weight, game.SwapWeight(mover, other));
        return weight;
    }
}
