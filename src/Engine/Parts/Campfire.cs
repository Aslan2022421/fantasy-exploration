namespace FantasyExploration.Engine;

// 營火（照 Qud 的 Campfire）：隨便煮一餐、選材料煮（怎麼煮在 Cooking）、把生肉烤熟。冒險者不能自己生
public sealed class Campfire : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>, IHandle<EndTurnEvent>
{
    // CookWith 由畫面開視窗選材料
    public const string Cook = "Cook", CookWith = "CookWith", Roast = "Roast";

    // 營火加熱同一格的生物：每回合 10% 機率 +150，體溫 600 以上不加
    public const int HeatPercent = 10, HeatAmount = 150, HeatMaxTemp = 600;

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.Zone is not { } zone) return true;
        foreach (var o in zone.ObjectsAt(Parent.X, Parent.Y).Where(o => o.IsCreature && !o.IsDead).ToList())
            if (Thermal.Of(o) < HeatMaxTemp && e.Rng.Next(100) < HeatPercent) Thermal.Heat(o, HeatAmount);
        return true;
    }

    public bool HandleEvent(GetActionsEvent e)
    {
        if (e.Game.Player.HasPart<Stomach>())
        {
            e.Add(new ObjectAction(Cook, 'C', "隨便煮一餐") { Use = true, Default = 10 });
            // 身上有材料就先問要放什麼
            if (Cooking.IngredientsOf(e.Game).Count > 0) e.Add(new ObjectAction(CookWith, 'I', "選材料煮") { Use = true, Default = 20 });
        }
        if (RawIn(e.Game).Count > 0) e.Add(new ObjectAction(Roast, 'R', "烤肉"));
        return true;
    }

    // 背包裡可以烤的
    private static List<GameObject> RawIn(GameState game) => game.Bag.Objects.Where(o => o.GetPart<Food>() is { Roasted.Length: > 0 }).ToList();

    // 烤肉：背包裡的生肉一次全部烤熟，花一個動作（自訂）
    private static void RoastAll(PerformActionEvent e)
    {
        var game = e.Game;
        if (game.ThreatNear) { game.Log.Add("附近有敵人，不能煮東西。"); return; }
        var done = new List<string>();
        foreach (var raw in RawIn(game))
        {
            var cooked = GameObjectFactory.Create(raw.GetPart<Food>()!.Roasted, game.Actions.Rng);
            cooked.GetPart<Stacker>()!.Count = raw.Count;
            game.Bag.Objects.Remove(raw);
            done.Add(cooked.Name);
            game.Stow(cooked);
        }
        if (done.Count == 0) return;
        game.Log.Add($"你烤好了{string.Join("、", done)}。");
        e.Energy = ActionManager.ActionCost;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Roast) RoastAll(e);
        if (e.Command == Cook) Cooking.Cook(e.Game, Array.Empty<GameObject>());
        return true;
    }
}
