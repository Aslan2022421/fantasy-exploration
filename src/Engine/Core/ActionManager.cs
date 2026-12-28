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

    // 每次花的能量在 90%～110% 之間浮動（照 Qud 的 GameObject.UseEnergy），出手順序才不會死板。
    // VaryEnergy 關掉就不浮動，測試要算準時間時用
    public Random? Rng { get; set; }
    public bool VaryEnergy { get; set; } = true;

    public int Vary(int energy) => Rng == null || !VaryEnergy || energy <= 0 ? energy : Math.Max(1, energy * (900 + Rng.Next(0, 201)) / 1000);

    // 輪到冒險者時有沒有因為不能行動而跳過；自動動作拿來決定要不要停，看之前自己先清掉
    public bool PlayerSkipped { get; set; }

    // 冒險者不能行動，但還是一回合一回合交回去（自願睡覺：畫面要跟著跑，也要能按鍵醒來）。
    // 交回去時那一次行動的能量還沒扣，下一回合開始才扣，醒來就能馬上動
    public Func<bool>? ReturnEachTurn { get; set; }

    // 輪到冒險者、也能行動，但由不得他（恐懼逃跑）：做完那一步並回傳花多少能量；0 是由玩家決定
    public Func<int>? ForcedPlayerTurn { get; set; }

    // 每過一回合做一次，不管是在區裡跑還是自己趕路
    public Action? EachTurn { get; set; }

    public static int MoveCost(int moveSpeed) => ActionCost * 100 / Math.Max(1, moveSpeed);

    // 跑到冒險者的能量滿 1000 為止；途中輪到的生物由 act 決定動作，回傳花了多少能量
    public void RunUntilReady(Zone zone, GameObject player, Func<GameObject, int> act) =>
        RunUntilReady(() => new[] { zone }, player, act);

    // running 每一段問一次：這一段有哪幾區在跑
    public void RunUntilReady(Func<IReadOnlyList<Zone>> running, GameObject player, Func<GameObject, int> act)
    {
        var playerEnergy = player.GetStat(Stats.Energy)!;
        while (!player.IsDead)
        {
            if (playerEnergy.Value >= ActionCost)
            {
                var able = BeginAction(player);
                var forced = able && !player.IsDead ? ForcedPlayerTurn?.Invoke() ?? 0 : 0;
                if (able && forced == 0) return;
                if (!able && ReturnEachTurn?.Invoke() == true) { PlayerSkipped = true; return; }
                // 昏迷、睡著、被迫逃跑之類：跳過這次，時間繼續往前
                PlayerSkipped = true;
                playerEnergy.BaseValue -= Vary(able ? forced : ActionCost);
                continue;
            }
            Segments++;
            RunSegment(running, player, act);
        }
    }

    // 在跑的區過一段：冒險者與每個生物加能量，滿了的生物輪流動；每 10 段算一回合結束
    public void RunSegment(Func<IReadOnlyList<Zone>> running, GameObject player, Func<GameObject, int> act)
    {
        var actors = running().SelectMany(z => z.Creatures).Where(o => !o.IsDead && o.GetStat(Stats.Energy) != null).ToList();
        foreach (var a in actors) a.GetStat(Stats.Energy)!.BaseValue += a.Stat(Stats.Speed, 100);
        foreach (var a in actors)
        {
            if (a == player) continue;
            var energy = a.GetStat(Stats.Energy)!;
            while (a.Zone != null && !a.IsDead && !player.IsDead && energy.Value >= ActionCost)
            {
                var able = BeginAction(a);
                if (a.IsDead) break;
                energy.BaseValue -= Vary(able ? Math.Max(1, act(a)) : ActionCost);
            }
        }
        if (Segments % SegmentsPerTurn == 0)
            foreach (var o in running().SelectMany(z => z.AllObjects()).ToList())
                if (o.Zone != null) EndTurn(o);
        if (Segments % SegmentsPerTurn == 0) EachTurn?.Invoke();
    }

    // 一回合結束：送給這樣東西，以及它背包裡、身上的東西。沒有腦的東西（家具、物品）身上的效果在這時候倒數
    private void EndTurn(GameObject o)
    {
        if (o.NothingAtEndOfTurn) return;
        if (o.GetPart<Inventory>() is { Objects.Count: > 0 } bag)
            foreach (var item in bag.Objects.ToList()) EndTurn(item);
        if (o.GetPart<Body>() is { Equipped.Count: > 0 } body)
            foreach (var item in body.Equipped.Values.ToList()) EndTurn(item);
        if (o.WantsEvent(EndTurnEvent.TypeID))
        {
            var e = EndTurnEvent.FromPool();
            e.Rng = Rng ?? Random.Shared;
            o.FireEvent(e);
            e.Return();
        }
        if (!o.IsCreature) o.CountDownEffects();
    }

    // 冒險者自己趕路，不在任何一區裡跑：過 count 個動作的時間，每個動作照樣開始行動一次（回復生命、效果倒數），每過一回合照樣送 EndTurnEvent。
    // eachSegment 是別的區也要跟著跑的時候，每一段做的事（同伴留在地面上的那一區）
    public void PassAlone(GameObject player, int count, int cost, Action? eachSegment = null)
    {
        long start = Segments, length = (long)count * cost / Math.Max(1, player.Stat(Stats.Speed, 100));
        for (var i = 1; i <= count && !player.IsDead; i++)
        {
            BeginAction(player);
            var until = start + length * i / count;
            for (var turns = until / SegmentsPerTurn - Segments / SegmentsPerTurn; turns > 0 && !player.IsDead; turns--) EndTurn(player);
            if (eachSegment == null)
            {
                Segments = until;
                EachTurn?.Invoke();
            }
            while (Segments < until)
            {
                Segments++;
                eachSegment!();
            }
        }
    }

    // 輪到它了：效果先倒數，再讓每次輪到自己的事發生（毒、擲抵抗），最後問能不能動
    private bool BeginAction(GameObject actor)
    {
        actor.CountDownEffects();
        var start = TurnStartingEvent.FromPool();
        start.Rng = Rng ?? Random.Shared;
        actor.FireEvent(start);
        start.Return();
        if (actor.IsDead) return true;
        var e = BeginTakeActionEvent.FromPool();
        var able = actor.FireEvent(e);
        e.Return();
        return able && !actor.CannotAct;
    }
}
