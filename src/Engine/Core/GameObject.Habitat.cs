namespace FantasyExploration.Engine;

// 水與住在水裡、長在地上的生物，都是藍圖標籤：Water 是有水的格子（淺水走得過去，深水擋路）；
// WaterOnly 只待在有水的格子，Swims 水陸都行，兩種都進得了深水；Immobile 從不離開那一格
public sealed partial class GameObject
{
    public bool IsWater => HasTag("Water");
    public bool WaterOnly => HasTag("WaterOnly");
    public bool Swims => WaterOnly || HasTag("Swims");
    public bool Rooted => HasTag("Immobile");
}
