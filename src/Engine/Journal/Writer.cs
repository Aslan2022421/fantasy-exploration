namespace FantasyExploration.Engine;

// 點自己的選單裡的「寫日誌」（Adventurer 藍圖掛上）：由畫面開輸入框，寫完記進日誌的筆記頁，不花時間
public sealed class Writer : Part, IHandle<GetActionsEvent>
{
    public const string Write = "WriteJournal";

    public bool HandleEvent(GetActionsEvent e)
    {
        if (Parent == e.Game.Player) e.Add(new ObjectAction(Write, 'J', "寫日誌") { Default = 10, Reach = 0 });
        return true;
    }
}
