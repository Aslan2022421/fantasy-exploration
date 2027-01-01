namespace FantasyExploration.Engine;

// 礦工：採礦村郊外的村民，白天有空就走到那一區的主礦礦岩旁邊工作，一格只站一個人。
// 不會把礦岩敲壞，也不會生出礦來賣。旁邊的礦岩沒了就在同一區換一處，同區都沒有就收工，回到一般作息
public sealed partial class GameState
{
    private const string ToMine = "Mine";

    // 這一區的村民挖哪一種礦（藍圖名）；不是採礦村的郊外是 null
    private string? OreMinedIn(Zone zone) => zone.Z == Zone.SurfaceZ && World.SettlementAt(zone.WX, zone.WY) is { } s && !s.Zones.Contains((zone.WX, zone.WY))
        && VillageTrades.LivelihoodOf(World, s.Home.x, s.Home.y) == VillageTrades.Mining ? VillageTrades.ProductOf(World, s.Home.x, s.Home.y, VillageTrades.Mining) : null;

    internal static bool OreBeside(Zone zone, int x, int y, string ore) => Neighbors(x, y).Any(p => zone.ObjectsAt(p.x, p.y).Any(o => o.GetPart<OreRock>()?.Ore == ore));

    private bool GoMining(GameObject c, Brain brain)
    {
        var zone = c.Zone!;
        if (!IsVillager(c) || !Now.IsDay || OreMinedIn(zone) is not { } ore) return false;
        // 別人正要去站的那一格不搶
        var taken = zone.Creatures.Where(o => o != c).Select(o => o.GetPart<Brain>()).OfType<Brain>().Where(b => b.Errand == ToMine).Select(b => (b.ErrandX, b.ErrandY)).ToHashSet();
        var spots = zone.AllObjects().Where(o => o.GetPart<OreRock>()?.Ore == ore).SelectMany(o => Neighbors(o.X, o.Y)).Distinct()
            .Where(p => !taken.Contains(p) && ((p.x, p.y) == (c.X, c.Y) || zone.CanEnter(c, p.x, p.y))).ToList();
        if (spots.Count == 0) return false;
        var (x, y) = spots[rng.Next(spots.Count)];
        Begin(c, brain, ToMine, x, y);
        return true;
    }

    // 路上要去的那一處讓人挖掉了：換一處，沒有了就不去
    private bool OreGone(GameObject c, Brain brain)
    {
        if (OreMinedIn(c.Zone!) is { } ore && OreBeside(c.Zone!, brain.ErrandX, brain.ErrandY, ore)) return false;
        brain.EndErrand();
        GoMining(c, brain);
        return true;
    }

    private void MineBeside(GameObject c, Brain brain)
    {
        if (!Now.IsDay || OreMinedIn(c.Zone!) is not { } ore) return;
        if (c.GetEffect<WorkingEffect>() is { } before) c.RemoveEffect(before);
        c.ApplyEffect(new WorkingEffect { Does = "挖礦", Ore = ore, AtX = c.X, AtY = c.Y });
        brain.KeepBusy(BusyTill(WorkTurns, WorkSpread));
    }
}
