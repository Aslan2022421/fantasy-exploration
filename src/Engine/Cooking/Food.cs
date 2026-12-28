namespace FantasyExploration.Engine;

// 能吃的東西（照 Qud 的 Food）：Satiation 是 Snack（飽食 +200）、Meal（補滿）、None（不變）；Thirst 是加多少水分；
// Gross 是噁心的，極餓才肯吃；IllOnEat 是吃了一定生病
public sealed class Food : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Eat = "Eat";
    public const int IllTurns = 100;

    public string Satiation { get; set; } = "Snack";
    public int Thirst { get; set; }
    public bool Gross { get; set; }
    public bool IllOnEat { get; set; }

    // 在營火上烤過變成哪一種（藍圖名）；空的不能烤
    public string Roasted { get; set; } = "";

    public bool HandleEvent(GetActionsEvent e)
    {
        if (e.Game.Player.HasPart<Stomach>())
            e.Add(new ObjectAction(Eat, 'E', "吃") { Consumes = true, TouchesOwned = true, Warning = IllOnEat && !Gross ? "是生的，吃了會生病。真的要吃嗎？" : "" });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != Eat || e.Game.Player.GetPart<Stomach>() is not { } stomach) return true;
        if (Gross && stomach.FoodStage != FoodStage.Famished)
        {
            e.Game.Log.Add($"你還沒餓到肯吃{Parent.BaseName}。");
            return true;
        }
        GameState.RemoveOne(Parent);
        stomach.AddWater(Thirst);
        if (Satiation == "Meal") stomach.AddFood(Stomach.Max);
        else if (Satiation == "Snack") stomach.AddFood(Stomach.SnackFood);
        e.Game.Log.Add($"你吃了{Parent.BaseName}。你現在{Stomach.NameOf(stomach.FoodStage)}、{Stomach.NameOf(stomach.WaterStage)}。");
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
        e.Energy = ActionManager.ActionCost;
        return true;
    }
}
