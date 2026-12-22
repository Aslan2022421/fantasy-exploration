namespace FantasyExploration.Engine;

// 裝備欄的一格：Id 存檔用，Name 顯示用，Type 是物品寫的部位（兩隻手臂都是 Arm、兩隻手都是 Hand）
public sealed record BodySlot(string Id, string Name, string Type);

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

    public Dictionary<string, GameObject> Equipped { get; } = new();

    public GameObject? In(string slotId)
    {
        if (Equipped.TryGetValue(slotId, out var item)) return item;
        if (slotId != RightMissileSlot && slotId != LeftMissileSlot) return null;
        var other = slotId == RightMissileSlot ? LeftMissileSlot : RightMissileSlot;
        return Equipped.TryGetValue(other, out var otherItem) && otherItem.GetPart<MissileWeapon>() is { UsesTwoSlots: true } ? otherItem : null;
    }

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
    public int ArmorBonus => Worn.Where(o => !o.IsBroken).Sum(o => o.GetPart<Armor>()?.AV ?? 0);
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
