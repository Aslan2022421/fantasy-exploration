namespace FantasyExploration.Engine;

// 水與住在水裡、長在地上的生物，都是藍圖標籤：Water 是有水的格子；
// WaterOnly 只待在有水的格子，Swims 水陸都行，兩種在水裡都不會變慢（WaterEffect）；Immobile 從不離開那一格
public sealed partial class GameObject
{
    public bool IsWater => HasTag("Water");
    public bool WaterOnly => HasTag("WaterOnly");
    public bool Swims => WaterOnly || HasTag("Swims");
    public bool Rooted => HasTag("Immobile");
}
