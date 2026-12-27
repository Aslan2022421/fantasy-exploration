namespace FantasyExploration.Engine;

// 所有生物都用行走，裝備與狀態對移動速度的修正照常計算。
public static class Gait
{
    public static int WalkSpeed(GameObject creature) => creature.Stat(Stats.MoveSpeed, 100);
}
