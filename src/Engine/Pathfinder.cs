using GoRogue.Pathing;
using SadRogue.Primitives;
using SadRogue.Primitives.GridViews;
using Path = GoRogue.Pathing.Path;

namespace FantasyExploration.Engine;

// 尋路（坑洞一律當成走不過去）：用 GoRogue 的 A*，直走斜走都算一步。只回傳第一步，每走一步重算，路上有東西擋住就會改道
public static class Pathfinder
{
    // 冒險者自動走路：只走看過的格子，關著的門算走得過去（走到時會打開），鎖著的要身上有鑰匙；蛛網也會繞開（G6）；
    // 目的地本身走不進去（人、箱子、樹）時，走到它旁邊為止。已經到了或走不到就是 null。
    // unseenPassable：沒看過的格子也當成走得過去（左鍵點沒看過的格子）；blocked 是撞到過、要避開的格子
    public static (int dx, int dy)? FirstStep(Zone zone, GameObject mover, int tx, int ty) =>
        FirstStep(zone, mover, tx, ty, null, false);

    public static (int dx, int dy)? FirstStep(Zone zone, GameObject mover, int tx, int ty,
        IReadOnlySet<(int x, int y)>? blocked, bool unseenPassable)
    {
        if (!Zone.Inside(tx, ty) || (!unseenPassable && !zone.Seen[tx, ty])) return null;
        if (blocked != null && blocked.Contains((tx, ty))) return null;
        var far = Math.Max(Math.Abs(tx - mover.X), Math.Abs(ty - mover.Y));
        if (far == 0 || (far == 1 && !Passable(tx, ty))) return null;
        bool Open(int x, int y) => unseenPassable && !zone.Seen[x, y] ? blocked == null || !blocked.Contains((x, y)) : zone.Seen[x, y] && Passable(x, y);
        if (Route(zone, mover, tx, ty, Open, knownOnly: true) is not { } path) return null;
        // 在深水裡：照這條路游，溺死之前上不了岸，就先往最近的岸
        if (mover.GetEffect<DrowningEffect>() is { } drowning && !drowning.CanSwim(path.Steps.TakeWhile(p => zone.IsDeep(p.X, p.Y)).Count() + 1)
            && Ashore(zone, mover, Open, tx, ty) is { } shore) return shore;
        return First(mover, path);

        // 不敵對、能換位的生物會跟冒險者換位，不算擋路（R1）；冒險者不自己走進蛛網
        bool Passable(int x, int y) => zone.PitAt(x, y) == null && StaysAshore(zone, mover, x, y)
            && !(mover.HasTag("Player") && zone.WebAt(x, y)) &&
            (zone.CanEnter(mover, x, y) || PlayerYields(zone, mover, x, y) || (zone.CreatureAt(x, y) == null && zone.ObjectsAt(x, y).Any(o => o.GetPart<Door>() is { } d && (!d.Locked || zone.World?.Game?.KeyFor(mover, d) != null))));
    }

    // 那一格只有不敵對、願意換位的生物擋著（R1）：冒險者走得到那一格，牠也走得回冒險者那一格。
    // 睡著、卡住、不能換位的 IsMobile 是 false，照舊擋路
    public static bool PlayerYields(Zone zone, GameObject mover, int x, int y) => mover.HasTag("Player")
        && zone.CreatureAt(x, y) is { } other && !other.HasTag("NoSwap") && other.IsMobile
        && zone.World?.Game is { } game && !game.IsHostile(other)
        && zone.CanEnter(mover, x, y, other) && zone.CanEnter(other, mover.X, mover.Y, mover);

    // 那一格只有願意換位的同伴擋著
    public static bool CompanionYields(Zone zone, GameObject mover, int x, int y) => mover.HasTag("Player")
        && zone.CreatureAt(x, y) is { IsCompanion: true, IsMobile: true } mate && zone.CanEnter(mover, x, y, mate);

    // 不會游泳的在岸上不走進深水（G13：會溺死），也不走進黏人的樹液（Qud 的 InterruptAutowalk）；已經在裡面的可以走，才出得來
    public static bool StaysAshore(Zone zone, GameObject mover, int x, int y) => (mover.Swims || !zone.IsDeep(x, y) || zone.IsDeep(mover.X, mover.Y))
        && (!zone.StopsAutoWalk(x, y) || zone.StopsAutoWalk(mover.X, mover.Y));

    // 在深水裡的生物往最近的岸走的第一步；游不到岸是 null
    public static (int dx, int dy)? Ashore(Zone zone, GameObject mover) =>
        Ashore(zone, mover, (x, y) => zone.PitAt(x, y) == null && zone.CanEnter(mover, x, y), mover.X, mover.Y);

    // 從深水裡一圈一圈往外找，步數最少的那一格岸；一樣近時挑離 (tx, ty) 近的
    private static (int dx, int dy)? Ashore(Zone zone, GameObject mover, Func<int, int, bool> open, int tx, int ty)
    {
        var first = new Dictionary<(int x, int y), (int dx, int dy)> { [(mover.X, mover.Y)] = (0, 0) };
        var ring = new List<(int x, int y)> { (mover.X, mover.Y) };
        while (ring.Count > 0)
        {
            var next = new List<(int x, int y)>();
            foreach (var at in ring)
                foreach (var n in GameState.Neighbors(at.x, at.y))
                {
                    if (first.ContainsKey(n) || !open(n.x, n.y)) continue;
                    first[n] = first[at] == (0, 0) ? (n.x - mover.X, n.y - mover.Y) : first[at];
                    next.Add(n);
                }
            var shores = next.Where(p => !zone.IsDeep(p.x, p.y)).ToList();
            if (shores.Count > 0) return first[shores.MinBy(p => Math.Max(Math.Abs(p.x - tx), Math.Abs(p.y - ty)))];
            ring = next;
        }
        return null;
    }

    // 生物追人：繞過牆、樹和其他生物走到目標旁邊；opensDoors 時沒鎖的關著的門（那格沒有別的生物）算走得過去；
    // canUnlock 對鎖著的門回傳 true（身上有鑰匙）才算走得過去；沒給就一律把鎖著的門當成走不過去（T7）
    public static (int dx, int dy)? Chase(Zone zone, GameObject mover, GameObject target, bool opensDoors = false,
        Func<Door, bool>? canUnlock = null) => Toward(zone, mover, target.X, target.Y, opensDoors, canUnlock);

    // 同一種走法，目的地是一格
    public static (int dx, int dy)? Toward(Zone zone, GameObject mover, int tx, int ty, bool opensDoors = false, Func<Door, bool>? canUnlock = null) =>
        Step(zone, mover, tx, ty, (x, y) => zone.PitAt(x, y) == null && StaysAshore(zone, mover, x, y) && (zone.CanEnter(mover, x, y) ||
            (opensDoors && OpenableDoorAt(zone, x, y, canUnlock))));

    // 那一格有開得了的關著的門：沒鎖，或鎖著但 canUnlock 說有鑰匙
    public static bool OpenableDoorAt(Zone zone, int x, int y, Func<Door, bool>? canUnlock = null) =>
        zone.CreatureAt(x, y) == null && zone.ObjectsAt(x, y).Any(o => o.GetPart<Door>() is { Open: false } d && (!d.Locked || canUnlock?.Invoke(d) == true));

    // 生物自己走（閒晃）：只走 CanEnter 的格子，不開門，不看有沒有看過；不會游泳的不走進深水（G13）
    public static (int dx, int dy)? To(Zone zone, GameObject mover, int tx, int ty) =>
        Step(zone, mover, tx, ty, (x, y) => zone.PitAt(x, y) == null && StaysAshore(zone, mover, x, y) && zone.CanEnter(mover, x, y));

    // 起點和終點不管走不走得進去都當成可以，所以終點是人或箱子時，路會停在它面前。
    // 走一格的代價是 1 加那一格的難走程度（Qud 的 GridNode.Cost），能繞就不下水、不進孢子；knownOnly 是沒看過的格子不洩漏有什麼
    private static (int dx, int dy)? Step(Zone zone, GameObject mover, int tx, int ty, Func<int, int, bool> passable) =>
        Route(zone, mover, tx, ty, passable) is { } path ? First(mover, path) : null;

    private static (int dx, int dy) First(GameObject mover, Path path) => (path.GetStep(0).X - mover.X, path.GetStep(0).Y - mover.Y);

    private static Path? Route(Zone zone, GameObject mover, int tx, int ty, Func<int, int, bool> passable, bool knownOnly = false)
    {
        var view = new LambdaGridView<bool>(Zone.Width, Zone.Height, p => passable(p.X, p.Y));
        var cost = new LambdaGridView<double>(Zone.Width, Zone.Height, p => p == (tx, ty) || (knownOnly && !zone.Seen[p.X, p.Y]) ? 1 : 1 + zone.NavWeight(mover, p.X, p.Y));
        var path = new AStar(view, Distance.Chebyshev, cost, 1).ShortestPath(mover.X, mover.Y, tx, ty);
        return path is { Length: > 0 } ? path : null;
    }
}
