namespace FantasyExploration.Engine;

// 死的時候濺得到處都是（照 Qud 的 LiquidBurst）：自己與周圍 8 格，不擋視線的各 80% 多一灘 Liquid（藍圖名）。
// Qud 還有 25% 冒出一隻鰻魚，我們沒有這種生物，不做
public sealed class LiquidBurst : Part, IHandle<DeathEvent>
{
    public const int Percent = 80;
    public string Liquid { get; set; } = "SlimePuddle";

    public bool HandleEvent(DeathEvent e)
    {
        if (Parent.Zone is not { } zone) return true;
        var rng = Parent.FindGame()?.Actions.Rng ?? Random.Shared;
        foreach (var (x, y) in GameState.Neighbors(Parent.X, Parent.Y).Append((Parent.X, Parent.Y)).ToList())
            if (!zone.BlocksSight(x, y) && rng.Next(100) < Percent) zone.PutPool(GameObjectFactory.Create(Liquid, rng), x, y, rng);
        return true;
    }
}
