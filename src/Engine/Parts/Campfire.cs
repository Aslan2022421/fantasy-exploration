namespace FantasyExploration.Engine;

// 營火（照 Qud 的 Campfire）：不用材料就能煮一餐補滿飽食，不花時間；十分之一特別好吃，多一種加成，到變餓為止。
// 冒險者不能自己生
public sealed class Campfire : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>, IHandle<EndTurnEvent>
{
    public const string Cook = "Cook", Roast = "Roast";
    public const int MealsWhileSated = 3, TastyPercent = 10;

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
        if (e.Game.Player.HasPart<Stomach>()) e.Add(new ObjectAction(Cook, 'C', "煮東西") { Use = true, Default = 10 });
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
        if (e.Command != Cook || e.Game.Player.GetPart<Stomach>() is not { } stomach) return true;
        var game = e.Game;
        if (game.ThreatNear) { game.Log.Add("附近有敵人，不能煮東西。"); return true; }
        if (stomach.FoodStage == FoodStage.Sated && stomach.CookCount >= MealsWhileSated) { game.Log.Add("你不餓，只是烤火休息。"); return true; }
        stomach.AddFood(Stomach.Max);
        var rng = game.Actions.Rng;
        if (rng.Next(100) >= TastyPercent)
        {
            stomach.CookCount++;
            game.Log.Add("你煮了一餐，吃飽了。");
            return true;
        }
        stomach.CookCount = 0;
        if (game.Player.GetEffect<MealEffect>() is { } old) game.Player.RemoveEffect(old);
        var meal = new MealEffect { Which = (MealBonus)rng.Next(Enum.GetValues<MealBonus>().Length), Duration = Effect.Indefinite, Roll = rng.Next(GameState.Attributes.Length) };
        game.Player.ApplyEffect(meal);
        game.AddLine(LogColor.Mark('G', $"你煮了一餐，特別好吃！{meal.Details}"));
        return true;
    }
}

public enum MealBonus { Hitpoints, Willpower, MoveSpeed, Speed, Attribute, Healing, ToHit }

// 特別好吃的一餐（照 Qud 的 BasicCookingEffect_*）；心靈護甲那一種我們沒有，換成意志力（自訂）。變餓時由 Stomach 拿掉
public sealed class MealEffect : Effect
{
    public MealBonus Which { get; set; }

    // 隨機一項屬性時是哪一項；生命那種記著加了多少
    public int Roll { get; set; }

    public override string Name => "好吃的一餐";
    public override bool CountsDown => false;
    public override int ToHit => Which == MealBonus.ToHit ? 1 : 0;

    public override string Details => Which switch
    {
        MealBonus.Hitpoints => $"生命上限 +{Roll}。",
        MealBonus.Willpower => "意志力 +1。",
        MealBonus.MoveSpeed => "移動速度 +6%。",
        MealBonus.Speed => "迅捷 +3%。",
        MealBonus.Attribute => $"{GameState.Attributes[Roll].Name} +1。",
        MealBonus.Healing => "自然回血快 10%。",
        _ => "命中 +1。",
    };

    private int Percent(string stat, double percent) => Math.Max(1, (int)Math.Round(Parent.Stat(stat) * percent / 100));

    public override void OnApply()
    {
        switch (Which)
        {
            case MealBonus.Hitpoints:
                // 各處拿 BaseValue 當生命上限，所以直接改它，拿掉時退回
                var hp = Parent.GetStat(Stats.Hitpoints)!;
                Roll = Math.Max(1, (int)Math.Round(hp.BaseValue * 0.1));
                hp.BaseValue += Roll;
                break;
            case MealBonus.Willpower: Shift(Stats.Willpower, 1); break;
            case MealBonus.MoveSpeed: Shift(Stats.MoveSpeed, Percent(Stats.MoveSpeed, 6)); break;
            case MealBonus.Speed: Shift(Stats.Speed, Percent(Stats.Speed, 3)); break;
            case MealBonus.Attribute: Shift(GameState.Attributes[Roll].Stat, 1); break;
        }
    }

    public override void OnRemove()
    {
        if (Which != MealBonus.Hitpoints || Parent.GetStat(Stats.Hitpoints) is not { } hp) return;
        // 多出來的生命先扣掉，活著的不會因此死掉；死活要在改上限之前看
        var alive = !Parent.IsDead;
        hp.BaseValue -= Roll;
        if (alive) hp.Penalty = Math.Clamp(hp.Penalty - Roll, 0, Math.Max(0, hp.BaseValue - 1));
    }
}
