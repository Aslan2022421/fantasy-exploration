namespace FantasyExploration.Engine;

// 可以讀的書：寫的是哪一種、哪一個（Books）。第一次讀的時候才決定，決定後不變；內容每次讀都照世界寫出來，不存全文
public sealed class Book : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Read = "ReadBook";

    // 空的是還沒讀過
    public string Kind { get; set; } = "";
    public string Subject { get; set; } = "";

    public bool HandleEvent(GetActionsEvent e)
    {
        e.Add(new ObjectAction(Read, 'R', "閱讀") { Default = 10 });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Read) e.Game.ReadBook(Parent);
        return true;
    }
}
