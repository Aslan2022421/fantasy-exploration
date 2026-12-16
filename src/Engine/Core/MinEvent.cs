namespace FantasyExploration.Engine;

// 事件（照 Qud 的 MinEvent）：每種事件一個編號；事件物件從池裡拿、用完放回，不用每次新建。
// 新增一種事件：class XxxEvent : MinEvent<XxxEvent>，欄位在 Reset 清掉
public abstract class MinEvent
{
    private static int nextId;
    protected static int NewId() => Interlocked.Increment(ref nextId);

    public abstract int ID { get; }

    // 放回池子前清掉欄位
    public virtual void Reset() { }
}

public abstract class MinEvent<T> : MinEvent where T : MinEvent<T>, new()
{
    public static readonly int TypeID = NewId();

    // 一個執行緒一個池（遊戲只有一個執行緒；測試會平行跑）
    [ThreadStatic] private static Stack<T>? pool;

    public override int ID => TypeID;

    public static T FromPool()
    {
        pool ??= new Stack<T>();
        return pool.Count > 0 ? pool.Pop() : new T();
    }

    public void Return()
    {
        Reset();
        (pool ??= new Stack<T>()).Push((T)this);
    }
}

// 零件實作這個介面就處理那種事件；回傳 false 表示擋下這件事，後面的零件不再收到
public interface IHandle<in T> where T : MinEvent
{
    bool HandleEvent(T e);
}
