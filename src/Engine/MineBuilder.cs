namespace FantasyExploration.Engine;

// 地表的礦坑：地形標籤 Mine 寫「藍圖名:權重,藍圖名:權重」
public static class MineBuilder
{
    // 用自己的亂數，不動那一區生成的亂數
    public const int Salt = 36;

    // 一區有礦坑的機率（%）：v0.1 一區平均 1 處、一區 96×96 格，照面積換算到 80×25 格是 1 ÷ 4.6（使用者定照面積換算）
    public const int Percent = 22;

    public static void Place(Zone zone, string land, Random rng)
    {
    }
}
