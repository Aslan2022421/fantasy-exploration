namespace FantasyExploration.Engine;

// 世界上的每樣東西（冒險者、生物、樹、地面、屍體、樓梯）都是 GameObject（照 Qud）：
// 本身只有藍圖名稱、位置、數值表、標籤，會做什麼看掛了哪些零件
public sealed partial class GameObject
{
    private readonly List<Part> parts = new();
    // 哪種事件有哪些零件要聽，問過才記。一樣東西問過的事件只有幾種，用小陣列找比字典快，也省記憶體
    private (int Id, Part[] Parts)[] wantCache = Array.Empty<(int, Part[])>();

    public string Blueprint { get; init; } = "";
    // 編號：有人要記住它（恩怨、追殺的目標）時才給，同一個世界不重複，跟著存檔；0 是還沒給
    public int Id { get; internal set; }
    public int X { get; internal set; }
    public int Y { get; internal set; }
    public Zone? Zone { get; internal set; }
    public Dictionary<string, Statistic> Statistics { get; } = new();
    public Dictionary<string, string> Tags { get; } = new();
    public IReadOnlyList<Part> Parts => parts;

    // 最後一次受到傷害的攻擊者（Physics 從 TakeDamageEvent.Attacker 記下），死因用
    public GameObject? LastDamageAttacker { get; internal set; }

    // 最後一次傷害的標記（Damage.Deal 記下），死因用
    internal IReadOnlySet<string> LastDamageTags { get; set; } = new HashSet<string>();

    // 放在背包或身上時，直接裝著它的那個物件（不在容器裡、不在身上就是 null）；找主人、找所在位置用
    internal GameObject? Holder { get; set; }

    // 光是這一種東西的名字，不加附加特性與任何後綴；還不認得的東西是代稱（Examiner）；認識的人是他的名字（Person.Known）；掛牌連上面寫的字。要寫給玩家看的名字都從這裡來，不直接讀 Render.DisplayName
    public string PlainName => GetPart<Examiner>()?.Alias ?? (GetPart<Person>() is { Known: true } who ? who.Name : GetPart<Signboard>()?.Title) ?? GetPart<Render>()?.DisplayName ?? Blueprint;

    // 名字前面加上附加特性：「銳利、配重的鋼長劍」
    public string FullName => GetPart<ItemMods>()?.Prefix + PlainName;

    // 壞掉時名字後面加「（壞了）」（D7-3），生鏽加「（生鏽）」（D7-4）
    public bool IsBroken => HasEffect<BrokenEffect>();
    public bool IsRusted => HasEffect<RustedEffect>();
    // 壞掉或生鏽：不能裝備、功能停掉，要修（Repair）才會好
    public bool IsBusted => HasEffect<BustedEffect>();
    public string BustedText => IsBroken ? "壞了" : "生鏽了";
    public string BaseName => FullName + (IsBroken ? "（壞了）" : "") + (IsRusted ? "（生鏽）" : "") + (HasEffect<ShatteredArmorEffect>() ? "（破甲）" : "") + LiquidText;

    // 東西沾了、染了什麼，寫在名字後面；生物的寫在狀態裡，名字不變
    private string LiquidText => IsCreature ? "" : string.Concat(Effects.OfType<LiquidEffect>().Select(e => e.Name).Where(n => n != "").Select(n => $"（{n}）"));

    // 這件護甲現在的護甲值：破甲扣掉幾點，最少 0
    public int WornArmorValue => GetPart<Armor>() is { } a ? a.AV - (GetEffect<ShatteredArmorEffect>()?.Amount ?? 0) : 0;

    // 顯示名稱在 Render 零件上（照 Qud 的 DisplayName）；容器後面寫裡面的液體，火把寫剩多少，一疊後面寫「x 數量」
    public string Name => BaseName
        + (GetPart<LiquidVolume>() is { IsPool: false } v ? v.Suffix : "") + (GetPart<Torch>()?.Suffix ?? "") + (Count > 1 ? $" x{Count}" : "");

    // 這一樣東西（或裝著它的東西）在哪一區、哪一格；在背包裡就是主人站的那一格
    internal (Zone zone, int x, int y)? GroundSpot()
    {
        for (var o = this; o != null; o = o.Holder)
            if (o.Zone is { } zone) return (zone, o.X, o.Y);
        return null;
    }

    // 還沒有編號就給一個。編號只增不減，跟世界無關，讀檔後從存檔裡最大的接著給
    private static int lastId;
    internal int EnsureId() => Id != 0 ? Id : Id = Interlocked.Increment(ref lastId);
    internal static void SeenId(int id)
    {
        for (var last = Volatile.Read(ref lastId); id > last; last = Volatile.Read(ref lastId))
            if (Interlocked.CompareExchange(ref lastId, id, last) == last) return;
    }

    // 所在那一局（沿著 Holder 往上找，在區裡就是那一區的遊戲）
    internal GameState? FindGame()
    {
        for (var o = this; o != null; o = o.Holder)
            if (o.Zone?.World?.Game is { } game) return game;
        return null;
    }

    // 查看時的一句描述，寫在藍圖裡；還不認得的寫代稱的那一句。有種族的後面接那一族的外觀，礦坑接還剩幾層
    public string Description => GetPart<LairMouth>()?.Text ?? GetPart<Relic>()?.Story ?? GetPart<Monument>()?.Text ?? GetPart<Examiner>()?.AliasDescription ?? (GameObjectFactory.Has(Blueprint) ? GameObjectFactory.Get(Blueprint).Description : "") + GetPart<Signboard>()?.Look + GetPart<Species>()?.Look + GetPart<Mine>()?.Look;

    // 傷勢文字（照 Qud 的 WoundLevel）：看剩下的生命比例，不分數字；滿的完好，低於 100% 輕傷、66% 受傷、33% 重傷、15% 瀕死
    public string WoundLevel
    {
        get
        {
            if (GetStat(Stats.Hitpoints) is not { BaseValue: > 0 } hp) return "";
            var current = Math.Max(0, hp.Value);
            if (current >= hp.BaseValue) return "完好";
            if (current * 100 < hp.BaseValue * 15) return "瀕死";
            if (current * 100 < hp.BaseValue * 33) return "重傷";
            if (current * 100 < hp.BaseValue * 66) return "受傷";
            return "輕傷";
        }
    }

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

    // 屬性修正；沒有這項屬性的東西算 0
    public int StatMod(string name) => Statistics.TryGetValue(name, out var s) ? s.Modifier : 0;

    // 防禦數值（照 Qud 說明檔）：閃避值 6＋敏捷修正、心靈護甲 4＋感知修正，再加上數值表與身上裝備的加成。
    // 不會動的東西閃避值固定 −10（Qud 的 Stats.GetCombatDV），等於一定打得中
    public int ArmorValue => Stat(Stats.AV) + (GetPart<Body>()?.ArmorBonus ?? 0);
    // 昏迷、麻痺這類把正的閃避值當成 0，本來就是負的不變（Qud 的 Stun.ApplyStats）
    public int DodgeValue
    {
        get
        {
            if (!IsCreature) return -10;
            var dodge = 6 + StatMod(Stats.Agility) + Stat(Stats.DV) + (GetPart<Body>()?.DodgeBonus ?? 0);
            return dodge > 0 && Effects.Any(e => e.ZeroesDodge) ? 0 : dodge;
        }
    }
    public int MentalArmor => 4 + StatMod(Stats.Perception) + Stat(Stats.MA);

    // 負重：背包加裝備的重量；上限是力量 × 15（Qud 的 MAXIMUM_CARRIED_WEIGHT_PER_STRENGTH）再乘裝備給的倍數，超過就走不動
    public int CarriedWeight =>
        (GetPart<Inventory>()?.Objects ?? Enumerable.Empty<GameObject>())
        .Concat(GetPart<Body>()?.Equipped.Select(kv => kv.Value) ?? Enumerable.Empty<GameObject>())
        .Sum(o => o.Weight);
    public int MaxCarriedWeight => (int)(Stat(Stats.Strength) * 15 * (GetPart<Body>()?.CarryFactor ?? 1));
    public bool IsOverburdened => CarriedWeight > MaxCarriedWeight && !HasTag(TestTags.NoWeight);

    // 永久改變一項數值的基礎值。體質改變幾點，生命上限就跟著改變幾點，再加上「修正變多少 ×（等級 − 1）」；
    // 已受的傷照比例縮放，但不會因此死掉（Qud 的 Leveler.OnConstitutionChange）
    public void ChangeBase(string name, int delta)
    {
        if (GetStat(name) is not { } s) return;
        var mod = s.Modifier;
        s.BaseValue += delta;
        if (name == Stats.Constitution) ConstitutionChanged(delta, s.Modifier - mod);
    }

    // 體質變了 delta 點、修正變了 modDelta：生命上限跟著變（脫下加體質的裝備也走這裡）
    internal void ConstitutionChanged(int delta, int modDelta)
    {
        if (GetStat(Stats.Hitpoints) is not { } hp) return;
        var old = hp.BaseValue;
        hp.BaseValue = Math.Max(1, old + delta + modDelta * (Stat(Stats.Level, 1) - 1));
        if (hp.Penalty != 0 && old > 0)
            hp.Penalty = (int)Math.Min(Math.Round((double)hp.BaseValue * hp.Penalty / old, MidpointRounding.AwayFromZero), hp.BaseValue - 1);
    }

    public bool IsCreature => HasTag("Creature");
    public bool IsDead => Statistics.TryGetValue(Stats.Hitpoints, out var hp) && hp.Value <= 0;

    // 零件要聽的事件改了（例如門開關）時呼叫，下次送事件重新問 WantEvent
    public void FlushWantEventCache() 
    {
        wantCache = Array.Empty<(int, Part[])>();
        idle = null;
    }

    // 回合結束時沒有事要做：不聽那個事件、身上沒有效果、也不裝東西。一區兩千多樣東西大多是這樣，記著就不用每回合問
    private bool? idle;
    internal bool NothingAtEndOfTurn => idle ??= !WantsEvent(EndTurnEvent.TypeID) && !HasPart<Effect>() && !HasPart<Inventory>() && !HasPart<Body>();

    // 送事件給要聽的零件，照掛上的順序；有零件回傳 false 就停止，整件事算被擋下
    public bool FireEvent<T>(T e) where T : MinEvent<T>, new()
    {
        foreach (var p in Wanting(e.ID))
            if (p is IHandle<T> h && !h.HandleEvent(e))
                return false;
        return true;
    }

    public bool WantsEvent(int id) => Wanting(id).Length > 0;

    private Part[] Wanting(int id)
    {
        foreach (var (asked, known) in wantCache)
            if (asked == id) return known;
        var wanting = parts.Any(p => p.WantEvent(id)) ? parts.Where(p => p.WantEvent(id)).ToArray() : Array.Empty<Part>();
        wantCache = [.. wantCache, (id, wanting)];
        return wanting;
    }
}
