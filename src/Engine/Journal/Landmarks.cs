namespace FantasyExploration.Engine;

// 地圖上找得到的地方：村莊、據點、遺跡（Qud 的 JournalMapNote，我們有的只有這三種）。Kind 跟日誌的地點編號同字
public readonly record struct Site(string Kind, int WX, int WY)
{
    public const string Village = "Village", Lair = "Lair", Ruin = "Ruin";

    public string Id => $"{Kind}:{WX}.{WY}";

    public static Site Parse(string id)
    {
        var parts = id.Split(':', '.');
        return new Site(parts[0], int.Parse(parts[1]), int.Parse(parts[2]));
    }

    // 兩區之間的直線距離，捨去小數（Location2D.Distance）
    public int Far(Site other) => (int)Math.Sqrt((WX - other.WX) * (WX - other.WX) + (WY - other.WY) * (WY - other.WY));
}

// 怎麼指路（FindASpecificSiteDynamicQuestTemplate_FabricateQuestGiver 的 typeOfDirections）：
// Road、River 是沿著穿過地標的路或河往 Dir 走；Direction 是在地標的 Dir 邊 Min～Max 格世界地圖；
// Beside 是就在地標旁邊；Within 是離地標 Max 格以內
public enum WayKind { Road, River, Direction, Beside, Within }

public sealed record Route(WayKind Kind, Site Mark, string Dir = "", int Min = 0, int Max = 0);

// 找地點任務挑哪裡、拿什麼當地標，整套照 Qud 的 fabricateFindASpecificSiteQuest
public sealed class Landmarks(ZoneManager zm, Func<Site, bool> known, Func<Site, bool> valid, Random rng)
{
    // 目的地離村幾區：東西向與南北向都要在這個範圍（GetUnrevealedMapNotesWithinZoneRadiusN 兩個方向分開比）。
    // 找不到就兩頭各放寬 1 區，最多放寬 240 次
    public const int Least = 12, Most = 18, Widest = 240;

    // 只說得出方向時，遠近差到幾區
    private const int Vague = 12;

    private readonly List<Site> all = AllOf(zm).ToList();

    public static IEnumerable<Site> AllOf(ZoneManager zm) => zm.Villages.Select(v => new Site(Site.Village, v.x, v.y))
        .Concat(zm.Lairs.All.Select(l => new Site(Site.Lair, l.WX, l.WY)))
        .Concat(zm.Ruins.All.Select(r => new Site(Site.Ruin, r.WX, r.WY)));

    private Site? Any(IEnumerable<Site> from) => from.ToList() is { Count: > 0 } list ? list[rng.Next(list.Count)] : null;

    // 還不知道的地方裡，離 from 的兩個方向都在 min～max 區
    private IEnumerable<Site> Unknown(Site from, int min, int max) => all.Where(s =>
    {
        int dx = Math.Abs(s.WX - from.WX), dy = Math.Abs(s.WY - from.WY);
        return (s.WX, s.WY) != (from.WX, from.WY) && dx <= max && dy <= max && dx >= min && dy >= min && !known(s) && valid(s);
    });

    // 要找哪裡；整個世界都知道了就隨便一個知道的（Qud 放寬到底之後也是），一個都沒有是 null
    public Site? Target(Site village)
    {
        for (var wider = 0; wider <= Widest; wider++)
            if (Any(Unknown(village, Least - wider, Most + wider)) is { } found) return found;
        return Any(all.Where(s => s != village && valid(s)));
    }

    // 先看有沒有路或河穿過它、沿路碰得到別的地方；沒有就「在旁邊」與「在哪個方向」各一半
    public Route? RouteTo(Site target)
    {
        var slack = rng.Next(Vague + 1);
        if (Along(target) is { } along) return along;
        if (rng.Next(2) == 0 && Any(Unknown(target, 0, 1)) is { } near) return new Route(WayKind.Beside, near);
        return Straight(target, slack) ?? Close(target);
    }

    // 從目的地沿著路（再來是河）走，第一個碰到的地方當地標；方向是從地標回頭的那一邊（FindLocationAlongPathFromLandmark）
    private Route? Along(Site target)
    {
        bool River(int x, int y) => ZoneManager.Exists(x, y, Zone.SurfaceZ) && zm.TerrainAt(x, y) == TerrainFeatures.River;
        bool ByRoad((int x, int y) p, (Roads.Sides Side, Roads.Sides Back, int DX, int DY) w) => zm.Roads.At(p.x, p.y).HasFlag(w.Side);
        bool ByRiver((int x, int y) p, (Roads.Sides Side, Roads.Sides Back, int DX, int DY) w) =>
            River(p.x, p.y) && River(p.x + w.DX, p.y + w.DY) && RiverShape.Flows(zm, p.x, p.y, w.DX, w.DY);
        return Walk(WayKind.Road, ByRoad) ?? Walk(WayKind.River, ByRiver);

        Route? Walk(WayKind kind, Func<(int x, int y), (Roads.Sides Side, Roads.Sides Back, int DX, int DY), bool> goes)
        {
            var places = all.Where(valid).GroupBy(s => (s.WX, s.WY)).ToDictionary(g => g.Key, g => g.First());
            var start = (x: target.WX, y: target.WY);
            var (seen, stack) = (new HashSet<(int x, int y)> { start }, new Stack<((int x, int y) At, int DX, int DY)>());
            stack.Push((start, 0, 0));
            while (stack.TryPop(out var step))
            {
                if (step.At != start && places.TryGetValue(step.At, out var mark)) return new Route(kind, mark, GameState.Compass(-step.DX, -step.DY));
                // 推進去的順序照 Qud：北、南、東、西，所以先往西走到底
                foreach (var side in new[] { Roads.Sides.North, Roads.Sides.South, Roads.Sides.East, Roads.Sides.West })
                {
                    var way = Roads.Ways.First(w => w.Side == side);
                    var next = (x: step.At.x + way.DX, y: step.At.y + way.DY);
                    if (goes(step.At, way) && seen.Add(next)) stack.Push((next, way.DX, way.DY));
                }
            }
            return null;
        }
    }

    // 同一行或同一列、離目的地 12～18 區的地方（一次放寬 3 區），知不知道都可以；說得不準，前後差到 12 區
    private Route? Straight(Site target, int slack)
    {
        var line = all.Where(s => s != target && (s.WX == target.WX) != (s.WY == target.WY)).ToList();
        for (var wider = 0; wider <= Widest; wider += 3)
        {
            if (Any(line.Where(s => s.Far(target) >= Least - wider && s.Far(target) <= Most + wider)) is not { } mark) continue;
            int dx = Math.Sign(target.WX - mark.WX), dy = Math.Sign(target.WY - mark.WY);
            // 不說到世界外面去
            var edge = dy < 0 ? mark.WY : dy > 0 ? ZoneManager.WorldHeight - 1 - mark.WY : dx < 0 ? mark.WX : ZoneManager.WorldWidth - 1 - mark.WX;
            var min = Math.Max(1, mark.Far(target) - slack);
            var max = min + Vague;
            if (max > edge) (min, max) = (Math.Max(1, edge - Vague), edge);
            return new Route(WayKind.Direction, mark, GameState.Compass(dx, dy), Cells(min), Cells(max));
        }
        return null;
    }

    // 最後的辦法：還不知道的地方裡最近的一圈，從 2 區起一次放寬 1 區
    private Route? Close(Site target)
    {
        for (var max = 2; max <= 2 + Widest; max++)
            if (Any(Unknown(target, 0, max)) is { } mark) return new Route(WayKind.Within, mark, Max: Math.Max(1, (max + 2) / 3));
        return null;
    }

    // 幾區換成幾格世界地圖（一格 3 區，至少 1）
    private static int Cells(int zones) => Math.Max(1, zones / ZoneManager.ZonesPerCell);
}
