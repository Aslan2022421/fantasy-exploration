namespace FantasyExploration.Engine;

// 冒險者在哪個聚落、那裡有誰
public sealed partial class GameState
{
    // 冒險者在哪個聚落，就是它中心那一區（郊外與市集也算那個聚落的）；野外就是這一區自己
    internal Zone Town => !Zone.IsWorldMap && World.SettlementAt(Zone.WX, Zone.WY) is { } s ? World.GetZone(s.Home.x, s.Home.y, Zone.SurfaceZ) : Zone;

    public bool InSettlement => !Zone.IsWorldMap && World.SettlementAt(Zone.WX, Zone.WY) != null;

    internal static GameObject? ElderOf(Zone zone) => zone.Creatures.FirstOrDefault(o => !o.IsDead && !o.IsCompanion && o.GetPart<Talker>() is { QuestGiver: true });

    // 做東西的人：鐵匠、木匠、皮匠
    public static bool IsMaker(GameObject o) => o.Blueprint is "Blacksmith" or "Carpenter" or "Tanner";
}
