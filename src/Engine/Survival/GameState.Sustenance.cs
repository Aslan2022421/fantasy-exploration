namespace FantasyExploration.Engine;

// 太累之類的警告
public sealed partial class GameState
{
    // 還沒跳出來的警告（標題、內容）；畫面跳完就拿掉
    public Queue<(string Title, string Text)> Warnings { get; } = new();

    // 畫面拿最前面的那一則去顯示
    public (string Title, string Text) TakeWarning() => Warnings.Dequeue();

    // 停下自動動作，記一個要跳的視窗
    internal void Warn(string title, string text)
    {
        InterruptAuto(text.TrimEnd('！', '。'));
        Warnings.Enqueue((title, text));
    }
}
