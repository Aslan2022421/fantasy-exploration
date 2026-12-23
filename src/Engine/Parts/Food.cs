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
        e.Game.UseUpOne(Parent);
        stomach.AddWater(Thirst);
        if (Satiation == "Meal") stomach.AddFood(Stomach.Max);
        else if (Satiation == "Snack") stomach.AddFood(Stomach.SnackFood);
        e.Game.Log.Add($"你吃了{Parent.BaseName}。你現在{Stomach.NameOf(stomach.FoodStage)}、{Stomach.NameOf(stomach.WaterStage)}。");
        if (IllOnEat) e.Game.Player.ApplyEffect(new IllEffect { Duration = IllTurns });
        e.Energy = ActionManager.ActionCost;
        return true;
    }
}
