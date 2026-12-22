namespace FantasyExploration.Engine;

// 實體（照 Qud 的 Physics）：擋不擋路、重量、能不能撿；受傷時扣生命，生命歸零就送 DeathEvent 並離開地圖
public sealed class Physics : Part, IHandle<EnteringCellEvent>, IHandle<TakeDamageEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public bool Solid { get; set; }
    public int Weight { get; set; }
    public bool Takeable { get; set; }

    // 主人是哪一群（對到 Brain.Group）；動了他們的東西，看到的人會翻臉
    public string Owner { get; set; } = "";

    public bool HandleEvent(EnteringCellEvent e) => !Solid;

    public bool HandleEvent(TakeDamageEvent e)
    {
        var hp = Parent.GetStat(Stats.Hitpoints);
        if (hp == null || e.Damage <= 0) return true;
        if (Parent.TakesNoDamage)
        {
            e.Damage = 0;
            return true;
        }
        Parent.LastDamageAttacker = e.Attacker;
        var beforeHp = hp.Value;
        hp.Penalty += e.Damage;
        if (hp.Value > 0)
        {
            BreakIfNeeded(beforeHp);
            var took = TookDamageEvent.FromPool();
            took.Damage = e.Damage;
            Parent.FireEvent(took);
            took.Return();
            return true;
        }
        // 生命到 0：壞掉過的也一起消失（照舊）
        // 生命到 0：先問 BeforeDieEvent（S11），任何零件回傳 false 就不死，生命留 1
        var before = BeforeDieEvent.FromPool();
        before.Killer = e.Attacker;
        var dies = Parent.FireEvent(before);
        before.Return();
        if (!dies)
        {
            hp.Penalty = Math.Max(0, hp.BaseValue + hp.Bonus - 1);
            return true;
        }
        var death = DeathEvent.FromPool();
        death.Killer = e.Attacker;
        Parent.FireEvent(death);
        death.Return();
        Parent.Zone?.Remove(Parent);
        return true;
    }

    // 沒有生命的東西生命從上限四分之一以上掉到四分之一以下、還大於 0 就壞掉（D7-3）。
    // 不會壞的：生物（那是死）、牆、樹、樓梯、NoDamage（任務物品）、屍體
    private void BreakIfNeeded(int before)
    {
        if (Parent.IsCreature || Parent.TakesNoDamage || Parent.IsBroken || Parent.HasTag("Wall") || Parent.HasTag("Tree")
            || Parent.HasTag("Stairs") || Parent.HasTag("Corpse")) return;
        if (Parent.GetStat(Stats.Hitpoints) is not { } hp) return;
        var max = hp.BaseValue + hp.Bonus;
        if (max <= 0 || before * 4 <= max || hp.Value * 4 > max || hp.Value <= 0) return;
        Parent.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite });
        Parent.FindGame()?.ItemBroke(Parent);
    }

    // ---- 每樣東西都有的動作。字母、預設值照 Qud 的 InventoryActions.xml ----

    public const string Look = "Look", ShowEffects = "ShowEffects", Target = "Target", Attack = "Attack", Take = "CommandTakeObject", Equip = "CommandAutoEquipObject";
    public const string AutoPickOn = "AutoPickOn", AutoPickOff = "AutoPickOff";

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(ShowEffects, 'W', "看狀態") { Reach = ObjectAction.Anywhere });
        if (e.Held) return true;
        e.Add(new ObjectAction(Look, 'L', "查看") { Reach = ObjectAction.Anywhere });
        if (Parent != e.Game.Player && Parent.GetStat(Stats.Hitpoints) != null)
        {
            e.Add(new ObjectAction(Target, 'T', Parent == e.Game.Target ? "取消鎖定" : "鎖定目標") { Reach = ObjectAction.Anywhere });
            e.Add(new ObjectAction(Attack, 'K', "攻擊") { Default = -10 });
        }
        if (!Takeable) return true;
        e.Add(new ObjectAction(Take, 'G', "撿起") { Default = 30, TouchesOwned = true });
        if (Body.SlotsFor(Parent).Any()) e.Add(new ObjectAction(Equip, 'E', "裝備") { TouchesOwned = true });
        // 這一種東西以後要不要自動撿
        if (Parent.Category.Length > 0)
            e.Add(e.Game.AutoPicks(Parent)
                ? new ObjectAction(AutoPickOff, 'A', "不要自動撿這一種") { Reach = ObjectAction.Anywhere }
                : new ObjectAction(AutoPickOn, 'A', "自動撿這一種") { Reach = ObjectAction.Anywhere });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        switch (e.Command)
        {
            case Target: e.Game.SetTarget(Parent == e.Game.Target ? null : Parent); break;
            case Attack: e.Game.AttackObject(Parent); break;
            case Take: e.Game.PickUp(Parent); break;
            case Equip: e.Game.EquipFromGround(Parent); break;
            case AutoPickOn: e.Game.SetAutoPick(Parent, true); break;
            case AutoPickOff: e.Game.SetAutoPick(Parent, false); break;
        }
        return true;
    }
}
