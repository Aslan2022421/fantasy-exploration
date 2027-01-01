using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 採礦村郊外的礦工（GameState.Miners）
public class MinerTests
{
    public MinerTests() => TestData.Load();

    private static string Ore(GameState g) => OreBuilder.MainOre(g.World.TerrainAt(g.Zone.WX, g.Zone.WY));
    private static List<GameObject> Rocks(GameState g) => g.Zone.AllObjects().Where(o => o.GetPart<OreRock>()?.Ore == Ore(g)).ToList();
    private static List<GameObject> Folk(GameState g) => g.Zone.Creatures.Where(o => o.Blueprint == "Villager" && !o.IsDead).ToList();
    private static bool Mines(GameObject o) => o.GetEffect<WorkingEffect>() is { Ore.Length: > 0 };
    private static bool Beside(GameState g, GameObject o) => Rocks(g).Any(r => Math.Max(Math.Abs(r.X - o.X), Math.Abs(r.Y - o.Y)) <= 1);

    // 第一個採礦村郊外說好有主礦的那一區；冒險者站在角落不擋路
    private static GameState Site(int seed = 1)
    {
        var g = new GameState(seed);
        TestData.NeverTired(g);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        var p = g.World.Villages.Where(v => VillageTrades.LivelihoodOf(g.World, v.x, v.y) == VillageTrades.Mining)
            .SelectMany(v => ZoneManager.OutskirtsOf(g.World.SettlementAt(v.x, v.y)!)).First(p => g.World.PromisesMine(p.x, p.y));
        g.GoTo(p.x, p.y);
        Assert.NotEmpty(Rocks(g));
        return g;
    }

    private static void Until(GameState g, Func<bool> done, int most = 600)
    {
        for (var i = 0; i < most && !done(); i++) g.Wait();
        Assert.True(done());
    }

    // 再擺一塊主礦在離原本的礦遠一點的空地上
    private static GameObject Another(GameState g)
    {
        var old = Rocks(g);
        bool Free(int x, int y) => g.Zone.ObjectsAt(x, y).All(o => o.HasTag("Floor") && !o.IsWater && o.GetPart<Physics>()?.Solid != true);
        var (x, y) = (from cx in Enumerable.Range(5, Zone.Width - 10) from cy in Enumerable.Range(4, Zone.Height - 8)
            where GameState.Neighbors(cx, cy).Append((x: cx, y: cy)).All(n => Free(n.x, n.y)) && old.All(r => Math.Max(Math.Abs(r.X - cx), Math.Abs(r.Y - cy)) > 6)
                && Pathfinder.Toward(g.Zone, Folk(g)[0], cx + 1, cy, true, _ => true) != null select (cx, cy)).First();
        var rock = GameObjectFactory.Create(OreBuilder.BlueprintOf(Ore(g)));
        g.Zone.Add(rock, x, y);
        return rock;
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 有主礦的郊外一定有村民()
    {
        var looked = 0;
        foreach (var seed in Enumerable.Range(1, 4))
        {
            var zm = new ZoneManager(seed);
            foreach (var v in zm.Villages.Where(v => VillageTrades.LivelihoodOf(zm, v.x, v.y) == VillageTrades.Mining))
                foreach (var p in ZoneManager.OutskirtsOf(zm.SettlementAt(v.x, v.y)!).Where(p => zm.HoldsOre(p.x, p.y, OreBuilder.MainOre(zm.TerrainAt(v.x, v.y)))))
                {
                    looked++;
                    var folk = zm.GetZone(p.x, p.y, Zone.SurfaceZ).Creatures.Where(o => o.Blueprint == "Villager").ToList();
                    Assert.InRange(folk.Count, 1, VillageOutskirts.MostVillagers);
                    Assert.All(folk, o =>
                    {
                        Assert.Equal(Factions.OfVillage(v.x, v.y), o.GetPart<Brain>()!.Faction);
                        Assert.NotEqual("", o.GetPart<Person>()!.Name);
                    });
                }
        }
        Assert.True(looked >= 5, $"{looked}");
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 白天站在主礦旁邊工作_一格一個人_不敲壞也不生出礦_不隨便走_天黑收工()
    {
        var g = Site();
        // 湊到四個人
        while (Folk(g).Count < 4)
        {
            var (x, y) = GameState.Neighbors(Folk(g)[0].X, Folk(g)[0].Y).First(n => g.Zone.CanEnter(Folk(g)[0], n.x, n.y));
            var more = GameObjectFactory.Create("Villager");
            more.GetPart<Brain>()!.Faction = Folk(g)[0].GetPart<Brain>()!.Faction;
            g.Zone.Add(more, x, y);
        }
        var rocks = Rocks(g).Select(r => (r, r.Stat(Stats.Hitpoints))).ToList();
        int Carried() => Folk(g).Sum(o => o.GetPart<Inventory>()!.Objects.Where(i => i.Blueprint == Ore(g)).Sum(i => i.Count));
        var (had, busy, looked) = (Carried(), 0, 0);
        while (g.Now.IsDay)
        {
            g.Wait();
            foreach (var o in Folk(g))
            {
                var b = o.GetPart<Brain>()!;
                Assert.True(b.WanderX < 0 && b.StrollSteps == 0);
                looked++;
                if (!Mines(o)) continue;
                busy++;
                Assert.True(Beside(g, o));
                Assert.Equal("挖礦", o.GetEffect<WorkingEffect>()!.Name);
            }
            Assert.Equal(Folk(g).Count, Folk(g).Select(o => (o.X, o.Y)).Distinct().Count());
        }
        Assert.True(busy > looked / 2, $"{busy}/{looked}");
        Assert.Equal(had, Carried());
        Assert.All(rocks, r => Assert.Equal(r.Item2, r.r.Stat(Stats.Hitpoints)));
        Until(g, () => !Folk(g).Any(Mines), 30);
    }

    [Fact]
    public void 工作中礦岩沒了_換同一區的另一處_都沒了就收工()
    {
        var g = Site();
        var next = Another(g);
        foreach (var o in Folk(g).Skip(1)) g.Zone.Remove(o);
        var who = Folk(g).Single();
        Until(g, () => Mines(who));
        var near = Rocks(g).Where(r => Math.Max(Math.Abs(r.X - who.X), Math.Abs(r.Y - who.Y)) <= 1).ToList();
        var other = near.Contains(next) ? Rocks(g).Except(near).First() : next;
        foreach (var r in Rocks(g).Where(r => r != other)) g.Zone.Remove(r);
        g.Wait();
        Assert.False(Mines(who));
        // 中間存讀檔也照樣
        g = ConditionTests.Reload(g);
        who = Folk(g).Single();
        Until(g, () => Mines(who), 250);
        Assert.Equal(1, Math.Max(Math.Abs(other.X - who.X), Math.Abs(other.Y - who.Y)));

        foreach (var r in Rocks(g)) g.Zone.Remove(r);
        g.Wait();
        for (var i = 0; i < 200; i++)
        {
            Assert.False(Mines(who));
            Assert.NotEqual("Mine", who.GetPart<Brain>()!.Errand);
            g.Wait();
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 走到一半或剛到的時候礦岩沒了_不對著空地挖()
    {
        foreach (var left in new[] { 6, 1 })
        {
            var g = Site();
            foreach (var o in Folk(g).Skip(1)) g.Zone.Remove(o);
            var who = Folk(g).Single();
            var brain = who.GetPart<Brain>()!;
            Until(g, () => brain.Errand == "Mine" && Math.Max(Math.Abs(brain.ErrandX - who.X), Math.Abs(brain.ErrandY - who.Y)) <= left && !Mines(who));
            foreach (var r in Rocks(g)) g.Zone.Remove(r);
            for (var i = 0; i < 60; i++)
            {
                g.Wait();
                Assert.False(Mines(who));
                Assert.NotEqual("Mine", brain.Errand);
            }
        }
    }

    [Fact]
    public void 路被擋住只是這次不去_通了照樣去()
    {
        var g = Site();
        foreach (var o in Folk(g).Skip(1)) g.Zone.Remove(o);
        var who = Folk(g).Single();
        foreach (var w in who.Effects.OfType<WorkingEffect>().ToList()) who.RemoveEffect(w);
        who.GetPart<Brain>()!.Errand = "";
        who.GetPart<Brain>()!.BusyUntil = 0;
        var (x, y) = (from cx in Enumerable.Range(3, Zone.Width - 6) from cy in Enumerable.Range(3, Zone.Height - 6)
            where g.Zone.CanEnter(who, cx, cy) && Rocks(g).All(r => Math.Max(Math.Abs(r.X - cx), Math.Abs(r.Y - cy)) > 5)
                && Pathfinder.Toward(g.Zone, who, cx, cy, true, _ => true) != null select (cx, cy)).First();
        g.Zone.TryMove(who, x, y);
        var walls = new List<GameObject>();
        foreach (var n in GameState.Neighbors(x, y).ToList())
        {
            walls.Add(GameObjectFactory.Create("Rock"));
            g.Zone.Add(walls[^1], n.x, n.y);
        }
        for (var i = 0; i < 100; i++) { g.Wait(); Assert.Equal((x, y, false), (who.X, who.Y, Mines(who))); }
        foreach (var w in walls) g.Zone.Remove(w);
        Until(g, () => Mines(who));
    }
}
