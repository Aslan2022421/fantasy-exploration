namespace FantasyExploration.Engine;

public sealed partial class ZoneManager
{
    public const string MarketName = "市集";

    // 還沒有市集的時候就生成過的外圍區（「x.y」），維持野外，地下的樓梯才對得起來；跟著存檔走
    public HashSet<string> OldWilds { get; } = new();

    // 這個聚落有沒有市集：做買賣的村子（WorldCards 的 market）才有
    public bool HoldsMarket(int wx, int wy) => Cards?.Village(wx, wy)?.Place.Id == "market";

    // 這一區是哪個聚落的市集，不是市集就是 null。聚落在世界地圖那一格的正中央，市集是外圍的區（照 Qud 的 SixDayStilt），
    // 洞口、據點、遺跡那幾區照舊是野外。洞口還在挑的時候一律當野外，不然挑洞口會繞回來問自己
    public (int x, int y)? MarketHome(int wx, int wy)
    {
        if (pickingCaves || !Exists(wx, wy, Zone.SurfaceZ)) return null;
        var home = (x: wx / ZonesPerCell * ZonesPerCell + 1, y: wy / ZonesPerCell * ZonesPerCell + 1);
        if ((wx, wy) == home || !IsVillage(home.x, home.y) || !HoldsMarket(home.x, home.y)) return null;
        return !OldWilds.Contains($"{wx}.{wy}") && Lairs.At(wx, wy) == null && Ruins.At(wx, wy) == null && !IsVillageCave(wx, wy) ? home : null;
    }
}
