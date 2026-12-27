namespace FantasyExploration.Engine;

// 可以騎的動物（G14）：右鍵可以騎上、下來；騎的時候由 GameState.Riding 讓牠跟著冒險者。
// 不能馴養、不能交易、也不能載東西，所以不是同伴、沒有背包
public sealed class Steed : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Mount = "MountSteed", Dismount = "DismountSteed";

    public bool Mounted { get; set; }

    public bool HandleEvent(GetActionsEvent e)
    {
        if (Parent.IsDead) return true;
        if (Mounted) e.Add(new ObjectAction(Dismount, 'D', "下來") { Default = 10 });
        else e.Add(new ObjectAction(Mount, 'M', "騎上") { Default = 10 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Mount) e.Energy = e.Game.Mount(Parent) ? ActionManager.ActionCost : 0;
        else if (e.Command == Dismount) e.Energy = e.Game.Dismount(Parent) ? ActionManager.ActionCost : 0;
        return true;
    }
}

// 冒險者正在騎馬：移動速度 2.25 倍（GameState.PlayerMoveSpeed；R25 世界地圖上也快 2.25 倍，帶著沒有坐騎的同伴時不加快），戰鬥沒有加成。馬死掉或下來就解除
public sealed class RidingEffect : Effect, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Dismount = Steed.Dismount;

    public RidingEffect() => Duration = Indefinite;

    public override string Name => "騎馬";
    public override string Details => "移動速度 2.25 倍；世界地圖上也快 2.25 倍，帶著沒有坐騎的同伴時不加快。戰鬥沒有加成，也不能載東西。";
    public override bool CountsDown => false;

    public bool HandleEvent(GetActionsEvent e)
    {
        if (Parent == e.Game.Player && !e.Game.OnWorldMap) e.Add(new ObjectAction(Dismount, 'D', "下馬") { Default = 10, Reach = 0 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Dismount) e.Energy = e.Game.Dismount(null) ? ActionManager.ActionCost : 0;
        return true;
    }
}
