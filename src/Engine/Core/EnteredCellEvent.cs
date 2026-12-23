namespace FantasyExploration.Engine;

// 生物到了新的一格之後送給牠自己（照 Qud 的 EnteredCellEvent）：走路、換位、換區都算，已經站在那一格了。
// 讀檔把東西放回原位時也會送到，那時候區還沒有接上遊戲（FindGame 是 null），要擲骰的先看有沒有 Rng
public sealed class EnteredCellEvent : MinEvent<EnteredCellEvent>
{
    public Random? Rng { get; set; }
    public override void Reset() => Rng = null;
}
