namespace FantasyExploration.Engine;

// 自動探索（S4，Num 0）：先走去拿看得到、會自動撿的東西，再開看得到、沒主人、沒開過、裡面有東西的箱子，再去看沒看過的墓碑與壁畫（SultanMural 的 AutoexploreObjectEvent），
// 再走去最近的沒看過的地方；都沒有就寫「這裡沒有可以探索的地方了。」。
// 一次只走一格（跟自動走路共用 MoveToward 與中斷規則），走過的格子沿路重找
public sealed partial class GameState
{
    private GameObject? exploreObject;
    private (int x, int y)? exploreCell;
    private readonly HashSet<GameObject> exploreFailed = new();

    public bool StartExplore()
    {
        walkTowardFoe = null;
        if (PlayerDead || NoAutoOnWorldMap() || VisibleFoesBlock("探索", resting: false, moving: true)) return false;
        exploreObject = null;
        exploreCell = null;
        exploreFailed.Clear();
        walkBlocked.Clear();
        BeginAuto(AutoKind.Explore);
        return true;
    }

    // 探索一步；回傳是否還在探索
    private bool ExploreStep()
    {
        // 腳下會自動撿的先撿（不花時間）
        AutoPickHere();
        if (PlayerDead) { autoKind = AutoKind.None; return false; }

        if (exploreObject is { } current && (current.Zone != Zone || current.IsDead || !Visible[current.X, current.Y] || exploreFailed.Contains(current)))
            exploreObject = null;
        if (exploreCell is { } cell && (Zone.Seen[cell.x, cell.y] || (Player.X, Player.Y) == cell))
            exploreCell = null;

        if (exploreObject == null && exploreCell == null)
        {
            // 1. 看得到、會自動撿的東西，最近的
            exploreObject = Zone.AllObjects()
                .Where(o => o.Zone == Zone && Visible[o.X, o.Y] && !exploreFailed.Contains(o) && WouldAutoPick(o)
                    && (o.X != Player.X || o.Y != Player.Y))
                .MinBy(Distance);
            // 2. 看得到、沒主人、沒開過、裡面有東西的箱子
            if (Options.ExploreOpensChests) exploreObject ??= Zone.AllObjects()
                .Where(o => o != Player && Visible[o.X, o.Y] && !exploreFailed.Contains(o) && IsExploreChest(o))
                .MinBy(Distance);
            exploreObject ??= Zone.AllObjects().Where(o => Visible[o.X, o.Y] && !exploreFailed.Contains(o) && IsUnread(o)).MinBy(Distance);
            // 3. 最近的沒看過格子
            if (exploreObject == null) exploreCell = NearestUnseenCell();
            if (exploreObject == null && exploreCell == null)
            {
                FinishAuto("這裡沒有可以探索的地方了。");
                return false;
            }
        }

        if (exploreObject is { } target)
        {
            if (IsUnread(target))
            {
                var near = Beside(target) ? AutoMove.Arrived : MoveToward(target.X, target.Y);
                if (near == AutoMove.Moved) return true;
                if (near == AutoMove.Arrived) Read(target);
                exploreFailed.Add(target);
                exploreObject = null;
                return true;
            }
            if (IsExploreChest(target))
            {
                if (Beside(target)) { AutoOpenChest(target); exploreObject = null; return true; }
                var r = MoveToward(target.X, target.Y);
                if (r == AutoMove.Moved) return true;
                if (r == AutoMove.Arrived) { AutoOpenChest(target); exploreObject = null; return true; }
                exploreFailed.Add(target);
                exploreObject = null;
                return true;
            }
            // 地上的東西：走到那一格撿起來
            if ((target.X, target.Y) == (Player.X, Player.Y)) { AutoPickHere(); exploreObject = null; return true; }
            var move = MoveToward(target.X, target.Y);
            if (move == AutoMove.Moved) { AutoPickHere(); if (target.Zone == null) exploreObject = null; return true; }
            // 到了旁邊卻走不上去（東西在走不進去的格子），或是走不到：放棄這個目標
            exploreFailed.Add(target);
            exploreObject = null;
            return true;
        }

        if (exploreCell is { } goal)
        {
            var r = MoveToward(goal.x, goal.y);
            if (r == AutoMove.Moved) return true;
            if (r == AutoMove.Arrived && (Player.X, Player.Y) == goal) { exploreCell = null; return true; }
            // 走不到或那格走不進去：記下來不要再挑它
            walkBlocked.Add(goal);
            exploreCell = null;
            return true;
        }
        return true;
    }

    private int Distance(GameObject o) => Math.Max(Math.Abs(o.X - Player.X), Math.Abs(o.Y - Player.Y));

    // 自動探索會開的箱子：容器、沒主人、沒開過、裡面有東西
    private static bool IsExploreChest(GameObject o) => o.GetPart<Container>() != null
        && o.Owner.Length == 0 && !o.HasTag("Opened") && o.GetPart<Inventory>() is { Objects.Count: > 0 };

    // 從冒險者那一格出發，經過看得到而且走得進去（或關著的門）的格子，最近的、旁邊沒看過的一格
    private (int x, int y)? NearestUnseenCell()
    {
        var seen = new HashSet<(int x, int y)> { (Player.X, Player.Y) };
        var queue = new Queue<((int x, int y) Cell, int Steps)>();
        queue.Enqueue(((Player.X, Player.Y), 0));
        (int x, int y)? best = null;
        var bestSteps = int.MaxValue;
        while (queue.Count > 0)
        {
            var ((x, y), steps) = queue.Dequeue();
            if (steps + 1 >= bestSteps) continue;
            for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var n = (x: x + dx, y: y + dy);
                    if (!Zone.Inside(n.x, n.y) || !seen.Add(n)) continue;
                    if (!Zone.Seen[n.x, n.y])
                    {
                        if (walkBlocked.Contains(n)) continue;
                        best = n;
                        bestSteps = steps + 1;
                        continue;
                    }
                    bool door = Zone.CreatureAt(n.x, n.y) == null && Zone.ObjectsAt(n.x, n.y).Any(o => o.GetPart<Door>() is { } d && (!d.Locked || KeyFor(Player, d) != null));
                    if (Zone.PitAt(n.x, n.y) != null || Zone.WebAt(n.x, n.y) || !AutoMayEnter(n.x, n.y) || (!Zone.CanEnter(Player, n.x, n.y) && !door && !Pathfinder.PlayerYields(Zone, Player, n.x, n.y))) continue;
                    queue.Enqueue((n, steps + 1));
                }
        }
        return best;
    }
}
