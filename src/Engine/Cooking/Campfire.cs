namespace FantasyExploration.Engine;

// 營火（照 Qud 的 Campfire）：短休、長休（怎麼煮在 Cooking，睡覺在 GameState.CampRest）、把生肉烤熟。
// 煮好收進背包的在灶台與鍋爐（Oven）；烤肉只在營火。露天的淋到雨雪會熄，變成餘燼（CampfireRemains）
public sealed class Campfire : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>, IHandle<EndTurnEvent>
{
    // LongRest 由畫面開「煮食物」的視窗，選好煮什麼才煮、吃、睡
    public const string ShortRest = "ShortRest", LongRest = "LongRest", Roast = "Roast";

    // 營火加熱同一格的生物：每回合 10% 機率 +150，體溫 600 以上不加
    public const int HeatPercent = 10, HeatAmount = 150, HeatMaxTemp = 600;

    public bool HandleEvent(EndTurnEvent e)
    {
        if (Parent.Zone is not { } zone) return true;
        if (Parent.FindGame() is { } game && game.SkyAt(zone, Parent.X, Parent.Y) is var sky && sky != Sky.Clear)
        {
            game.PutOutCamp(Parent, sky);
            return true;
        }
        foreach (var o in zone.ObjectsAt(Parent.X, Parent.Y).Where(o => o.IsCreature && !o.IsDead).ToList())
            if (Thermal.Of(o) < HeatMaxTemp && e.Rng.Next(100) < HeatPercent) Thermal.Heat(o, HeatAmount);
        return true;
    }

    // 選單先亮著的：身上有材料是長休，沒有是短休
    public bool HandleEvent(GetActionsEvent e)
    {
        if (e.Game.Player.HasPart<Fatigue>())
        {
            e.Add(new ObjectAction(ShortRest, 'S', "短休") { Use = true, Default = 10 });
            e.Add(new ObjectAction(LongRest, 'C', "長休") { Use = true, Default = Cooking.IngredientsOf(e.Game).Count > 0 ? 20 : 5 });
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
        else if (e.Command == ShortRest) e.Game.CampRest(longRest: false);
        return true;
    }
}
