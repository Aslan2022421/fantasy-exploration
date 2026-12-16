using System.Collections.Concurrent;
using System.Reflection;

namespace FantasyExploration.Engine;

// 零件（照 Qud 的 IPart）：掛在物件上，決定物件會做什麼。
// 藍圖用類別名稱掛零件（<part Name="Physics" Solid="true" />），屬性名稱就是 XML 的屬性名稱；
// 可以公開讀寫的屬性（int、bool、double、string、DfColor）會被存檔
public abstract class Part
{
    private static readonly ConcurrentDictionary<Type, HashSet<int>> Handled = new();

    public GameObject Parent { get; internal set; } = null!;

    // 零件要聽哪些事件。預設：實作了 IHandle<那種事件> 就要聽；要看狀態決定的零件自己覆寫，
    // 狀態改變時呼叫 Parent.FlushWantEventCache()
    public virtual bool WantEvent(int id) => HandledIds(GetType()).Contains(id);

    // 掛上物件之後、拔掉之前
    public virtual void Attach() { }
    public virtual void Remove() { }

    private static HashSet<int> HandledIds(Type t) => Handled.GetOrAdd(t, type =>
        type.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IHandle<>))
            .Select(i => (int)i.GetGenericArguments()[0]
                .GetField("TypeID", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)!.GetValue(null)!)
            .ToHashSet());
}
