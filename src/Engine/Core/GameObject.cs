namespace FantasyExploration.Engine;

// 世界上的每樣東西（冒險者、生物、樹、地面、屍體、樓梯）都是 GameObject（照 Qud）：
// 本身只有藍圖名稱、位置、數值表、標籤，會做什麼看掛了哪些零件
public sealed class GameObject
{
    private readonly List<Part> parts = new();
    private readonly Dictionary<int, Part[]> wantCache = new();

    public string Blueprint { get; init; } = "";
    public int X { get; internal set; }
    public int Y { get; internal set; }
    public Zone? Zone { get; internal set; }
    public Dictionary<string, Statistic> Statistics { get; } = new();
    public Dictionary<string, string> Tags { get; } = new();
    public IReadOnlyList<Part> Parts => parts;

    // 顯示名稱在 Render 零件上（照 Qud 的 DisplayName）
    public string Name => GetPart<Render>()?.DisplayName ?? Blueprint;

    public T AddPart<T>(T part) where T : Part
    {
        part.Parent = this;
        parts.Add(part);
        FlushWantEventCache();
        part.Attach();
        return part;
    }

    public void RemovePart(Part part)
    {
        if (!parts.Contains(part)) return;
        part.Remove();
        parts.Remove(part);
        FlushWantEventCache();
    }

    public T? GetPart<T>() where T : Part
    {
        foreach (var p in parts)
            if (p is T t) return t;
        return null;
    }

    public bool HasPart<T>() where T : Part => GetPart<T>() != null;

    public bool HasTag(string name) => Tags.ContainsKey(name);

    public Statistic? GetStat(string name) => Statistics.GetValueOrDefault(name);

    public int Stat(string name, int fallback = 0) => Statistics.TryGetValue(name, out var s) ? s.Value : fallback;

    public bool IsCreature => HasTag("Creature");
    public bool IsDead => Statistics.TryGetValue(Stats.Hitpoints, out var hp) && hp.Value <= 0;

    // 零件要聽的事件改了（例如門開關）時呼叫，下次送事件重新問 WantEvent
    public void FlushWantEventCache() => wantCache.Clear();

    // 送事件給要聽的零件，照掛上的順序；有零件回傳 false 就停止，整件事算被擋下
    public bool FireEvent<T>(T e) where T : MinEvent<T>, new()
    {
        if (!wantCache.TryGetValue(e.ID, out var wanting))
        {
            wanting = parts.Where(p => p.WantEvent(e.ID)).ToArray();
            wantCache[e.ID] = wanting;
        }
        foreach (var p in wanting)
            if (p is IHandle<T> h && !h.HandleEvent(e))
                return false;
        return true;
    }

    public bool WantsEvent(int id) => parts.Any(p => p.WantEvent(id));
}
