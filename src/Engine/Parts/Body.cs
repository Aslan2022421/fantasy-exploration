namespace FantasyExploration.Engine;

// 裝備欄的一格：Id 存檔用，Name 顯示用，Type 是物品寫的部位（兩隻手臂都是 Arm、兩隻手都是 Hand）
public sealed record BodySlot(string Id, string Name, string Type);

// 部位 → 裝備中的東西；裝上、拿下時身體跟著重算裝備給的數值，改的地方不用各自記得
public sealed class WornItems(Body body) : Dictionary<string, GameObject>
{
    public new GameObject this[string slot]
    {
        get => base[slot];
        set
        {
            base[slot] = value;
            body.RefreshGear();
        }
    }

    public new bool Remove(string slot)
    {
        if (!base.Remove(slot)) return false;
        body.RefreshGear();
        return true;
    }

    public new void Clear()
    {
        base.Clear();
        body.RefreshGear();
    }
}

// 身體（部位照 Qud 的 Humanoid）：哪個部位裝備了什麼。裝備中的東西不在背包裡
public sealed class Body : Part, IHandle<BeginTakeActionEvent>, IHandle<DeathEvent>
{
    public static readonly BodySlot[] Slots =
    {
        new("Head", "頭", "Head"), new("Face", "臉", "Face"), new("Body", "身體", "Body"), new("Back", "背", "Back"),
        new("RightArm", "右臂", "Arm"), new("LeftArm", "左臂", "Arm"),
        new("RightHand", "右手", "Hand"), new("LeftHand", "左手", "Hand"),
        new("Hands", "雙手", "Hands"), new("Feet", "腳", "Feet"),
        new(RightMissileSlot, "右手遠程", "Missile"), new(LeftMissileSlot, "左手遠程", "Missile"),
        new(ThrownSlot, "投擲武器", "Thrown"),
    };

    // 照 Qud：每隻手各有一格遠程武器，弓佔兩格（佔兩格的東西只記在其中一格，另一格靠 In 查得到）
    public const string RightMissileSlot = "RightMissile";
    public const string LeftMissileSlot = "LeftMissile";
    // 投擲武器格（S9）：任何東西都能裝在這一格；舊存檔沒有這一格，讀進來是空的
    public const string ThrownSlot = "Thrown";

    public WornItems Equipped { get; }
    public Body() => Equipped = new WornItems(this);

    // 把穿戴著、沒壞的護甲給的敏捷與抗性加起來，寫進數值表。Equipped 一變就自己算；讀檔、壞掉時另外叫一次
    internal void RefreshGear()
    {
        foreach (var (stat, _, of) in Armor.StatBonuses)
            if (Parent.GetStat(stat) is { } s) s.Gear = Worn.Where(o => !o.IsBroken).Sum(o => o.GetPart<Armor>() is { } a ? of(a) : 0);
    }

    public GameObject? In(string slotId)
    {
        if (Equipped.TryGetValue(slotId, out var item)) return item;
        return OtherSlot(slotId) is { } other && Equipped.TryGetValue(other, out var otherItem) && TakesBoth(otherItem, other) ? otherItem : null;
    }

    // 成對的另一格：左右手、左右手的遠程；其他部位沒有
    public static string? OtherSlot(string slotId) => slotId switch
    {
        "RightHand" => "LeftHand",
        "LeftHand" => "RightHand",
        RightMissileSlot => LeftMissileSlot,
        LeftMissileSlot => RightMissileSlot,
        _ => null,
    };

    // 裝在這一格時，成對的另一格也一起佔掉：弓佔兩格遠程，長矛佔兩隻手
    public static bool TakesBoth(GameObject item, string slotId) => slotId switch
    {
        "RightHand" or "LeftHand" => item.GetPart<MeleeWeapon>() is { UsesTwoSlots: true },
        RightMissileSlot or LeftMissileSlot => item.GetPart<MissileWeapon>() is { UsesTwoSlots: true },
        _ => false,
    };

    // 這樣東西能裝備在哪些部位；不能裝備的東西沒有
    public static IEnumerable<BodySlot> SlotsFor(GameObject item)
    {
        var type = item.GetPart<Armor>()?.WornOn ?? item.GetPart<Shield>()?.WornOn
            ?? (item.HasPart<MissileWeapon>() ? "Missile" : item.HasPart<MeleeWeapon>() ? "Hand" : null);
        return Slots.Where(s => s.Type == type);
    }

    // 可以手動裝備的部位：原本的部位，加上投擲武器格（任何東西都能裝在這一格，S9）
    public static IEnumerable<BodySlot> EquipSlotsFor(GameObject item) => SlotsFor(item).Append(Slots.Single(s => s.Id == ThrownSlot));

    // 穿戴著的東西；投擲武器格裡的只是準備要丟，不算
    private IEnumerable<GameObject> Worn => Equipped.Where(kv => kv.Key != ThrownSlot).Select(kv => kv.Value);

    // 壞掉的東西功能停掉（D7-3）：不算護甲值、閃避值，也不能擋
    public int ArmorBonus => Worn.Where(o => !o.IsBroken).Sum(o => o.WornArmorValue);
    public int DodgeBonus => Worn.Where(o => !o.IsBroken).Sum(o => (o.GetPart<Armor>()?.DV ?? 0) + (o.GetPart<Shield>()?.DV ?? 0));

    // 還能擋的盾裡護甲值最高的
    public Shield? ReadyShield => Worn.Where(o => !o.IsBroken).Select(o => o.GetPart<Shield>())
        .Where(s => s is { Blocked: false }).MaxBy(s => s!.AV);

    public bool HandleEvent(BeginTakeActionEvent e)
    {
        if (e.DryRun) return true;
        foreach (var o in Equipped.Values)
            if (o.GetPart<Shield>() is { } s) s.Blocked = false;
        return true;
    }

    public bool HandleEvent(DeathEvent e)
    {
        if (Parent.Zone is not { } zone) return true;
        foreach (var o in Equipped.Values) zone.Drop(o, Parent.X, Parent.Y);
        Equipped.Clear();
        return true;
    }
}
