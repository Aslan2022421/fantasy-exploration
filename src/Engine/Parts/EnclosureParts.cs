namespace FantasyExploration.Engine;

// 可以躲進去的東西（D8-2、T8）：躲在裡面時加減護甲與閃避（AV、DV），進出各花一個動作；
// 壞掉或搬走就自動出來（GameState.EnclosureGone）
public sealed class Enclosing : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Enter = "EnterEnclosing", Exit = "ExitEnclosing";

    public int AV { get; set; }
    public int DV { get; set; }

    public bool HandleEvent(GetActionsEvent e)
    {
        if (Parent.IsBroken || Parent.Zone != e.Game.Zone) return true;
        if (e.Game.InsideEnclosure == Parent)
            e.Add(new ObjectAction(Exit, 'X', "出來") { Reach = ObjectAction.Anywhere });
        else if (e.Game.InsideEnclosure == null && e.Game.NearbyEnclosure(Parent))
            e.Add(new ObjectAction(Enter, 'O', "進去"));
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        switch (e.Command)
        {
            case Enter: e.Game.EnterEnclosure(Parent); break;
            case Exit: e.Game.LeaveEnclosure(); break;
        }
        return true;
    }
}

// 躲在某樣東西裡面（T8）：記在裡面的人身上；記得那個東西的藍圖與所在格，執行時再找（搬走、打壞就找不到而自動出來）。
// 護甲與閃避的加減用 Effect.Shifts 跟著存檔走，出來時退回
public sealed class InsideEnclosureEffect : Effect, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public string EnclosingBlueprint { get; set; } = "";
    public int EnclosingX { get; set; }
    public int EnclosingY { get; set; }
    public int AV { get; set; }
    public int DV { get; set; }

    public override string Name => "躲在裡面";
    public override string Details => "在東西裡面，不能走動。";
    public override bool CountsDown => false;

    public override void OnApply()
    {
        Shift(Stats.AV, AV);
        Shift(Stats.DV, DV);
    }

    // 出來時把加減退回（讀檔放回來的不會呼叫 OnApply，但 Shifts 有存，Unshift 照樣退得掉）
    public override void OnRemove() => Shift(Stats.AV, 0);

    public GameObject? Find(GameState game) => game.Zone.ObjectsAt(EnclosingX, EnclosingY)
        .FirstOrDefault(o => o.Blueprint == EnclosingBlueprint && o.GetPart<Enclosing>() != null && !o.IsBroken);

    public bool Matches(GameObject o) =>
        o.Blueprint == EnclosingBlueprint && o.Zone != null && o.X == EnclosingX && o.Y == EnclosingY && o.GetPart<Enclosing>() != null;

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(Enclosing.Exit, 'X', "出來") { Reach = ObjectAction.Anywhere });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Enclosing.Exit) e.Game.LeaveEnclosure();
        return true;
    }
}
