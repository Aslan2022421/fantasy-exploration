namespace FantasyExploration.Engine;

// 對一樣東西能做的一件事（照 Qud 的 InventoryActions）：
//   Command 是做的時候送給它的名字，同名的只留一個；Key 是選單上的字母；Default 最高的一開始亮著；
//   Reach 是最遠隔幾格做得到（太遠的照樣列出，選了才說做不到）；
//   Use 是空白鍵與左鍵會直接做的（同一樣東西取 Default 最高的）；
//   Consumes 是會用掉或切掉它，它是重要的東西時先問；TouchesOwned 是動到別人的東西要先問；
//   Warning 不是空的就先拿這句話問一次
public sealed record ObjectAction(string Command, char Key, string Text)
{
    public const int Anywhere = int.MaxValue;

    public int Default { get; init; }
    public int Reach { get; init; } = 1;
    public bool Use { get; init; }
    public bool Consumes { get; init; }
    public bool TouchesOwned { get; init; }
    public string Warning { get; init; } = "";
}

// 收集一樣東西能做的事：送給它自己，每個零件各自呼叫 Add。Held 是它在冒險者的背包或身上
public sealed class GetActionsEvent : MinEvent<GetActionsEvent>
{
    public GameState Game { get; set; } = null!;
    public bool Held { get; set; }
    public List<ObjectAction> Actions { get; private set; } = new();

    public void Add(ObjectAction action)
    {
        if (Actions.All(a => a.Command != action.Command)) Actions.Add(action);
    }

    public override void Reset()
    {
        Game = null!;
        Held = false;
        Actions = new();
    }
}

// 選了一件事：送給那樣東西，做它的零件處理。要花時間就把能量寫進 Energy；
// 自己會花時間的（例如呼叫 GameState.PickUp）不用寫
public sealed class PerformActionEvent : MinEvent<PerformActionEvent>
{
    public GameState Game { get; set; } = null!;
    public string Command { get; set; } = "";
    public int Energy { get; set; }

    public override void Reset()
    {
        Game = null!;
        Command = "";
        Energy = 0;
    }
}
