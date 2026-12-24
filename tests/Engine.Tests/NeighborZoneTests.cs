using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 冒險者不在的區：離開後再跑 40 回合、敵人跨區與走樓梯追、隔著邊界還手
public class NeighborZoneTests
{
    public NeighborZoneTests() => TestData.Load();

    private static void Clear(GameState g, Zone z)
    {
        foreach (var o in z.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
            z.Remove(o);
    }

    // 這一區和東邊那一區都清空，冒險者站在 (x, 12)
    private static (GameState g, Zone here, Zone east) Field(int seed, int x)
    {
        var g = new GameState(seed);
        var here = g.Zone;
        var east = g.World.GetZone(here.WX + 1, here.WY, here.Z);
        Clear(g, here);
        Clear(g, east);
        here.Remove(g.Player);
        here.Add(g.Player, x, 12);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        return (g, here, east);
    }

    private static GameObject Put(Zone z, string blueprint, int x, int y, bool locked = false)
    {
        var o = GameObjectFactory.Create(blueprint);
        // 身上隨機帶的東西拿掉，不然剛好是弓或匕首時會射、會丟
        if (o.IsCreature) o.GetPart<Inventory>()?.Objects.Clear();
        z.Add(o, x, y);
        if (o.GetPart<Brain>() is { } b) (b.Locked, b.Wanders) = (locked, false);
        return o;
    }

    [Fact]
    public void 打隔壁區的敵人_牠會隔著邊界還手()
    {
        var (g, here, east) = Field(5, Zone.Width - 1);
        var wolf = Put(east, "Wolf", 0, 12);
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 10_000;
        g.Wait();
        Assert.False(g.IsRunning(east));
        Assert.DoesNotContain(g.Log, l => l.StartsWith("狼"));
        g.PlayerStep(1, 0);
        Assert.True(g.IsRunning(east));
        g.Wait();
        Assert.Contains(g.Log, l => l.StartsWith("狼") && l.Contains("你"));
        Assert.Same(here, g.Zone);
        Assert.Same(east, wolf.Zone);
    }

    [Fact]
    public void 鎖定的敵人跨過地圖邊緣追過來()
    {
        var (g, here, east) = Field(6, Zone.Width - 1);
        var goblin = Put(here, "Goblin", Zone.Width - 6, 12, locked: true);
        for (var i = 0; i < 6; i++) g.PlayerStep(1, 0);
        Assert.Same(east, g.Zone);
        for (var i = 0; i < 15 && !g.Log.Any(l => l.StartsWith("哥布林")); i++) g.Wait();
        Assert.Same(east, goblin.Zone);
        Assert.Contains(g.Log, l => l.StartsWith("哥布林") && l.Contains("你"));
    }

    [Fact]
    public void 鎖定的敵人會走樓梯追下來()
    {
        var g = new GameState(7);
        var (wx, wy) = g.World.VillageCave(g.World.Villages[0].x, g.World.Villages[0].y)!.Value;
        var here = g.World.GetZone(wx, wy, Zone.SurfaceZ);
        Clear(g, here);
        Clear(g, g.World.GetZone(wx + 1, wy, Zone.SurfaceZ));
        g.Zone.Remove(g.Player);
        here.Add(g.Player, 10, 12);
        typeof(GameState).GetProperty("Zone")!.SetValue(g, here);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var stairs = here.AllObjects().Single(o => o.HasPart<StairsDown>());
        var cave = g.World.GetZone(here.WX, here.WY, here.Z + 1);
        foreach (var o in cave.AllObjects().Where(o => o.IsCreature).ToList()) cave.Remove(o);
        here.Remove(g.Player);
        here.Add(g.Player, stairs.X, stairs.Y);
        var goblin = Put(here, "Goblin", stairs.X - 3, stairs.Y, locked: true);
        Assert.True(g.Climb(down: true));
        // 冒險者還站在樓梯上，牠下不來；讓開才下得來
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.Same(here, goblin.Zone);
        var (dx, dy) = TestData.FreeDir(g);
        g.PlayerStep(dx, dy);
        for (var i = 0; i < 3; i++) g.Wait();
        Assert.Same(cave, goblin.Zone);
    }

    [Fact]
    public void 離開的區再跑四十回合就停_停了就不追()
    {
        var (g, here, east) = Field(8, Zone.Width - 1);
        g.PlayerStep(1, 0);
        for (var i = 0; i < 38; i++) g.Wait();
        Assert.True(g.IsRunning(here));
        for (var i = 0; i < 4; i++) g.Wait();
        Assert.False(g.IsRunning(here));
        var goblin = Put(here, "Goblin", 70, 12, locked: true);
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.Equal((70, 12), (goblin.X, goblin.Y));
        Assert.Same(here, goblin.Zone);
        Assert.Same(east, g.Zone);
    }

    [Fact]
    public void 沒鎖定的敵人不會跨區追_有弓的敵人不會跨區射()
    {
        var (g, here, east) = Field(9, Zone.Width - 1);
        var wolf = Put(here, "Wolf", 60, 5);
        g.PlayerStep(1, 0);
        for (var i = 0; i < 5; i++) g.PlayerStep(1, 0);
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.Equal((60, 5), (wolf.X, wolf.Y));

        var (g2, here2, _) = Field(9, Zone.Width - 1);
        var archer = Put(here2, "Goblin", Zone.Width - 8, 12, locked: true);
        var bag = archer.GetPart<Inventory>()!.Objects;
        bag.Clear();
        bag.Add(GameObjectFactory.Create("ShortBow"));
        bag.Add(TestData.Arrows(20));
        g2.PlayerStep(1, 0);
        var before = bag.Single(o => o.HasPart<Ammo>()).Count;
        while (archer.Zone == here2 && g2.TurnsSurvived < 30) g2.PlayerStep(1, 0);
        Assert.Equal(before, bag.Single(o => o.HasPart<Ammo>()).Count);
    }

    [Fact]
    public void 附近有敵人_隔壁區七步內也算()
    {
        var (g, _, east) = Field(10, Zone.Width - 1);
        var wolf = Put(east, "Wolf", 6, 12);
        Assert.True(g.ThreatNear);
        east.Remove(wolf);
        Put(east, "Wolf", 7, 12);
        Assert.False(g.ThreatNear);
    }

    [Fact]
    public void 離開的區還剩多久_存檔讀檔都在()
    {
        var (g, here, _) = Field(11, Zone.Width - 1);
        g.PlayerStep(1, 0);
        var path = Path.Combine(Path.GetTempPath(), $"fe-zones-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.True(here.ActiveUntil > 0);
            Assert.Equal(here.ActiveUntil, back.World.Zones[here.Id].ActiveUntil);
            // 沒有這一項的存檔（同一個版本號）照樣讀得進來
            File.WriteAllText(path, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(path), "\"ActiveUntil\":-?\\d+,", ""));
            Assert.Equal(-1, SaveGame.Load(path)!.World.Zones[here.Id].ActiveUntil);
        }
        finally { File.Delete(path); }
    }
}
