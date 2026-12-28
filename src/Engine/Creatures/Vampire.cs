namespace FantasyExploration.Engine;

// 吸血鬼（G12）：喝了吸血鬼的血就變成吸血鬼，沒有解藥。力量、敏捷、體質各加 16（一般人的兩倍），
// 不會餓、不會渴，也不用睡（這款遊戲的冒險者本來就沒有非睡不可的機制，所以這裡只停掉飲食）。
// R25：變成吸血鬼之後力量、敏捷、體質不能再成長（升級與屬性點都不加；照 DF 的 NO_PHYS_ATT_GAIN）
public sealed class VampireEffect : Effect
{
    public const int StatBonus = 16;

    public override string Name => "吸血鬼";
    public override string Details => "力量、敏捷、體質 +16 且不再成長，不會餓也不會渴，不用睡覺。沒有解藥。";
    public override EffectKind Kind => EffectKind.Metabolic;
    public override bool CountsDown => false;
    public override string StartText => "變成吸血鬼了！";

    public override void OnApply()
    {
        Shift(Stats.Strength, StatBonus);
        Shift(Stats.Agility, StatBonus);
        Shift(Stats.Constitution, StatBonus);
    }
}
