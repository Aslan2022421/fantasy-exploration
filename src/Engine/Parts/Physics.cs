namespace FantasyExploration.Engine;

// 實體（照 Qud 的 Physics）：擋不擋路、重量、能不能撿；受傷時扣生命，生命歸零就送 DeathEvent 並離開地圖
public sealed class Physics : Part, IHandle<EnteringCellEvent>, IHandle<TakeDamageEvent>
{
    public bool Solid { get; set; }
    public int Weight { get; set; }
    public bool Takeable { get; set; }

    public bool HandleEvent(EnteringCellEvent e) => !Solid;

    public bool HandleEvent(TakeDamageEvent e)
    {
        var hp = Parent.GetStat(Stats.Hitpoints);
        if (hp == null || e.Damage <= 0) return true;
        // 打不壞的東西（照 Qud 的 NoDamage）；看藍圖的標籤，舊存檔裡的也算
        if (GameObjectFactory.Has(Parent.Blueprint) && GameObjectFactory.Get(Parent.Blueprint).Tags.ContainsKey("NoDamage"))
        {
            e.Damage = 0;
            return true;
        }
        Parent.LastDamageAttacker = e.Attacker;
        hp.Penalty += e.Damage;
        if (hp.Value > 0)
        {
            var took = TookDamageEvent.FromPool();
            took.Damage = e.Damage;
            Parent.FireEvent(took);
            took.Return();
            return true;
        }
        var death = DeathEvent.FromPool();
        death.Killer = e.Attacker;
        Parent.FireEvent(death);
        death.Return();
        Parent.Zone?.Remove(Parent);
        return true;
    }
}
