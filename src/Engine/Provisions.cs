namespace FantasyExploration.Engine;

// 水和火放在哪：有田的區域一口井（自訂），哥布林隊伍旁邊可能有營火，野外照地形有水池。
// 都用自己的亂數，不影響同一區其他東西
public static class Provisions
{
    private const int Salt = 11;

    // 一隊哥布林旁邊有點著的營火的機率（Qud 的 SnapjawParty：25% 附環境物，一半是點著的）
    private const int CampPercent = 12, PartySize = 4;

    public static void Place(ZoneManager zm, Zone zone)
    {
        var rng = new Random(zm.ZoneSeed(zone.WX, zone.WY, zone.Z, Salt));
        if (zone.Z == Zone.SurfaceZ)
        {
            if (zm.HasHouses(zone.WX, zone.WY)) return;
            if (zm.SettlementAt(zone.WX, zone.WY) != null)
            {
                var field = zone.AllObjects().Where(o => o.HasTag("Field")).ToList();
                if (field.Count > 0) PlaceWell(zone, field, rng);
            }
        }
        var goblins = zone.Creatures.Where(o => o.Blueprint == "Goblin").ToList();
        for (var party = (goblins.Count + PartySize - 1) / PartySize; party > 0; party--)
            if (rng.Next(100) < CampPercent && goblins[rng.Next(goblins.Count)] is { } near) PutNear(zone, "Campfire", near.X, near.Y, rng);
        if (zone.Z != Zone.SurfaceZ) return;
        // 地形的標籤：Pools 幾灘、PoolPercent 有沒有的機率、PoolKind 哪一種
        var land = zm.TerrainAt(zone.WX, zone.WY);
        if (rng.Next(100) >= Terrains.Number(land, "PoolPercent")) return;
        for (var n = Dice.Roll(Terrains.Tag(land, "Pools", "1"), rng); n > 0; n--)
            PutNear(zone, Terrains.Tag(land, "PoolKind"), rng.Next(2, Zone.Width - 2), rng.Next(2, Zone.Height - 2), rng);
    }

    // 從田邊找乾地，留出繞井的空間，不堵住狹道。
    private static void PlaceWell(Zone zone, List<GameObject> field, Random rng)
    {
        var edge = field.SelectMany(o => GameState.Neighbors(o.X, o.Y)).Distinct();
        bool Clear(int x, int y) => zone.ObjectsAt(x, y).All(o => !o.IsWater && o.GetPart<Physics>()?.Solid != true);
        bool Free(int x, int y) => x > 0 && x < Zone.Width - 1 && y > 0 && y < Zone.Height - 1
            && zone.ObjectsAt(x, y).All(o => o.HasTag("Floor") && !o.IsWater && !o.HasTag("Road") && o.Blueprint != "WoodFloor")
            && GameState.Neighbors(x, y).All(n => Clear(n.x, n.y) && !zone.ObjectsAt(n.x, n.y).Any(o => o.HasPart<Door>() || o.HasTag("Stairs")));
        var first = field[0];
        foreach (var (x, y) in edge.Concat(GameState.Around(first.X, first.Y)))
            if (Free(x, y))
            {
                zone.Add(GameObjectFactory.Create("Well", rng), x, y);
                return;
            }
    }

    // 放在 (x, y) 或最近的空格：只有地面，不在門口與樓梯旁邊，擋路的東西才不會塞住路
    private static void PutNear(Zone zone, string blueprint, int x, int y, Random rng)
    {
        bool Free(int cx, int cy) => zone.ObjectsAt(cx, cy).All(o => o.HasTag("Floor") && !o.IsWater && !o.HasTag("Road"));
        var spot = (from cx in Enumerable.Range(1, Zone.Width - 2) from cy in Enumerable.Range(1, Zone.Height - 2)
            where Free(cx, cy) && !zone.ObjectsAt(cx, cy).Any(o => o.Blueprint == "WoodFloor")
                && GameState.Neighbors(cx, cy).All(n => zone.ObjectsAt(n.x, n.y).All(o => !o.HasPart<Door>() && !o.HasTag("Stairs")))
            orderby Math.Max(Math.Abs(cx - x), Math.Abs(cy - y)), cx, cy select ((int x, int y)?)(cx, cy)).FirstOrDefault();
        if (spot is { } at) zone.Add(GameObjectFactory.Create(blueprint, rng), at.x, at.y);
    }
}
