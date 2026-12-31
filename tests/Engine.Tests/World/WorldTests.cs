using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class WorldTests
{
    public WorldTests() => TestData.Load();

    private static string Picture(Zone z)
    {
        var chars = new char[Zone.Width * Zone.Height];
        for (var y = 0; y < Zone.Height; y++)
            for (var x = 0; x < Zone.Width; x++)
                chars[y * Zone.Width + x] = z.TopRender(x, y)!.RenderString[0];
        return new string(chars);
    }

    private static void Teleport(GameState g, int x, int y)
    {
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, x, y);
    }

    [Fact]
    public void 同一個世界種子_同一區生成一樣_不同區不一樣()
    {
        var a = new ZoneManager(7).GetZone(2, 3, Zone.SurfaceZ);
        var b = new ZoneManager(7).GetZone(2, 3, Zone.SurfaceZ);
        var c = new ZoneManager(7).GetZone(3, 3, Zone.SurfaceZ);
        Assert.Equal(Picture(a), Picture(b));
        Assert.NotEqual(Picture(a), Picture(c));
    }

    [Fact]
    public void 地表往下的樓梯與地下往上的樓梯在同一格()
    {
        var zm = new ZoneManager(4);
        // 九區都有建築的沒有洞口
        var (wx, wy) = zm.Villages.Select(v => zm.VillageCave(v.x, v.y)).First(c => c != null)!.Value;
        var down = zm.GetZone(wx, wy, 10).AllObjects().Single(o => o.HasPart<StairsDown>());
        var up = zm.GetZone(wx, wy, 11).AllObjects().Single(o => o.HasPart<StairsUp>());
        Assert.Equal((down.X, down.Y), (up.X, up.Y));
    }

    [Fact]
    public void 樹與岩石擋路_岩石擋視線()
    {
        var z = new Zone();
        z.Add(GameObjectFactory.Create("OakTree"), 5, 5);
        z.Add(GameObjectFactory.Create("Rock"), 12, 10);
        var me = GameObjectFactory.Create("Adventurer");
        z.Add(me, 4, 5);
        Assert.False(z.TryMove(me, 5, 5));
        Assert.True(z.TryMove(me, 4, 6));
        var v = Fov.Compute(z, 10, 10, 8);
        Assert.True(v[12, 10]);
        Assert.False(v[14, 10]);
    }

    [Fact]
    public void 下樓再上樓回到同一格()
    {
        var g = new GameState(4);
        var (cx, cy) = g.World.VillageCave(g.World.Villages[0].x, g.World.Villages[0].y)!.Value;
        g.GoTo(cx, cy);
        var stairs = g.Zone.AllObjects().Single(o => o.HasPart<StairsDown>());
        Teleport(g, stairs.X, stairs.Y);
        Assert.False(g.Climb(down: false));
        Assert.True(g.Climb(down: true));
        Assert.Equal(11, g.Zone.Z);
        Assert.EndsWith("，地下第1層", g.Log[^1]);
        Assert.True(g.Climb(down: false));
        Assert.Equal(10, g.Zone.Z);
        Assert.Equal((stairs.X, stairs.Y), (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 走出地圖右邊_到隔壁區的左邊()
    {
        var g = new GameState(5);
        var (wx, wy) = (g.Zone.WX, g.Zone.WY);
        var y = Enumerable.Range(0, Zone.Height).First(yy =>
            g.Zone.CanEnter(g.Player, Zone.Width - 1, yy) &&
            g.World.GetZone(wx + 1, wy, 10).CanEnter(g.Player, 0, yy));
        Teleport(g, Zone.Width - 1, y);
        g.PlayerStep(1, 0);
        Assert.Equal((wx + 1, wy), (g.Zone.WX, g.Zone.WY));
        Assert.Equal((0, y), (g.Player.X, g.Player.Y));
        Assert.Same(g.Zone, g.Player.Zone);
    }

    [Fact]
    public void 走出地圖邊緣_敵人攻擊_不敵對換位_被擋寫訊息_世界盡頭不能走()
    {
        var g = new GameState(5);
        var here = g.Zone;
        var next = g.World.GetZone(here.WX + 1, here.WY, Zone.SurfaceZ);
        foreach (var z in new[] { here, next })
            foreach (var o in z.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
                z.Remove(o);
        Teleport(g, Zone.Width - 1, 12);
        // 被樹擋住：寫被誰擋住，不花時間
        var tree = GameObjectFactory.Create("OakTree");
        next.Add(tree, 0, 12);
        var seg = g.Actions.Segments;
        g.PlayerStep(1, 0);
        Assert.Equal("被橡樹擋住了。", g.Log[^1]);
        Assert.Equal(seg, g.Actions.Segments);
        Assert.Same(here, g.Zone);
        // 不敵對的生物：跨區換位，花一步的時間
        next.Remove(tree);
        var goat = GameObjectFactory.Create("Goat");
        goat.RemovePart(goat.GetPart<Brain>()!);
        next.Add(goat, 0, 12);
        g.PlayerStep(1, 0);
        Assert.Same(next, g.Zone);
        Assert.Equal((0, 12), (g.Player.X, g.Player.Y));
        Assert.Equal((Zone.Width - 1, 12), (goat.X, goat.Y));
        Assert.Same(here, goat.Zone);
        Assert.Equal(seg + ActionManager.SegmentsPerTurn, g.Actions.Segments);
        // 敵對的生物：攻擊，花一個動作，不過去
        Teleport(g, Zone.Width - 1, 12);
        var other = g.World.GetZone(next.WX + 1, next.WY, Zone.SurfaceZ);
        foreach (var o in other.AllObjects().Where(o => o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>()).ToList())
            other.Remove(o);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000;
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 10000;
        other.Add(wolf, 0, 12);
        var seg2 = g.Actions.Segments;
        g.PlayerStep(1, 0);
        Assert.Same(next, g.Zone);
        Assert.Equal(seg2 + ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.Contains(g.Log, l => l.StartsWith("你用銅長劍"));
        // 跨區攻擊的目標在隔壁區，命中圖示不能畫到本區的格子
        for (var i = 0; i < 100 && !g.Log.Any(l => l.Contains("你用銅長劍") && l.Contains("中狼")); i++) g.PlayerStep(1, 0);
        Assert.Contains(g.Log, l => l.Contains("你用銅長劍") && l.Contains("中狼"));
        Assert.DoesNotContain(g.Marks, m => m.X == 0);
        // 世界盡頭：寫不能往那裡走，不花時間
        var edge = g.World.GetZone(0, 0, Zone.SurfaceZ);
        foreach (var o in edge.AllObjects().Where(o => o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>()).ToList())
            edge.Remove(o);
        typeof(GameState).GetProperty("Zone")!.SetValue(g, edge);
        edge.Remove(g.Player);
        edge.Add(g.Player, 0, 12);
        var seg3 = g.Actions.Segments;
        g.PlayerStep(-1, 0);
        Assert.Equal("不能往那裡走。", g.Log[^1]);
        Assert.Equal(seg3, g.Actions.Segments);
        Assert.Equal((0, 12), (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 跨區換位_出生地改成新的那一格_超重還能攻擊隔壁區但不能換位()
    {
        var g = new GameState(5);
        var here = g.Zone;
        var next = g.World.GetZone(here.WX + 1, here.WY, Zone.SurfaceZ);
        foreach (var z in new[] { here, next })
            foreach (var o in z.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
                z.Remove(o);
        Teleport(g, Zone.Width - 1, 12);
        var elder = GameObjectFactory.Create("VillageElder");
        next.Add(elder, 0, 12);
        var heavy = GameObjectFactory.Create("Club");
        heavy.GetPart<Physics>()!.Weight = 500;
        g.Bag.Objects.Add(heavy);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.PlayerStep(1, 0);
        Assert.Same(here, g.Zone);
        Assert.Equal(0, g.Actions.Segments);
        next.Remove(elder);
        var wolf = GameObjectFactory.Create("Wolf");
        next.Add(wolf, 0, 12);
        g.PlayerStep(1, 0);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        if (!wolf.IsDead) next.Remove(wolf);
        g.Bag.Objects.Remove(heavy);
        next.Add(elder, 0, 12);
        g.PlayerStep(1, 0);
        Assert.Same(next, g.Zone);
        var brain = elder.GetPart<Brain>()!;
        Assert.Equal((Zone.Width - 1, 12), (brain.HomeX, brain.HomeY));
    }

    // 狼和冒險者中間隔一道開口在另一頭的樹牆（看得到、走不過去），狼要繞過來
    [Fact]
    public void 敵人會繞過擋路的東西追過來()
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        Teleport(g, 40, 12);
        for (var y = 8; y <= 16; y++) g.Zone.Add(GameObjectFactory.Create("OakTree"), 42, y);
        for (var x = 43; x <= 46; x++)
        {
            g.Zone.Add(GameObjectFactory.Create("OakTree"), x, 8);
            g.Zone.Add(GameObjectFactory.Create("OakTree"), x, 16);
        }
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetPart<Brain>()!.Locked = true;
        g.Zone.Add(wolf, 43, 12);
        var cap = GameObjectFactory.Create("LeatherCap");
        g.Bag.Objects.Add(cap);
        var head = Body.Slots.Single(s => s.Id == "Head");
        for (var i = 0; i < 20 && Math.Max(Math.Abs(wolf.X - 40), Math.Abs(wolf.Y - 12)) > 1; i++)
        {
            g.Equip(cap, head);
            g.Unequip(head);
        }
        Assert.True(Math.Max(Math.Abs(wolf.X - 40), Math.Abs(wolf.Y - 12)) <= 1, $"狼停在 {wolf.X},{wolf.Y}");
    }

    [Fact]
    public void 洞穴從樓梯走得到很多格()
    {
        var world = new ZoneManager(9);
        var (cx, cy) = world.VillageCave(world.Villages[0].x, world.Villages[0].y)!.Value;
        var cave = world.GetZone(cx, cy, 11);
        var up = cave.AllObjects().Single(o => o.HasPart<StairsUp>());
        var seen = new HashSet<(int, int)> { (up.X, up.Y) };
        var queue = new Queue<(int x, int y)>(seen);
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            for (var dx = -1; dx <= 1; dx++)
                for (var dy = -1; dy <= 1; dy++)
                {
                    var n = (x + dx, y + dy);
                    if (!Zone.Inside(n.Item1, n.Item2) || seen.Contains(n)) continue;
                    if (cave.ObjectsAt(n.Item1, n.Item2).Any(o => o.GetPart<Physics>()?.Solid == true)) continue;
                    seen.Add(n);
                    queue.Enqueue(n);
                }
        }
        Assert.True(seen.Count > 150, $"只走得到 {seen.Count} 格");
    }
}
