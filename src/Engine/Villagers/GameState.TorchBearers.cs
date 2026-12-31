namespace FantasyExploration.Engine;

// 天黑後在屋外的人手上拿一支火把，進了屋子就收起來（使用者同意）。住在聚落裡、有自己的床的才算：
// 傍晚是去旅店、回家的村民，半夜只剩守夜的衛兵。
// 簡化：只有光，身上不真的多一支火把，也不會燒完；要讓村民買火把時再換
public sealed partial class GameState
{
    internal void CarryTorches(Zone zone)
    {
        if (zone.Z != Zone.SurfaceZ) return;
        foreach (var c in zone.Creatures.Where(o => o.GetPart<Brain>() is { BedX: >= 0 }))
        {
            var needs = !Now.IsDay && !c.IsDead && !c.HasEffect<AsleepEffect>() && !VillageBuilder.Indoors(zone, c.X, c.Y);
            if (c.GetEffect<TorchInHandEffect>() is { } torch) { if (!needs) c.RemoveEffect(torch); }
            else if (needs) c.ApplyEffect(new TorchInHandEffect());
        }
    }
}

// 拿著火把：照得跟冒險者的火把一樣遠（Lighting.Compute）
public sealed class TorchInHandEffect : Effect
{
    // 火把的藍圖 Torch 照 4 格
    public const int Radius = 4;

    public TorchInHandEffect() => Duration = Indefinite;

    public override string Name => "拿著火把";
    public override bool CountsDown => false;
    public override EffectMark? Mark => new("*", DfColor.Yellow);
}
