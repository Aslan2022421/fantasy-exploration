namespace FantasyExploration.Engine;

// 世界地圖上的一格地形（照 Qud 的 TerrainTravel）：Segments 是走過去要多久（草原 1000，數字越大越慢），
// LostPercent 是離開這一格時迷路的機率（%）
public sealed class TerrainTravel : Part
{
    public int Segments { get; set; } = 1000;
    public int LostPercent { get; set; } = 1;
}

// 據點的洞口：查看時寫是誰的、勢力怎麼樣
public sealed class LairMouth : Part
{
    public string? Text => Parent.Zone is { World: { Game: { } game } world } zone && world.Lairs.At(zone.WX, zone.WY) is { } lair ? game.LairText(lair) : null;
}

// 迷路（照 Qud 的 Effects.Lost）：不能用世界地圖，直到認出去過的地方、走進聚落、弄清楚方向，或跟人問到路。
// Visited 是迷路以來走過的區，用 | 分開
public sealed class LostEffect : Effect
{
    public const int RegainPercent = 20;

    public string Visited { get; set; } = "";

    public override string Name => "迷路";
    public override string Details => "不能用世界地圖。走回認得的地方、多走幾個沒去過的區，或跟人問路。";
    public override bool CountsDown => false;
}
