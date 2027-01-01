namespace FantasyExploration.Engine;

// 冒險者換區：走出地圖邊緣、上下樓，以及到了另一區要做的事
public sealed partial class GameState
{
    // 走出地圖邊緣（照 C23）：到隔壁區的對面那一格。那格有敵人就攻擊（花一個動作）；
    // 有不敵對的生物就照 C18 換位；被東西擋住寫被誰擋住、不花時間；世界盡頭寫不能往那裡走
    private void CrossEdge(int dx, int dy, int tx, int ty)
    {
        int wx = Zone.WX + (tx < 0 ? -1 : tx >= Zone.Width ? 1 : 0);
        int wy = Zone.WY + (ty < 0 ? -1 : ty >= Zone.Height ? 1 : 0);
        if (!ZoneManager.Exists(wx, wy, Zone.Z)) { Log.Add("不能往那裡走。"); return; }
        var next = World.GetZone(wx, wy, Zone.Z);
        int nx = (tx + Zone.Width) % Zone.Width, ny = (ty + Zone.Height) % Zone.Height;
        if (next.CreatureAt(nx, ny) is { } target)
        {
            if (IsHostile(target))
            {
                PlayerAttack(target);
                return;
            }
            if (TooHeavyToMove() || AsksBeforeSwim(next, nx, ny, dx, dy)) return;
            if (!CanSwap(target) || !Zone.CanEnter(target, Player.X, Player.Y, Player) || !next.CanEnter(Player, nx, ny, target))
            {
                Log.Add($"{target.Name}動不了。");
                return;
            }
            if (!PlayerCanLeave()) return;
            int ox = Player.X, oy = Player.Y;
            KeepRunning(Zone);
            Zone.Remove(Player);
            next.Remove(target);
            ForgetPlaces(target);
            Zone.Add(target, ox, oy);
            Arrive(next, nx, ny);
            AutoPickHere();
            Spend(ActionManager.MoveCost(PlayerMoveSpeed));
            return;
        }
        if (TooHeavyToMove() || AsksBeforeSwim(next, nx, ny, dx, dy)) return;
        // 關著的門打得開，再走過去（照 C21）；鎖著的要有鑰匙才開得了（T7）
        if (next.ObjectsAt(nx, ny).FirstOrDefault(o => o.GetPart<Door>() is { Open: false }) is { } doorObject)
        {
            var door = doorObject.GetPart<Door>()!;
            if (door.Locked && !TryUnlock(Player, doorObject, door)) return;
            if (!PlayerCanLeave()) return;
            door.Set(true);
            Log.Add("你打開了門。");
        }
        else if (next.CanEnter(Player, nx, ny) && !PlayerCanLeave()) return;
        if (!next.CanEnter(Player, nx, ny))
        {
            var blocker = next.ObjectsAt(nx, ny).FirstOrDefault(o => o != Player &&
                (o.GetPart<Physics>()?.Solid == true || (o.IsCreature && !o.IsDead)));
            BumpInto(blocker);
            return;
        }
        MoveTo(next, nx, ny);
        AutoPickHere();
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
    }

    // 站在樓梯上才能上下樓：到下一層（或上一層）的同一格。上下樓梯偶爾在同一格，兩個方向都走得了。回傳有沒有換層
    public bool Climb(bool down)
    {
        if (PlayerDead || !Zone.ObjectsAt(Player.X, Player.Y).Any(o => down ? o.HasPart<StairsDown>() : o.HasPart<StairsUp>())) return false;
        var z = Zone.Z + (down ? 1 : -1);
        if (!World.HasLevel(Zone.WX, Zone.WY, z) || BlockedByEnclosure() || TooHeavyToMove() || !PlayerCanLeave()) return false;
        MoveTo(World.GetZone(Zone.WX, Zone.WY, z), Player.X, Player.Y);
        Spend(ActionManager.MoveCost(PlayerMoveSpeed));
        return true;
    }

    internal void MoveTo(Zone next, int x, int y)
    {
        KeepRunning(Zone);
        Zone.Remove(Player);
        Arrive(next, x, y);
    }

    // 冒險者到了另一區（已經從原本那一區拿掉）
    internal void Arrive(Zone next, int x, int y)
    {
        var visitedBefore = next.Seen.Cast<bool>().Any(seen => seen);
        var discovered = IsNewVillage(next);
        SettleFolk(next);
        CarryTorches(next);
        Signboards.Hang(World, next);
        next.Add(Player, x, y);
        LeftZone(Player);
        Zone = next;
        zonesSinceSave++;
        Hurts.Clear();
        Floats.Clear();
        Log.Add(Zone.Location);
        WatchSky();
        // 第一次走進這座遺跡（哪一層都算）就寫，先前聽說過或路過記下了位置的也一樣
        if (!visitedBefore && World.RuinLevel(next.WX, next.WY, next.Z) is { } ruin)
        {
            MarkRuin(ruin.Id);
            if (!World.Zones.Values.Any(z => z != next && (z.WX, z.WY) == (next.WX, next.WY) && World.RuinLevel(z.WX, z.WY, z.Z) != null && z.Seen.Cast<bool>().Any(seen => seen)))
                Log.Add($"你發現了{ruin.Name}的遺跡。");
        }
        if (discovered)
        {
            Log.Add($"你來到了{VillageName(next.WX, next.WY)}。");
            AwardXp(VillageXp * next.Tier);
        }
        // R24：第一次走到某個聚落有建築的區，年表記下一條（同一個村子只記一次）
        if (!next.IsWorldMap && next.Z == Zone.SurfaceZ && World.SettlementAt(next.WX, next.WY) is { } sett && sett.Zones.Contains((next.WX, next.WY)))
        {
            var home = sett.Home;
            if (!Deeds.Any(d => d.Kind == DeedKind.Visit && (d.WX, d.WY) == home))
                AddDeed(DeedKind.Visit, home.x, home.y, place: VillageName(home.x, home.y));
        }
        QuestsArrived();
        TryRegainBearings(next, visitedBefore);
        BringCompanions();
        BringMount(next);
    }
}
