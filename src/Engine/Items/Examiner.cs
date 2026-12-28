namespace FantasyExploration.Engine;

// 要認得才知道是什麼的東西（照 Qud 的 Examiner）：理解度到了 Complexity 才寫真名，不到就寫代稱。
// 理解度記在 GameState.Understanding，同一種藍圖共用；代稱是「顏色＋的＋Unknown」
public sealed class Examiner : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Examine = "Examine";

    public int Complexity { get; set; }
    public int Difficulty { get; set; }

    // 還不認得時的統稱與說明
    public string Unknown { get; set; } = "東西";
    public string UnknownDescription { get; set; } = "";

    // 拆出來、丟在半空中的東西不在任何一區，也沒有主人，從它身上找不到是哪一局，所以找到過就記著（GameObject.Copy 會帶過去）
    private GameState? game;
    internal GameState? Game
    {
        get => Parent.FindGame() is { } now ? game = now : game;
        set => game = value;
    }

    // 從一疊拆出來的那一份：跟原本的同一局
    internal void SameGameAs(Examiner other) => Game = other.Game;

    // 找不到是哪一局時當成不認得，寧可少寫也不洩漏真名
    public bool Understood => Complexity <= 0 || Game?.Understands(Parent.Blueprint) == true;

    // 不認得時的名字與說明；認得是 null
    internal string? Alias => Understood ? null : AliasIn(Game);
    internal string? AliasDescription => Understood ? null : UnknownDescription;
    internal string AliasIn(GameState? where) => where != null && Parent.GetPart<Tonic>() is { } tonic ? $"{where.BottleOf(tonic.Kind).Name}的{Unknown}" : Unknown;

    // 瓶子的顏色，認得以後也不變
    internal DfColor? BottleColor => Parent.GetPart<Tonic>() is { } tonic ? Game?.BottleOf(tonic.Kind).Color : null;

    // 別人的東西先問；弄壞了才惹到人，所以不寫 TouchesOwned
    public bool HandleEvent(GetActionsEvent e)
    {
        if (Understood) return true;
        e.Add(new ObjectAction(Examine, 'X', "檢查")
            { Warning = e.Game.WouldOffend(Parent) ? $"{Parent.PlainName}是別人的東西，檢查可能會弄壞。真的要檢查嗎？" : "" });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Examine) e.Energy = e.Game.Examine(Parent);
        return true;
    }
}
