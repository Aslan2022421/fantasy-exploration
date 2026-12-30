namespace FantasyExploration.Engine;

// 一杯酒：喝掉就沒了，效果跟喝一份那種液體一樣（恢復疲勞、會醉）。杯子不留下來
public sealed class Mug : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string DrinkIt = "DrinkMug";

    // 裝的是哪一種（data/liquids 的 Name）
    public string Holds { get; set; } = "Wine";

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(DrinkIt, 'D', "喝") { Consumes = true, TouchesOwned = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command != DrinkIt) return true;
        GameState.RemoveOne(Parent);
        e.Game.Log.Add($"你喝了{Parent.PlainName}。");
        e.Game.Drink(Liquid.Get(Holds), 1000);
        e.Energy = ActionManager.ActionCost;
        return true;
    }
}
