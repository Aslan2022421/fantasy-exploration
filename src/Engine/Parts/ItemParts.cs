namespace FantasyExploration.Engine;

// 護甲（照 Qud 的 Armor）：穿在 WornOn 那個部位時，加上護甲值與閃避值（可以是負的）
public sealed class Armor : Part
{
    public string WornOn { get; set; } = "Body";
    public int AV { get; set; }
    public int DV { get; set; }
}

// 盾（照 Qud 的 Shield）：戴著時只影響閃避值；護甲值在格擋成功的那次攻擊才加上去。
// Blocked：這次行動之後已經擋過一次，要等自己再行動才能再擋
public sealed class Shield : Part
{
    public const int BlockPercent = 25;

    public string WornOn { get; set; } = "Arm";
    public int AV { get; set; }
    public int DV { get; set; }
    public bool Blocked { get; set; }
}

// 背包：帶在身上、沒有裝備的東西。死掉時全部掉在原地
public sealed class Inventory : Part, IHandle<DeathEvent>
{
    public List<GameObject> Objects { get; } = new();

    public bool HandleEvent(DeathEvent e)
    {
        if (Parent.Zone is not { } zone) return true;
        foreach (var o in Objects) zone.Add(o, Parent.X, Parent.Y);
        Objects.Clear();
        return true;
    }
}

// 生出來時，從帶有 ItemTag 標籤的藍圖裡隨機挑一樣放進背包
public sealed class RandomItem : Part, IHandle<ObjectCreatedEvent>
{
    public string ItemTag { get; set; } = "Loot";

    public bool HandleEvent(ObjectCreatedEvent e)
    {
        var choices = GameObjectFactory.WithTag(ItemTag);
        if (choices.Count > 0 && Parent.GetPart<Inventory>() is { } bag)
            bag.Objects.Add(GameObjectFactory.Create(choices[e.Rng.Next(choices.Count)], e.Rng));
        return true;
    }
}
