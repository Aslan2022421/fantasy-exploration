using System.Globalization;

namespace FantasyExploration.Engine;

// 一疊東西（照 Qud 的 Stacker）：完全一樣的合成一疊，要用其中一個時再拆出來；以及重量、價值、主人
public sealed partial class GameObject
{
    // 這一疊有幾個；不能堆的東西是 1
    public int Count => GetPart<Stacker>()?.Count ?? 1;

    // 整疊的重量，容器連裡面的東西（一層一層加）與液體一起算（T5）。附加特性讓一個變輕，整疊加總後才捨去小數
    public int Weight => WeightFor(Count);

    public int WeightFor(int count)
    {
        if (count <= 0) return 0;
        var own = (GetPart<Physics>()?.Pounds(count) ?? 0) * (GetPart<ItemMods>()?.WeightFactor ?? 1);
        var liquid = GetPart<LiquidVolume>()?.Weight ?? 0;
        var contents = GetPart<Inventory>()?.Objects.Sum(o => o.Weight) ?? 0;
        return (int)(own + liquid + contents);
    }

    // 家具（T5）：有容器或門的那些（箱子、桌子、門），自動撿一律略過；藍圖標 Furniture 的也算
    public bool IsFurniture => BlueprintTag("Furniture") != null || HasPart<Container>() || HasPart<Door>();

    // 一個值多少（照 Qud 的 ValueEach：沒寫是 0.01），乘上附加特性的倍率，容器加上裡面液體的價；壞掉、生鏽各剩 1%（D7-3、D7-4）
    public double ValueEach
    {
        get
        {
            var v = (GetPart<Commerce>()?.Value ?? 0.01) * (GetPart<ItemMods>()?.ValueFactor ?? 1) + (GetPart<LiquidVolume>()?.Value ?? 0);
            return v * (IsBroken ? 0.01 : 1) * (IsRusted ? 0.01 : 1);
        }
    }
    public double Value => ValueEach * Count;

    // 物品分類（近戰武器、護甲……），寫在藍圖的標籤 Category
    public string Category => BlueprintTag("Category") ?? "";

    // 主人是哪一派（對到 Brain.Faction）；空字串是沒有主人
    public string Owner => GetPart<Physics>()?.Owner ?? "";

    // 重要的東西：用掉、切掉前要先問，自動動作會略過（照 Qud 的 IsImportant）
    public bool IsImportant => HasTag("Important") || HasTag("Quest") || HasTag("Stairs");

    // 藍圖上的標籤：讀藍圖而不是物件，標籤改過的東西也算
    public string? BlueprintTag(string tag) =>
        GameObjectFactory.Has(Blueprint) ? GameObjectFactory.Get(Blueprint).Tags.GetValueOrDefault(tag) : null;

    // 開店的人（藍圖標籤 Merchant）：商人與各種工匠。身上有東西能換的村民不算
    public bool IsTrader => BlueprintTag("Merchant") != null;

    // 打不壞的東西（照 Qud 的 NoDamage）
    public bool TakesNoDamage => BlueprintTag("NoDamage") != null;

    // 同一種、每個零件與數值都一樣，才能合成一疊
    public bool SameAs(GameObject o)
    {
        if (Blueprint != o.Blueprint || parts.Count != o.parts.Count || Statistics.Count != o.Statistics.Count) return false;
        if (!Tags.OrderBy(t => t.Key).SequenceEqual(o.Tags.OrderBy(t => t.Key))) return false;
        if (Statistics.Values.Any(s => !(o.GetStat(s.Name) is { } t && (s.BaseValue, s.Bonus, s.Penalty) == (t.BaseValue, t.Bonus, t.Penalty)))) return false;
        // 不看零件的順序：後來才加上的零件排在最後面
        foreach (var a in parts)
        {
            if (o.parts.FirstOrDefault(p => p.GetType() == a.GetType()) is not { } b) return false;
            if (a is Stacker) continue;
            if (a is Inventory { Objects.Count: > 0 } || b is Inventory { Objects.Count: > 0 } || a is Body { Equipped.Count: > 0 } || b is Body { Equipped.Count: > 0 }) return false;
            if (GameObjectFactory.SavedProperties(a.GetType()).Any(p => !Equals(p.GetValue(a), p.GetValue(b)))) return false;
        }
        return true;
    }

    // 併進 others 裡同樣的那一疊；併了就回傳那一疊（自己不要再用），沒有一樣的就回傳 null
    internal GameObject? MergeInto(IEnumerable<GameObject> others)
    {
        if (GetPart<Stacker>() is not { } mine) return null;
        foreach (var o in others)
        {
            if (o == this || o.GetPart<Stacker>() is not { } pile || !SameAs(o)) continue;
            pile.Count += mine.Count;
            return o;
        }
        return null;
    }

    // 從這一疊拆出 count 個，回傳拆出來的那一疊（還不在任何地方）；拆的是整疊就回傳自己
    public GameObject Split(int count)
    {
        if (GetPart<Stacker>() is not { } pile || count >= pile.Count) return this;
        var taken = Copy();
        taken.GetPart<Stacker>()!.Count = Math.Max(1, count);
        pile.Count -= Math.Max(1, count);
        LiquidEffect.Divide(taken, this);
        return taken;
    }

    // 地上的一疊被打中時只有一個受傷：其他的拆到旁邊另成一疊（Qud 的 SplitFromStack）
    internal void SplitForDamage()
    {
        if (Zone is not { } zone || GetPart<Stacker>() is not { Count: > 1 } pile) return;
        zone.Add(Split(pile.Count - 1), X, Y);
    }

    private GameObject Copy()
    {
        var o = new GameObject { Blueprint = Blueprint };
        foreach (var p in parts)
            o.AddPart(GameObjectFactory.CreatePart(p.GetType().Name, GameObjectFactory.SavedProperties(p.GetType())
                .ToDictionary(q => q.Name, q => Convert.ToString(q.GetValue(p), CultureInfo.InvariantCulture) ?? "")));
        foreach (var (name, s) in Statistics) o.Statistics[name] = s.Clone();
        foreach (var (name, value) in Tags) o.Tags[name] = value;
        // 拆出來的那一份哪裡都不在，要帶著是哪一局，才知道認不認得
        if (GetPart<Examiner>() is { } known) o.GetPart<Examiner>()!.SameGameAs(known);
        return o;
    }
}
