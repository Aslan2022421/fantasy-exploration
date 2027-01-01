namespace FantasyExploration.Engine;

// 能吃的東西：吃一份花一個動作，每種恢復的疲勞都一樣（Fatigue.Bite）；IllOnEat 是吃了一定生病
public sealed class Food : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Eat = "Eat";
    public const int IllTurns = 100;

    public bool IllOnEat { get; set; }

    // 在營火上烤過變成哪一種（藍圖名）；空的不能烤
    public string Roasted { get; set; } = "";

    public bool HandleEvent(GetActionsEvent e)
    {
        if (e.Game.Player.HasPart<Fatigue>())
            e.Add(new ObjectAction(Eat, 'E', "吃") { Consumes = true, TouchesOwned = true, Warning = IllOnEat ? "是生的，吃了會生病。真的要吃嗎？" : "" });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != Eat || e.Game.Player.GetPart<Fatigue>() is not { } fatigue) return true;
        GameState.RemoveOne(Parent);
        fatigue.Recover(Fatigue.Bite);
        e.Game.Log.Add($"你吃了{Parent.BaseName}。你現在{fatigue.StageName}。");
        Parent.GetPart<CookedMeal>()?.Eaten(e.Game);
        if (IllOnEat) e.Game.Player.ApplyEffect(new IllEffect { Duration = IllTurns });
        e.Energy = ActionManager.ActionCost;
        return true;
    }
}

// 切得到肉的屍體（照 Qud 的 Butcherable）：花一個動作，屍體沒了，得到一份生肉。自訂：不用技能，也不用刀
public sealed class Butcherable : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Butcher = "Butcher";
    public const int PeltPercent = 25;

    public string Meat { get; set; } = "";

    // 一次切下幾份（成年的野獸 2 份、幼崽 1 份；其他屍體 1 份）
    public int Amount { get; set; } = 1;

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(Butcher, 'B', "切肉") { Default = 20, Consumes = true, TouchesOwned = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != Butcher) return true;
        var meat = GameObjectFactory.Create(Meat, e.Game.Actions.Rng);
        if (meat.GetPart<Stacker>() is { } stack) stack.Count = Math.Max(1, Amount);
        e.Game.Log.Add($"你從{Parent.BaseName}切下{meat.BaseName}。");
        GameState.RemoveOne(Parent);
        e.Game.Stow(meat);
        // 皮：標籤 Pelt 寫在肉的藍圖上；機率照 v0.1.7 的 drops.js（沒有追蹤技能時是 25%）
        if (GameObjectFactory.Get(Meat).Tags.GetValueOrDefault("Pelt") is { } skin && e.Game.Actions.Rng!.Next(100) < PeltPercent)
        {
            var pelt = GameObjectFactory.Create(skin, e.Game.Actions.Rng);
            e.Game.Log.Add($"你剝下了{pelt.BaseName}。");
            e.Game.Stow(pelt);
        }
        if (e.Game.Player.IsOverburdened) e.Game.Log.Add("你帶的東西太重，走不動了。");
        e.Energy = ActionManager.ActionCost;
        return true;
    }
}
