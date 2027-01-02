namespace FantasyExploration.Engine;

// 實體（照 Qud 的 Physics）：擋不擋路、重量、能不能撿；受傷時扣生命，生命歸零就送 DeathEvent 並離開地圖
public sealed class Physics : Part, IHandle<EnteringCellEvent>, IHandle<TakeDamageEvent>, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public bool Solid { get; set; }
    public int Weight { get; set; }
    // 細小物品湊滿一捆才算重。
    public int PerPound { get; set; } = 1;
    public double Pounds(int count) => (double)Weight * count / PerPound;
    public bool Takeable { get; set; }

    // 主人是哪一派（對到 Brain.Faction）；動了他們的東西，看到的人會翻臉
    public string Owner { get; set; } = "";

    // 深水的 Solid 只管放東西、生成時避開；生物都游得過去
    public bool HandleEvent(EnteringCellEvent e) => !Solid || (Parent.IsWater && e.Mover.IsCreature);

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
        // 生命到 0：先問 BeforeDieEvent（S11），任何零件回傳 false 就不死，生命留 1
        var before = BeforeDieEvent.FromPool();
        before.Killer = e.Attacker;
        var dies = !Parent.HasTag(TestTags.NoDeath) && Parent.FireEvent(before);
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
    // 不會壞的：生物（那是死）、牆、樹、樓梯、NoDamage（任務物品）、屍體、NoBreak（蛛網）
    private void BreakIfNeeded(int before)
    {
        if (Parent.IsCreature || Parent.TakesNoDamage || Parent.IsBroken || Parent.HasTag("Wall") || Parent.HasTag("Tree")
            || Parent.HasTag("Stairs") || Parent.HasTag("Corpse") || Parent.HasTag("NoBreak")) return;
        if (Parent.GetStat(Stats.Hitpoints) is not { } hp) return;
        var max = hp.BaseValue + hp.Bonus;
        if (max <= 0 || before * 4 <= max || hp.Value * 4 > max || hp.Value <= 0) return;
        if (!Parent.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite })) return;
        Parent.Holder?.GetPart<Body>()?.RefreshGear();
        Parent.FindGame()?.ItemBroke(Parent);
    }

    // ---- 每樣東西都有的動作。字母、預設值照 Qud 的 InventoryActions.xml ----

    public const string Look = "Look", ShowEffects = "ShowEffects", Target = "Target", Attack = "Attack", Take = "CommandTakeObject", Equip = "CommandAutoEquipObject";
    public const string TakeApart = "Disassemble", TakeApartAll = "DisassembleAll";
    public const string AutoPickOn = "AutoPickOn", AutoPickOff = "AutoPickOff";
    // 物品小動作（T6）：標記重要、寫筆記、刪除筆記；從背包直接裝備在指定部位用 EquipAtPrefix + 部位編號
    public const string MarkImportant = "MarkImportant", UnmarkImportant = "UnmarkImportant";
    public const string WriteNote = "WriteNote", DeleteNote = "DeleteNote", EquipAtPrefix = "EquipAt:";

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(ShowEffects, 'W', "看狀態") { Reach = ObjectAction.Anywhere });
        // 拆解：做得出來的裝備才拆得開；穿在身上的先問（照 Qud 的 TinkerItem.ConfirmBeforeDisassembling）
        if (Recipes.ToTakeApart(Parent) != null)
        {
            var warning = e.Game.Body.Equipped.ContainsValue(Parent) ? $"{Parent.BaseName}還穿戴在身上。真的要拆嗎？" : "";
            e.Add(new ObjectAction(TakeApart, 'M', "拆解") { Default = -1, Consumes = true, TouchesOwned = true, Warning = warning });
            if (Parent.Count > 1) e.Add(new ObjectAction(TakeApartAll, 'M', "全部拆解") { Default = -1, Consumes = true, TouchesOwned = true });
        }
        // 物品小動作（T6）：只給自己身上的東西（照 Qud）
        if (e.Held)
        {
            e.Add(Parent.HasTag("Important")
                ? new ObjectAction(UnmarkImportant, 'I', "取消重要")
                : new ObjectAction(MarkImportant, 'I', "標記重要"));
            e.Add(new ObjectAction(WriteNote, 'N', "寫筆記"));
            if (Parent.GetPart<Note>() is { Text.Length: > 0 }) e.Add(new ObjectAction(DeleteNote, 'N', "刪除筆記"));
        }
        if (e.Held)
        {
            // 背包裡的東西：列出能裝在哪個部位（T6；物品欄自己也有這幾列，畫面會把這些命令濾掉）
            if (e.Game.Bag.Objects.Contains(Parent))
                foreach (var slot in Body.EquipSlotsFor(Parent))
                    e.Add(new ObjectAction(EquipAtPrefix + slot.Id, 'E', $"裝備在{slot.Name}"));
            return true;
        }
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
        if (e.Command.StartsWith(EquipAtPrefix))
        {
            var id = e.Command[EquipAtPrefix.Length..];
            if (Body.Slots.FirstOrDefault(s => s.Id == id) is { } slot) e.Game.Equip(Parent, slot);
            return true;
        }
        switch (e.Command)
        {
            case Target when Parent == e.Game.Target: e.Game.SetTarget(null); e.Game.CallOff(Parent); break;
            case Target: e.Game.SetTarget(Parent); break;
            case Attack: e.Game.AttackObject(Parent); break;
            case Take: e.Game.PickUp(Parent); break;
            case Equip: e.Game.EquipFromGround(Parent); break;
            case TakeApart: e.Game.TakeApart(Parent); break;
            case TakeApartAll: e.Game.TakeApartAll(Parent); break;
            case AutoPickOn: e.Game.SetAutoPick(Parent, true); break;
            case AutoPickOff: e.Game.SetAutoPick(Parent, false); break;
            case MarkImportant: e.Game.SetImportant(Parent, true); break;
            case UnmarkImportant: e.Game.SetImportant(Parent, false); break;
            case DeleteNote: e.Game.DeleteNote(Parent); break;
        }
        return true;
    }
}
