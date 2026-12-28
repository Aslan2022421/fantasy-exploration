namespace FantasyExploration.Engine;

// 藥水的種類。瓶子顏色照這裡的順序拿（GameState.BottleOf），新的只能加在最後
public enum TonicKind { Salve, Ubernostrum, Blaze, HulkHoney, Skulk, Rubbergum, Nectar }

// 藥水（照 Qud 的 Tonic）：用在自己或旁邊的人身上，一次一瓶。喝了會怎樣在 GameState.UsePotion
public sealed class Tonic : Part, IHandle<GetActionsEvent>, IHandle<PerformActionEvent>
{
    public const string Apply = "Apply", ApplyTo = "ApplyTo";

    public TonicKind Kind { get; set; }

    // 用在別人身上要選方向，由畫面選好再呼叫 GameState.GivePotion；世界地圖上旁邊沒有人
    public bool HandleEvent(GetActionsEvent e)
    {
        if (Parent.IsBroken) return true;
        e.Add(new ObjectAction(Apply, 'U', "使用") { Default = !e.Held ? 0 : Parent.IsImportant ? -1 : 100, Consumes = true, TouchesOwned = true });
        if (!e.Game.OnWorldMap) e.Add(new ObjectAction(ApplyTo, 'O', "用在別人身上") { Consumes = true, TouchesOwned = true });
        return true;
    }

    public bool HandleEvent(PerformActionEvent e)
    {
        if (e.Command == Apply) e.Energy = e.Game.DrinkPotion(Parent);
        return true;
    }

    // 願不願意讓人用在自己身上（照 Qud 各種藥的 GetUtilityScoreEvent）
    public bool WantedBy(GameObject o)
    {
        var (hp, max) = o.GetStat(Stats.Hitpoints) is { } s ? (s.Value, s.BaseValue) : (0, 0);
        return Kind switch
        {
            TonicKind.Salve or TonicKind.Ubernostrum => hp < max,
            TonicKind.HulkHoney => o.HasEffect<TerrifiedEffect>() || hp * 5 < max,
            TonicKind.Nectar => true,
            _ => false,
        };
    }
}
