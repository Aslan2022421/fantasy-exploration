namespace FantasyExploration.Engine;

// 飢渴的警告，以及用掉一份東西
public sealed partial class GameState
{
    // 還沒跳出來的警告（標題、內容）；畫面跳完就拿掉
    public Queue<(string Title, string Text)> Warnings { get; } = new();

    // 停下自動動作，記一個要跳的視窗
    internal void Warn(string title, string text)
    {
        InterruptAuto(text.TrimEnd('！', '。'));
        Warnings.Enqueue((title, text));
    }

    // 從一疊裡用掉一個，在背包、箱子或地上都行
    internal void UseUpOne(GameObject o)
    {
        if (o.Split(1) != o) return;
        o.Holder?.GetPart<Inventory>()?.Objects.Remove(o);
        o.Zone?.Remove(o);
    }
}
