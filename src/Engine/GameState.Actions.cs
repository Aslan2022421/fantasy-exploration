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

    // 空白鍵與左鍵不直接做，打開選單讓人挑：灶台與鍋爐能做的事很多（R36）
    public static bool OpensMenu(GameObject o) => o.HasPart<Oven>();

    // 提示上寫的「用它會做什麼」；不能用的是空字串
    public string UseText(GameObject o) => UseOf(o) is not { } use ? "" : OpensMenu(o) ? "使用" : use.Text;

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
    public bool WouldOffend(GameObject o) => o.Owner is { Length: > 0 } group && Zone.Creatures
        .Any(c => c.IsCreature && !c.IsDead && !c.IsCompanion && c.GetPart<Brain>()?.Faction == group && !IsHostile(c));

    // 動了別人的東西（拿、打開、喝、打壞）：看得到的那一派的人記一筆闖入（照 Qud 的 Physics.BroadcastForHelp）
    private void Trespass(GameObject o)
    {
        if (o.Owner.Length > 0) CallForHelp(o, Player, HelpCause.Trespass, (Zone, Player.X, Player.Y));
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
            DrankEffect(liquid);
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
        if (poured > 0) Log.Add($"你把 {poured} 份{what}倒進{to.Parent.PlainName}。");
    }

    // 倒在一格：先淋到那裡的生物與東西（自己不算），其他的有一灘就混進去，沒有就多一灘；不花時間
    public void PourOnGround(LiquidVolume from, int amount, (int x, int y) at)
    {
        if (PlayerDead || from.Sealed || from.Empty) return;
        amount = Math.Min(amount, from.Volume);
        var there = Zone.ObjectsAt(at.x, at.y).Where(o => o != Player && LiquidVolume.Wets(o)).ToList();
        Log.Add($"你把 {amount} 份{from.LiquidName}倒在{Zone.CreatureAt(at.x, at.y) switch { { } c when c != Player => $"{c.Name}身上", _ => "地上" }}。");
        foreach (var o in there)
            if (amount > 0) amount -= from.Contact(o, rng, poured: true, amount: amount);
        Zone.Spill(from, amount, at.x, at.y);
    }

    // 從地上那一灘裝進身上的容器：先裝已經有同樣液體的，再裝空的；花一個動作
    internal void CollectFrom(LiquidVolume pool)
    {
        var what = pool.LiquidName;
        var total = 0;
        foreach (var v in Bag.Objects.Concat(Body.Equipped.Values).Select(o => o.GetPart<LiquidVolume>())
                     .Where(v => v is { Sealed: false } && (v.Empty || v.Contents == pool.Contents)).OrderBy(v => v!.Empty).ToList())
            total += v!.Take(pool, v.Room);
        if (total == 0) { Log.Add("你身上沒有裝得下的容器。"); return; }
        Log.Add($"你裝了 {total} 份{what}。");
        Spend(ActionManager.ActionCost);
    }
}
