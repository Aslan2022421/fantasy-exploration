namespace FantasyExploration.Engine;

// 樓梯：往下或往上通到同一個位置的另一層（照 Qud 的 StairsDown、StairsUp）
public sealed class StairsDown : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction("Descend", 'A', "下樓") { Reach = 0, Use = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == "Descend") e.Game.Climb(down: true);
        return true;
    }
}

public sealed class StairsUp : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction("Ascend", 'A', "上樓") { Reach = 0, Use = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == "Ascend") e.Game.Climb(down: false);
        return true;
    }
}
