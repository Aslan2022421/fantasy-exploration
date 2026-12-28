namespace FantasyExploration.Engine;

// 酒（G3）：葡萄酒與蘋果酒喝多了會醉。80 回合內連續喝才累加；超過 2×體質修正（至少 1）杯就亂一次，杯數歸零。
// 亂：5d5 回合的混亂（閃避值、心靈護甲 -1，感知、智力、魅力 -3）。冒險者第一次喝酒時才加上這個零件，舊存檔不用轉換
public sealed class Alcohol : Part
{
    public const int Window = 80, TurnsDice = 5, MentalPenalty = 3;

    public int Servings { get; set; }
    public int LastTurn { get; set; } = -Window - 1;

    public int Limit => Math.Max(1, 2 * Parent.StatMod(Stats.Constitution));

    public void Sip(GameState game)
    {
        var turn = (int)game.Actions.Turns;
        Servings = turn - LastTurn < Window ? Servings + 1 : 1;
        LastTurn = turn;
        if (Servings <= Limit) return;
        Servings = 0;
        Parent.ApplyEffect(new ConfusedEffect { Duration = Dice.Roll($"{TurnsDice}d{TurnsDice}", game.Actions.Rng ?? Random.Shared), Level = 1, MentalPenalty = MentalPenalty });
    }
}
