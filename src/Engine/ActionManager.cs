namespace FantasyExploration.Engine;

// 時間（照 Qud 的 ActionManager 與能量）：每一段每個生物加上自己速度那麼多的能量，
// 能量滿 1000 就輪到它動（速度 100 的一般人 10 段動一次，10 段算一回合），動作花能量（一般動作 1000，走一格＝1000 × 100 ÷ 移動速度）。
// 哪幾區在跑由呼叫的人決定（GameState.RunningZones）；停著的區，生物的能量留在原處
public sealed class ActionManager
{
    public const int ActionCost = 1000;
    public const int SegmentsPerTurn = 10;

    public long Segments { get; set; }
    public double Turns => (double)Segments / SegmentsPerTurn;

    public static int MoveCost(int moveSpeed) => ActionCost * 100 / Math.Max(1, moveSpeed);

    // 跑到冒險者的能量滿 1000 為止；途中輪到的生物由 act 決定動作，回傳花了多少能量
    public void RunUntilReady(Zone zone, GameObject player, Func<GameObject, int> act) =>
        RunUntilReady(() => new[] { zone }, player, act);

    // running 每一段問一次：這一段有哪幾區在跑
    public void RunUntilReady(Func<IReadOnlyList<Zone>> running, GameObject player, Func<GameObject, int> act)
    {
        var playerEnergy = player.GetStat(Stats.Energy)!;
        while (playerEnergy.Value < ActionCost && !player.IsDead)
        {
            Segments++;
            var actors = running().SelectMany(z => z.AllObjects()).Where(o => o.IsCreature && !o.IsDead && o.GetStat(Stats.Energy) != null).ToList();
            foreach (var a in actors) a.GetStat(Stats.Energy)!.BaseValue += a.Stat(Stats.Speed, 100);
            foreach (var a in actors)
            {
                if (a == player) continue;
                var energy = a.GetStat(Stats.Energy)!;
                while (a.Zone != null && !a.IsDead && !player.IsDead && energy.Value >= ActionCost)
                {
                    BeginAction(a);
                    energy.BaseValue -= Math.Max(1, act(a));
                }
            }
        }
        if (!player.IsDead) BeginAction(player);
    }

    // 冒險者自己趕路，不在任何一區裡跑：過 count 個動作的時間，每個動作照樣送 BeginTakeActionEvent（回復生命）
    public void PassAlone(GameObject player, int count, int cost)
    {
        Segments += (long)count * cost / Math.Max(1, player.Stat(Stats.Speed, 100));
        for (var i = 0; i < count; i++) BeginAction(player);
    }

    private static void BeginAction(GameObject actor)
    {
        var e = BeginTakeActionEvent.FromPool();
        actor.FireEvent(e);
        e.Return();
    }
}
