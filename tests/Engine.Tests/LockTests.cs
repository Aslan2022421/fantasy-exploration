using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T7 鎖與鑰匙（D8-1）：有鑰匙就解鎖並打開、沒有就寫門鎖著不花時間、鑰匙不會消失、尋路把鎖著的門當走不過去、
// 生物有鑰匙才開得了、門還是可以打壞
public class LockTests
{
    public LockTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static GameObject LockedDoorAt(GameState g, int x, int y, string key)
    {
        var o = GameObjectFactory.Create("Door");
        var door = o.GetPart<Door>()!;
        (door.Locked, door.Key) = (true, key);
        g.Zone.Add(o, x, y);
        return o;
    }

    [Fact]
    public void 沒有鑰匙門鎖著_不花時間不動()
    {
        var g = Quiet(2);
        // 找冒險者旁邊一格能走的格子放鎖著的門
        var (dx, dy) = TestData.FreeDir(g);
        int x = g.Player.X + dx, y = g.Player.Y + dy;
        foreach (var o in g.Zone.ObjectsAt(x, y).ToList()) g.Zone.Remove(o);
        var doorObject = LockedDoorAt(g, x, y, "LeatherCap");
        var (px, py) = (g.Player.X, g.Player.Y);
        g.PlayerStep(dx, dy);
        Assert.Equal((px, py), (g.Player.X, g.Player.Y));
        Assert.Equal((x, y), (doorObject.X, doorObject.Y));
        Assert.False(doorObject.GetPart<Door>()!.Open);
        Assert.True(doorObject.GetPart<Door>()!.Locked);
        Assert.Equal(0, g.Actions.Segments);
        Assert.Contains("門鎖著。", g.Log);
        // 站在旁邊用門也是一樣寫門鎖著、不花時間
        g.UseDoor(doorObject);
        Assert.Equal(0, g.Actions.Segments);
        Assert.False(doorObject.GetPart<Door>()!.Open);
    }

    [Fact]
    public void 背包裡的鑰匙解鎖並打開_鑰匙不會消失()
    {
        var g = Quiet(3);
        var (dx, dy) = TestData.FreeDir(g);
        int x = g.Player.X + dx, y = g.Player.Y + dy;
        foreach (var o in g.Zone.ObjectsAt(x, y).ToList()) g.Zone.Remove(o);
        var doorObject = LockedDoorAt(g, x, y, "LeatherCap,LeatherBoots");
        var key = GameObjectFactory.Create("LeatherBoots");
        g.Bag.Add(key);
        g.PlayerStep(dx, dy);
        var door = doorObject.GetPart<Door>()!;
        Assert.False(door.Locked);
        Assert.True(door.Open);
        Assert.Equal((x, y), (g.Player.X, g.Player.Y));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.Contains(g.Log, l => l.Contains("你用皮靴打開了鎖。"));
        Assert.Contains(key, g.Bag.Objects);
    }

    [Fact]
    public void 裝備著的鑰匙也能開_用門花一個動作()
    {
        var g = Quiet(4);
        var doorObject = GameObjectFactory.Create("Door");
        var door = doorObject.GetPart<Door>()!;
        (door.Locked, door.Key) = (true, "BronzeLongSword");
        g.Zone.Add(doorObject, g.Player.X, g.Player.Y);
        foreach (var o in g.Zone.ObjectsAt(g.Player.X, g.Player.Y).ToList())
            if (o != g.Player && o != doorObject) g.Zone.Remove(o);
        g.UseDoor(doorObject);
        Assert.False(door.Locked);
        Assert.True(door.Open);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.Contains(g.Log, l => l.Contains("你用青銅長劍打開了鎖。"));
        Assert.Same(g.Body.In("RightHand"), g.Body.In("RightHand"));
    }

    [Fact]
    public void 尋路把鎖著的門當成走不過去_解鎖後走得過去()
    {
        var zone = new Zone();
        for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) zone.Seen[x, y] = true;
        var mover = GameObjectFactory.Create("Adventurer");
        zone.Add(mover, 1, 1);
        // 走廊：牆圍住，只有 (2,1) 有門
        foreach (var (x, y) in new[] { (1, 0), (2, 0), (3, 0), (1, 2), (2, 2), (3, 2), (0, 1), (0, 2), (0, 0) })
        {
            var wall = GameObjectFactory.Create("Wall");
            zone.Add(wall, x, y);
        }
        var doorObject = GameObjectFactory.Create("Door");
        var door = doorObject.GetPart<Door>()!;
        (door.Locked, door.Key) = (true, "LeatherCap");
        zone.Add(doorObject, 2, 1);
        Assert.Null(Pathfinder.FirstStep(zone, mover, 3, 1, null, unseenPassable: true));
        Assert.Null(Pathfinder.FirstStep(zone, mover, 3, 1, null, false));
        door.Locked = false;
        Assert.Equal((1, 0), Pathfinder.FirstStep(zone, mover, 3, 1, null, false));
    }

    [Fact]
    public void 生物有鑰匙才能開鎖著的門()
    {
        // 沒鑰匙：門一直是鎖著關著的
        var g = Quiet(5);
        BuildCorridor(g);
        var goblin = GameObjectFactory.Create("Goblin");
        goblin.GetPart<Inventory>()!.Objects.Clear();
        goblin.GetPart<Brain>()!.Hostile = true;
        goblin.GetPart<Brain>()!.Locked = true;
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Zone.Add(goblin, 14, 12);
        var door = g.Zone.ObjectsAt(12, 12).Single(o => o.HasPart<Door>()).GetPart<Door>()!;
        for (var i = 0; i < 3; i++) g.Wait();
        Assert.True(door.Locked);
        Assert.False(door.Open);
        // 帶鑰匙：門被解鎖打開
        goblin.GetPart<Inventory>()!.Objects.Add(GameObjectFactory.Create("LeatherCap"));
        // 剛才找不到路，可能正在等或已經放棄了：重新開始追
        (goblin.GetPart<Brain>()!.Locked, goblin.GetPart<Brain>()!.WaitTurns, goblin.GetPart<Brain>()!.PathFails) = (true, 0, 0);
        for (var i = 0; i < 3 && !door.Open; i++) g.Wait();
        Assert.False(door.Locked);
        Assert.True(door.Open);
    }

    // 冒險者在 (10,12)，哥布林在 (14,12)，中間 (12,12) 一扇鎖著的門，四周是牆
    private static void BuildCorridor(GameState g)
    {
        foreach (var o in g.Zone.AllObjects().ToList()) g.Zone.Remove(o);
        g.Zone.Add(g.Player, 10, 12);
        for (var x = 9; x <= 15; x++)
            foreach (var y in new[] { 11, 13 })
            {
                var wall = GameObjectFactory.Create("Wall");
                g.Zone.Add(wall, x, y);
            }
        foreach (var y in new[] { 12 })
            foreach (var x in new[] { 9, 15 })
            {
                var wall = GameObjectFactory.Create("Wall");
                g.Zone.Add(wall, x, y);
            }
        var doorObject = GameObjectFactory.Create("Door");
        var door = doorObject.GetPart<Door>()!;
        (door.Locked, door.Key) = (true, "LeatherCap");
        g.Zone.Add(doorObject, 12, 12);
    }

    [Fact]
    public void 門還是可以打壞()
    {
        var g = Quiet(6);
        var doorObject = LockedDoorAt(g, g.Player.X, g.Player.Y, "LeatherCap");
        Damage.Deal(doorObject, 250, g.Player);
        Assert.True(doorObject.IsBroken);
    }
}
