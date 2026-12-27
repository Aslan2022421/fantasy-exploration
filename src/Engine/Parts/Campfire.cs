namespace FantasyExploration.Engine;

// 營火（照 Qud 的 Campfire）：隨便煮一餐、選材料煮（怎麼煮在 Cooking）、照食譜煮、把生肉烤熟。冒險者不能自己生。
// 灶台與鍋爐（Oven）也共用這三項煮食動作（R17），烤肉與醃製分開：烤肉只在營火、醃製只在灶台與鍋爐
public sealed class Campfire : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>, IHandle<EndTurnEvent>
{
    // CookWith 由畫面開視窗選材料，CookRecipe 由畫面開視窗選食譜（R18）
    public const string Cook = "Cook", CookWith = "CookWith", CookRecipe = "CookRecipe", Roast = "Roast";

    // 營火加熱同一格的生物：每回合 10% 機率 +150，體溫 600 以上不加
    public const int HeatPercent = 10, HeatAmount = 150, HeatMaxTemp = 600;

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.Zone is not { } zone) return true;
        foreach (var o in zone.ObjectsAt(Parent.X, Parent.Y).Where(o => o.IsCreature && !o.IsDead).ToList())
            if (Thermal.Of(o) < HeatMaxTemp && e.Rng.Next(100) < HeatPercent) Thermal.Heat(o, HeatAmount);
        return true;
    }

    // 營火、灶台、鍋爐共用的三項煮食動作：隨便煮一餐、選材料煮（身上才有材料就列）、照食譜煮。
    // 照食譜煮不論學過沒有都列（R18 選了才說還不會）；預設值比隨便煮低，走到旁邊用時仍以隨便煮為主
    public static void AddCookingActions(GameState game, GetActionsEvent e)
    {
        if (!game.Player.HasPart<Stomach>()) return;
        e.Add(new ObjectAction(Cook, 'C', "隨便煮一餐") { Use = true, Default = 10 });
        if (Cooking.IngredientsOf(game).Count > 0) e.Add(new ObjectAction(CookWith, 'I', "選材料煮") { Use = true, Default = 20 });
        e.Add(new ObjectAction(CookRecipe, 'R', "照食譜煮") { Use = true, Default = 5 });
    }

    // 煮食的動作（不含選材料煮，那個由畫面選）；回傳是不是煮食的動作
    public static bool PerformCooking(PerformActionEvent e)
    {
        if (e.Command == Cook) { Cooking.Cook(e.Game, Array.Empty<GameObject>()); return true; }
        if (e.Command == CookRecipe) { Cooking.TryCookRecipe(e.Game); return true; }
        return false;
    }

    public bool HandleEvent(GetActionsEvent e)
    {
        AddCookingActions(e.Game, e);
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
        PerformCooking(e);
        return true;
    }
}
