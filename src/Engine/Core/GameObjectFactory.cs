using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;

namespace FantasyExploration.Engine;

// 物件工廠（照 Qud 的 GameObjectFactory）：讀 data/blueprints/*.xml，照藍圖生物件
public static class GameObjectFactory
{
    private static readonly Dictionary<string, Blueprint> Raw = new();
    private static readonly Dictionary<string, Blueprint> Flat = new();
    private static readonly ConcurrentDictionary<string, Type> PartTypes = new(PartsIn(typeof(Part).Assembly));

    private static IEnumerable<KeyValuePair<string, Type>> PartsIn(Assembly a) => a.GetTypes()
        .Where(t => t.IsSubclassOf(typeof(Part)) && !t.IsAbstract).Select(t => KeyValuePair.Create(t.Name, t));

    // 引擎以外的零件（測試用的）要先登記，才能寫在藍圖裡、存檔再讀回來
    public static void RegisterParts(Assembly a)
    {
        foreach (var (name, type) in PartsIn(a)) PartTypes.TryAdd(name, type);
    }

    public static void LoadDirectory(string dir)
    {
        foreach (var file in Directory.GetFiles(dir, "*.xml").Order())
            LoadXml(File.ReadAllText(file));
    }

    public static void LoadXml(string xml)
    {
        lock (Raw)
        {
            foreach (var bp in Blueprint.ParseXml(xml)) Raw[bp.Name] = bp;
            Flat.Clear();
            Templates.Clear();
        }
    }

    public static bool Has(string name)
    {
        lock (Raw) return Raw.ContainsKey(name);
    }

    public static Blueprint Get(string name)
    {
        lock (Raw)
        {
            if (Flat.TryGetValue(name, out var bp)) return bp;
            if (!Raw.TryGetValue(name, out var raw)) throw new KeyNotFoundException($"沒有藍圖 {name}");
            return Flat[name] = raw.Flatten(n => Raw.TryGetValue(n, out var p) ? p : throw new KeyNotFoundException($"{name} 繼承的藍圖 {n} 不存在"));
        }
    }

    public static IReadOnlyList<string> Names
    {
        get { lock (Raw) return Raw.Keys.ToList(); }
    }

    // 照藍圖生一個物件；rng 給隨機外觀之類用（生成一區時傳那一區的亂數，結果才固定），tier 是那一區的階級；
    // mods 是擲不擲附加特性（遺物不擲）
    public static GameObject Create(string name, Random? rng = null, int tier = 1, bool mods = true)
    {
        var bp = Get(name);
        var obj = new GameObject { Blueprint = name };
        foreach (var (n, a) in bp.Parts) obj.AddPart(CreatePart(n, a));
        AddMissingStats(obj);
        foreach (var kv in bp.Tags) obj.Tags[kv.Key] = kv.Value;
        if (mods) ItemMods.Roll(obj, rng ?? Random.Shared);
        foreach (var (itemName, equip, count) in bp.Items)
        {
            var item = Create(itemName, rng, tier);
            if (item.GetPart<Stacker>() is { } pile) pile.Count = Dice.Roll(count, rng ?? Random.Shared);
            var slot = equip ? Body.SlotsFor(item).FirstOrDefault(s => obj.GetPart<Body>()?.In(s.Id) == null) : null;
            if (slot != null && obj.GetPart<Body>() is { } body)
            {
                item.Holder = obj;
                body.Equipped[slot.Id] = item;
            }
            else obj.GetPart<Inventory>()?.Add(item);
        }
        var created = ObjectCreatedEvent.FromPool();
        created.Rng = rng ?? Random.Shared;
        created.Tier = tier;
        obj.FireEvent(created);
        created.Return();
        return obj;
    }

    private static readonly ConcurrentDictionary<string, GameObject> Templates = new();

    // 一種東西的顯示名稱；沒有這種藍圖就寫藍圖名
    public static string NameOf(string blueprint) => Template(blueprint)?.GetPart<Render>()?.DisplayName ?? blueprint;

    // 剛照藍圖生出來、還沒隨機變化的樣子：存檔拿來比對哪些改過。只拿來看，不能改
    internal static GameObject? Template(string name) => !Has(name) ? null : Templates.GetOrAdd(name, n =>
    {
        var bp = Get(n);
        var o = new GameObject { Blueprint = n };
        foreach (var (part, attrs) in bp.Parts) o.AddPart(CreatePart(part, attrs));
        AddMissingStats(o);
        foreach (var kv in bp.Tags) o.Tags[kv.Key] = kv.Value;
        return o;
    });

    // 照藍圖補上物件還沒有的數值（生物件時，以及讀到比較舊、少了幾項數值的存檔時）
    public static void AddMissingStats(GameObject obj)
    {
        if (!Has(obj.Blueprint)) return;
        foreach (var (n, a) in Get(obj.Blueprint).Stats)
        {
            if (obj.Statistics.ContainsKey(n)) continue;
            var s = new Statistic { Name = n };
            if (a.TryGetValue("Value", out var v)) s.BaseValue = int.Parse(v, CultureInfo.InvariantCulture);
            if (a.TryGetValue("Min", out var min)) s.Min = int.Parse(min, CultureInfo.InvariantCulture);
            if (a.TryGetValue("Max", out var max)) s.Max = int.Parse(max, CultureInfo.InvariantCulture);
            obj.Statistics[n] = s;
        }
    }

    public static Part CreatePart(string typeName, IReadOnlyDictionary<string, string> attrs)
    {
        if (!PartTypes.TryGetValue(typeName, out var t)) throw new KeyNotFoundException($"沒有零件 {typeName}");
        var part = (Part)Activator.CreateInstance(t)!;
        foreach (var (key, value) in attrs) SetProperty(part, key, value);
        return part;
    }

    // 零件的可存屬性：公開、可讀寫、型別是 int、bool、double、string 或列舉
    public static IEnumerable<PropertyInfo> SavedProperties(Type t) => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.CanRead && p.CanWrite && p.Name != nameof(Part.Parent) &&
                    (p.PropertyType == typeof(int) || p.PropertyType == typeof(bool) || p.PropertyType == typeof(double) ||
                     p.PropertyType == typeof(string) || p.PropertyType.IsEnum));

    // 每種零件的哪個屬性，查過就記著：生一區要設好幾千次
    private static readonly ConcurrentDictionary<(Type, string), PropertyInfo?> Properties = new();

    public static void SetProperty(Part part, string key, string value)
    {
        var p = Properties.GetOrAdd((part.GetType(), key), k => k.Item1.GetProperty(k.Item2))
            ?? throw new KeyNotFoundException($"零件 {part.GetType().Name} 沒有屬性 {key}");
        object v = p.PropertyType == typeof(int) ? int.Parse(value, CultureInfo.InvariantCulture)
            : p.PropertyType == typeof(bool) ? bool.Parse(value)
            : p.PropertyType == typeof(double) ? double.Parse(value, CultureInfo.InvariantCulture)
            : p.PropertyType.IsEnum ? Enum.Parse(p.PropertyType, value, ignoreCase: true)
            : value;
        p.SetValue(part, v);
    }

    public static Type PartType(string name) => PartTypes[name];
}
