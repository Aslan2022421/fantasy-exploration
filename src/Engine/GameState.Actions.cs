namespace FantasyExploration.Engine;

// 對東西做的事：問零件有哪些、把選的那一件送回去做；別人的東西；液體
public sealed partial class GameState
{
    // 冒險者能對 o 做的事（照 Qud 的 GetInventoryActionsEvent），照字母排；字母撞到就往後找沒用過的
    public List<ObjectAction> ActionsFor(GameObject o)
    {
        var e = GetActionsEvent.FromPool();
        e.Game = this;
        e.Held = Holds(o);
        o.FireEvent(e);
        var result = new List<ObjectAction>();
        foreach (var a in e.Actions)
        {
            var key = a.Key;
            while (result.Any(r => r.Key == key)) key = key == 'Z' ? 'A' : (char)(key + 1);
            result.Add(a with { Key = key });
        }
        e.Return();
        return result.OrderBy(a => a.Key).ToList();
    }

    // 空白鍵會做的那一件；不能用的東西是 null
    public ObjectAction? UseOf(GameObject o) => ActionsFor(o).Where(a => a.Use).MaxBy(a => a.Default);

    public bool Holds(GameObject o) => Bag.Objects.Contains(o) || Body.Equipped.ContainsValue(o);

    public bool InReach(GameObject o, ObjectAction a) => Holds(o) || a.Reach == ObjectAction.Anywhere
        || (o.Zone == Zone && Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y)) <= a.Reach);

    // 做一件事；做不到（太遠、已經沒有這一項）就不做
    public void Perform(GameObject o, string command)
    {
        if (PlayerDead || ActionsFor(o).FirstOrDefault(a => a.Command == command) is not { } action || !InReach(o, action)) return;
        ClearBump();
        if (action.TouchesOwned) Trespass(o);
        var e = PerformActionEvent.FromPool();
        e.Game = this;
        e.Command = command;
        o.FireEvent(e);
        var energy = e.Energy;
        e.Return();
        if (energy > 0) Spend(energy);
    }

    // ---- 別人的東西 ----

    // 動了會惹到人：有主人，而且這一區還有沒翻臉的自己人
    public bool WouldOffend(GameObject o) => o.Owner is { Length: > 0 } group && Zone.AllObjects()
        .Any(c => c.IsCreature && !c.IsDead && c.GetPart<Brain>() is { Hostile: false } b && b.Group == group);

    // 動了別人的東西（拿、打開、喝、打壞）：看得到的人向冒險者翻臉（照 Qud 的 Physics.BroadcastForHelp）
    private void Trespass(GameObject o)
    {
        if (o.Owner.Length > 0 && CallForHelp(Zone, Player.X, Player.Y, o.Owner, null) > 0) Log.Add("看到的人把你當成敵人了。");
    }

    // (x, y) 周圍 20 格內、看得到那一格、同一群而且還沒敵對的，都變成敵對；回傳有幾個
    private static int CallForHelp(Zone zone, int x, int y, string group, GameObject? caller)
    {
        var helpers = zone.AllObjects().Where(o => o != caller && o.IsCreature && !o.IsDead
            && o.GetPart<Brain>() is { Hostile: false } b && b.Group == group
            && Math.Max(Math.Abs(o.X - x), Math.Abs(o.Y - y)) <= 20 && Fov.Compute(zone, o.X, o.Y, 20)[x, y]).ToList();
        foreach (var o in helpers)
        {
            var b = o.GetPart<Brain>()!;
            b.Hostile = true;
            b.Friendly = false;
        }
        return helpers.Count;
    }

    // ---- 液體 ----

    // 喝一份：花一個動作，每種成分各自起作用
    internal void DrinkFrom(LiquidVolume from)
    {
        if (from.Empty || from.Sealed) return;
        var parts = from.Parts;
        Log.Add($"你喝了一口{from.LiquidName}。");
        from.Use(1);
        foreach (var (liquid, permille) in parts)
        {
            var e = DrankLiquidEvent.FromPool();
            e.Liquid = liquid.Name;
            e.Permille = permille;
            Player.FireEvent(e);
            e.Return();
        }
        Spend(ActionManager.ActionCost);
    }

    // 拿得到的其他容器（背包、身上、腳下與旁邊），倒與裝的時候選
    public List<GameObject> ContainersFor(LiquidVolume volume, bool source) =>
        Bag.Objects.Concat(Body.Equipped.Values)
            .Concat(from dy in Enumerable.Range(-1, 3) from dx in Enumerable.Range(-1, 3) from o in Zone.ObjectsAt(Player.X + dx, Player.Y + dy) select o)
            .Where(o => o != volume.Parent && o.GetPart<LiquidVolume>() is { Sealed: false } v && (source ? !v.Empty : !v.IsPool && v.Room > 0))
            .Distinct().ToList();

    // 從一個容器倒進另一個；不花時間
    public void PourLiquid(LiquidVolume from, LiquidVolume to, int amount)
    {
        if (PlayerDead || from.Sealed || to.Sealed || from == to) return;
        var what = from.LiquidName;
        var poured = to.Take(from, amount);
        if (poured > 0) Log.Add($"你把 {poured} 份{what}倒進{to.Parent.GetPart<Render>()?.DisplayName}。");
    }

    // 倒在地上：那一格有一灘就混進去，沒有就多一灘；不花時間
    public void PourOnGround(LiquidVolume from, int amount, (int x, int y) at)
    {
        if (PlayerDead || from.Sealed || from.Empty) return;
        var pool = Zone.ObjectsAt(at.x, at.y).Select(o => o.GetPart<LiquidVolume>()).FirstOrDefault(v => v is { IsPool: true });
        if (pool == null)
        {
            var made = GameObjectFactory.Create("Pool", rng);
            pool = made.GetPart<LiquidVolume>()!;
            Zone.Add(made, at.x, at.y);
        }
        var what = from.LiquidName;
        Log.Add($"你把 {pool.Take(from, amount)} 份{what}倒在地上。");
    }

    // 從地上那一灘裝進身上的容器：先裝已經有同樣液體的，再裝空的；花一個動作
    internal void CollectFrom(LiquidVolume pool)
    {
        var what = pool.LiquidName;
        var total = 0;
        foreach (var v in Bag.Objects.Concat(Body.Equipped.Values).Select(o => o.GetPart<LiquidVolume>())
                     .Where(v => v is { Sealed: false } && (v.Empty || v.Contents == pool.Contents)).OrderBy(v => v!.Empty).ToList())
            total += v!.Take(pool, pool.Volume);
        if (total == 0) { Log.Add("你身上沒有裝得下的容器。"); return; }
        Log.Add($"你裝了 {total} 份{what}。");
        Spend(ActionManager.ActionCost);
    }
}
