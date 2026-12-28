namespace FantasyExploration.Engine;

// 蛛網（G6）：只是記號，踩到會黏住（GameState.SteppedOnWeb）、掙脫後破掉（StuckEffect.Struggle）。
// 蜘蛛有標籤 WebWalker，踩到不會黏；蜘蛛不會吐絲
public sealed class Web : Part
{
    public const int StuckTurns = 12, SaveTarget = 15;
}
