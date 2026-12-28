namespace FantasyExploration.Engine;

// 噴孢子（照本機 Qud 2.0.213 的 XRL.World.Parts.Mutation.SporePuffer）：每次輪到自己，旁邊 8 格有不友好的生物（中立的也算）就噴，
// 8 格各放一團濃度 100 的孢子，有牆的那一格也放；噴完 21～26 次行動之後才能再噴。除了噴什麼都不做，不打人（GameState.Act）
public sealed class SporePuffer : Part, IHandle<TurnStartingEvent>
{
    // 噴出來的濃度（Gas 的預設值）、隔多久
    public const int Density = 100, Rest = 20;

    // 旁邊那一圈的難走程度，對不友好的（GetAdjacentNavigationWeightEvent）
    public const int WeightBeside = 97;

    public string Cloud { get; set; } = "SporeCloud";

    // 還要幾次行動才能再噴
    public int Cooldown { get; set; }

    // 在 TurnStartingEvent 做，昏迷時照樣噴：Qud 先問零件，才問讓牠不能動的效果
    public bool HandleEvent(TurnStartingEvent e)
    {
        if (Cooldown > 0 && --Cooldown > 0) return true;
        if (Parent.Zone is not { World.Game: { } game } zone) return true;
        var around = GameState.Neighbors(Parent.X, Parent.Y).ToList();
        if (!around.Any(p => zone.CreatureAt(p.x, p.y) is { } o && game.AttitudeOf(Parent, o) != Attitude.Friendly)) return true;
        // 照 Qud 先放下才上色，所以不跟還沒散掉的併在一起
        foreach (var (x, y) in around)
            Gas.Release(Cloud, zone, x, y, Density, Parent.EnsureId(), Parent.GetPart<Render>()!.Color, e.Rng);
        Cooldown = Rest + e.Rng.Next(1, 7);
        return true;
    }
}
