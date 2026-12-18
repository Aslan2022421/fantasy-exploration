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
        new(MissileSlot, "遠程武器", "Missile"),
    };

    // Qud 每隻手各有一格遠程武器，弓要佔兩格，等於只能拿一把弓；這裡做成一格
    public const string MissileSlot = "Missile";

    public Dictionary<string, GameObject> Equipped { get; } = new();

    public GameObject? In(string slotId) => Equipped.GetValueOrDefault(slotId);

    // 這樣東西能裝備在哪些部位；不能裝備的東西沒有
    public static IEnumerable<BodySlot> SlotsFor(GameObject item)
    {
        var type = item.GetPart<Armor>()?.WornOn ?? item.GetPart<Shield>()?.WornOn
            ?? (item.HasPart<MissileWeapon>() ? "Missile" : item.HasPart<MeleeWeapon>() ? "Hand" : null);
        return Slots.Where(s => s.Type == type);
    }

    public int ArmorBonus => Equipped.Values.Sum(o => o.GetPart<Armor>()?.AV ?? 0);
    public int DodgeBonus => Equipped.Values.Sum(o => (o.GetPart<Armor>()?.DV ?? 0) + (o.GetPart<Shield>()?.DV ?? 0));

    // 還能擋的盾裡護甲值最高的
    public Shield? ReadyShield => Equipped.Values.Select(o => o.GetPart<Shield>())
        .Where(s => s is { Blocked: false }).MaxBy(s => s!.AV);

    public bool HandleEvent(BeginTakeActionEvent e)
    {
        foreach (var o in Equipped.Values)
            if (o.GetPart<Shield>() is { } s) s.Blocked = false;
        return true;
    }

    public bool HandleEvent(DeathEvent e)
    {
        if (Parent.Zone is not { } zone) return true;
        foreach (var o in Equipped.Values) zone.Add(o, Parent.X, Parent.Y);
        Equipped.Clear();
        return true;
    }
}
