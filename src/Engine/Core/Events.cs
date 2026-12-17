namespace FantasyExploration.Engine;

// 物件照藍圖生出來之後送一次（例如隨機挑地面字）；Rng 是生成那一區用的亂數，同一個種子結果一樣
public sealed class ObjectCreatedEvent : MinEvent<ObjectCreatedEvent>
{
    public Random Rng { get; set; } = null!;
    public override void Reset() => Rng = null!;
}

// 有東西要走進某一格：送給那格裡的每個物件，擋路的回傳 false
public sealed class EnteringCellEvent : MinEvent<EnteringCellEvent>
{
    public GameObject Mover { get; set; } = null!;
    public override void Reset() => Mover = null!;
}

// 受到傷害：送給被打的物件，各零件可以改 Damage（例如盔甲），最後由 Physics 扣生命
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

// 輪到這個生物行動之前送一次（照 Qud 的 BeginTakeActionEvent）
public sealed class BeginTakeActionEvent : MinEvent<BeginTakeActionEvent> { }

// 死了：送給死掉的物件（還在地圖上），讓它留下屍體之類
public sealed class DeathEvent : MinEvent<DeathEvent>
{
    public GameObject Killer { get; set; } = null!;
    public override void Reset() => Killer = null!;
}
