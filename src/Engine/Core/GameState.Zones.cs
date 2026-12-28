namespace FantasyExploration.Engine;

// 冒險者不在的區（照 Qud 的 Zone.GetSuspendability、Kill.TakeAction、FindPath）：離開之後再跑 40 回合才停；
// 鎖定冒險者的敵人會跨過地圖邊緣、走樓梯追過來，隔著邊界相鄰就打得到，射箭不跨區。
// 自訂：冒險者打了隔壁區的生物，那一區也開始跑 40 回合（Qud 沒進去過的區不會動）
public sealed partial class GameState
{
    public const int ZoneStaysActiveTurns = 40;

    public bool IsRunning(Zone zone) => zone == Zone || zone.ActiveUntil >= Actions.Segments || KeptByCompanion(zone);

    // 有同伴想跟過來、或冒險者在世界地圖上時，同伴那一區照常跑（Brain.HandleEvent(GetZoneSuspendabilityEvent)）
    private bool KeptByCompanion(Zone zone) => Companions.Any(o => o.Zone == zone && (OnWorldMap || WantsToJoin(o)));

    private void KeepRunning(Zone zone)
    {
        // 停過的區又開始跑：會算停住時間的效果一次扣掉（照 Qud 的 ZoneThawedEvent）
        var frozen = (Actions.Segments - zone.ActiveUntil) / ActionManager.SegmentsPerTurn;
        if (zone.ActiveUntil >= 0 && frozen > 0)
            foreach (var o in zone.AllObjects().Where(o => o != Player).ToList()) o.ThawEffects((int)Math.Min(frozen, int.MaxValue));
        // 生成了卻還沒跑過的區，田裡的從生成那時候算到現在
        if (zone.ActiveUntil >= 0) RegrowPlants(zone, zone.ActiveUntil - ZoneStaysActiveTurns * ActionManager.SegmentsPerTurn, frozen > 0);
        else RegrowPlants(zone, Actions.Segments, wasFrozen: true);
        zone.ActiveUntil = Actions.Segments + ZoneStaysActiveTurns * ActionManager.SegmentsPerTurn;
    }

    private List<Zone> RunningZones()
    {
        KeepRunning(Zone);
        return World.Zones.Values.Where(IsRunning).ToList();
    }

    // 兩個生物隔幾格，跨區照世界座標算（樓梯上下同一格，所以不同層直接比平面距離）
    private static int DistanceBetween(GameObject a, GameObject b) => Math.Max(
        Math.Abs((a.Zone!.WX - b.Zone!.WX) * Zone.Width + a.X - b.X),
        Math.Abs((a.Zone.WY - b.Zone.WY) * Zone.Height + a.Y - b.Y));

    // 從一格走一步到得了的格子：八個方向（走出邊緣就是隔壁區），站在樓梯上還有上下那一層的同一格。只算已經生成的區
    private IEnumerable<(Zone zone, int x, int y)> StepsFrom(Zone zone, int x, int y)
    {
        for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy;
                if (Zone.Inside(nx, ny)) { yield return (zone, nx, ny); continue; }
                int wx = zone.WX + (nx < 0 ? -1 : nx >= Zone.Width ? 1 : 0), wy = zone.WY + (ny < 0 ? -1 : ny >= Zone.Height ? 1 : 0);
                if (Generated(wx, wy, zone.Z) is { } next) yield return (next, (nx + Zone.Width) % Zone.Width, (ny + Zone.Height) % Zone.Height);
            }
        foreach (var o in zone.ObjectsAt(x, y))
        {
            var z = o.HasPart<StairsDown>() ? zone.Z + 1 : o.HasPart<StairsUp>() ? zone.Z - 1 : zone.Z;
            if (z != zone.Z && Generated(zone.WX, zone.WY, z) is { } level) yield return (level, x, y);
        }
    }

    private Zone? Generated(int wx, int wy, int z) => World.Zones.GetValueOrDefault(ZoneManager.MakeId(wx, wy, z));

    // 在別區的敵人往冒險者走一步：只找牠那一區到冒險者這一區之間的格子，回傳有沒有路
    private bool StepAcrossZones(GameObject c)
    {
        var opensDoors = OpensDoors(c);
        bool HasKey(Door d) => !d.Locked || KeyFor(c, d) != null;
        var start = (c.Zone!, c.X, c.Y);
        var goal = (Zone, Player.X, Player.Y);
        var from = new Dictionary<(Zone zone, int x, int y), (Zone zone, int x, int y)> { [start] = start };
        var queue = new Queue<(Zone zone, int x, int y)>();
        queue.Enqueue(start);
        while (queue.Count > 0 && !from.ContainsKey(goal))
        {
            var at = queue.Dequeue();
            foreach (var next in StepsFrom(at.zone, at.x, at.y))
            {
                if (from.ContainsKey(next) || !Between(next.zone, c.Zone!)) continue;
                if (next != goal && !next.zone.CanEnter(c, next.x, next.y) && !(opensDoors && Pathfinder.OpenableDoorAt(next.zone, next.x, next.y, HasKey))) continue;
                from[next] = at;
                queue.Enqueue(next);
            }
        }
        if (!from.ContainsKey(goal)) return false;
        var step = goal;
        while (from[step] != start) step = from[step];

        var (zone, x, y) = step;
        if (opensDoors && Pathfinder.OpenableDoorAt(zone, x, y, HasKey)) OpenDoorAt(zone, x, y, c);
        CreatureStep(c, zone, x, y);
        return true;
    }

    private bool Between(Zone z, Zone a) =>
        z.WX >= Math.Min(a.WX, Zone.WX) && z.WX <= Math.Max(a.WX, Zone.WX) &&
        z.WY >= Math.Min(a.WY, Zone.WY) && z.WY <= Math.Max(a.WY, Zone.WY) &&
        z.Z >= Math.Min(a.Z, Zone.Z) && z.Z <= Math.Max(a.Z, Zone.Z);

    // 生物開門（T7）：鎖著的要有鑰匙才開，鑰匙不會消失；看到的人會看到解鎖的訊息
    private void OpenDoorAt(Zone zone, int x, int y, GameObject opener)
    {
        if (zone.ObjectsAt(x, y).FirstOrDefault(o => o.GetPart<Door>() is { Open: false }) is not { } doorObject) return;
        var door = doorObject.GetPart<Door>()!;
        if (door.Locked && !TryUnlock(opener, doorObject, door)) return;
        door.Set(true);
    }

    // 出生地與閒晃的目標是原本那一區的座標，換了區就重新記；卡住的也脫困
    private static void ForgetPlaces(GameObject c)
    {
        LeftZone(c);
        if (c.GetPart<Brain>() is { } brain) (brain.HomeX, brain.HomeY, brain.WanderX, brain.WanderY, brain.Errand) = (-1, -1, -1, -1, "");
    }

    // 同一區的兩樣東西隔幾格
    private static int Steps(GameObject a, GameObject b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    // 冒險者看得到牠（或就是他自己）：別人之間的打鬥，看得到其中一個才寫訊息
    private bool Witnessed(params GameObject?[] who) => who.Any(o => o == Player || (o != null && o.Zone == Zone && Visible[o.X, o.Y]));
}
