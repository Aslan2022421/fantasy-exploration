namespace FantasyExploration.Engine;

// 物件照藍圖生出來之後送一次（例如隨機挑地面字）；Rng 是生成那一區用的亂數，同一個種子結果一樣
public sealed class ObjectCreatedEvent : MinEvent<ObjectCreatedEvent>
{
    public Random Rng { get; set; } = null!;

    // 要放進去的那一區是第幾階（生成表用）
    public int Tier { get; set; } = 1;

    public override void Reset()
    {
        Rng = null!;
        Tier = 1;
    }
}

// 有東西要走進某一格：送給那格裡的每個物件，擋路的回傳 false
public sealed class EnteringCellEvent : MinEvent<EnteringCellEvent>
{
    public GameObject Mover { get; set; } = null!;
    public override void Reset() => Mover = null!;
}

// 扣生命：送給被打的物件，由 Physics 扣。造成傷害請用 Damage.Deal，抗性與各種減傷在那裡先算好
public sealed class TakeDamageEvent : MinEvent<TakeDamageEvent>
{
    public GameObject Attacker { get; set; } = null!;
    public int Damage { get; set; }

    public override void Reset()
    {
        Attacker = null!;
        Damage = 0;
    }
}

// 受傷之後（還活著）：送給受傷的物件，傷害已經扣完
public sealed class TookDamageEvent : MinEvent<TookDamageEvent>
{
    public int Damage { get; set; }
    public override void Reset() => Damage = 0;
}

// 每過一回合（10 段）送一次（照 Qud 的 EndTurnEvent）：在跑的區裡每樣東西，連背包裡、身上的一起
public sealed class EndTurnEvent : MinEvent<EndTurnEvent>
{
    public Random Rng { get; set; } = null!;
    public override void Reset() => Rng = null!;
}

// 輪到這個生物行動之前送一次（照 Qud 的 BeginTakeActionEvent）；回傳 false 就跳過這次行動（昏迷、睡著），照樣花一個動作。
// DryRun 只是問「現在能不能行動」（例如說話前），不能改狀態（不累積回血、不重置盾）
public sealed class BeginTakeActionEvent : MinEvent<BeginTakeActionEvent>
{
    public bool DryRun { get; set; }
    public override void Reset() => DryRun = false;
}

// 說話之前送給對方與冒險者（T11）：零件或效果回傳 false 拒絕，Reason 寫一句原因；也可以呼叫 Reject
public sealed class CanTalkEvent : MinEvent<CanTalkEvent>
{
    public GameObject Talker { get; set; } = null!;
    public GameObject Speaker { get; set; } = null!;
    // 別名：有的地方用「對方」「冒險者」稱呼
    public GameObject Other { get => Talker; set => Talker = value; }
    public GameObject Target { get => Talker; set => Talker = value; }
    public GameObject Player { get => Speaker; set => Speaker = value; }
    public GameObject Adventurer { get => Speaker; set => Speaker = value; }
    public string Reason { get; set; } = "";

    public bool Reject(string reason)
    {
        if (Reason.Length == 0) Reason = reason;
        return false;
    }

    public override void Reset()
    {
        Talker = null!;
        Speaker = null!;
        Reason = "";
    }
}

// 生命到 0、送 DeathEvent 之前先送這個（S11，照 Qud 的 BeforeDieEvent）：零件回傳 false 就不死，生命留 1
public sealed class BeforeDieEvent : MinEvent<BeforeDieEvent>
{
    public GameObject Killer { get; set; } = null!;
    public override void Reset() => Killer = null!;
}

// 死了：送給死掉的物件（還在地圖上），讓它留下屍體之類
public sealed class DeathEvent : MinEvent<DeathEvent>
{
    public GameObject Killer { get; set; } = null!;
    public override void Reset() => Killer = null!;
}
