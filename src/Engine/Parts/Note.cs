namespace FantasyExploration.Engine;

// 物品上的筆記（D7-16、T6）：文字存在零件上，跟著存檔走；有筆記的東西不跟沒筆記的併成一疊
public sealed class Note : Part
{
    public string Text { get; set; } = "";
}
