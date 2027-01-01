using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 採礦村郊外的礦挖掉之後：村民指的路、託的事、熔爐都跟著變（ZoneManager.MinedOut）
public class MinedOutTests
{
    public MinedOutTests() => TestData.Load();

    private const string Gone = "上面的都挖完了。還想挖，得到底下的洞裡去找。";

    private static List<GameObject> Rocks(Zone z, string ore) => z.AllObjects().Where(o => o.GetPart<OreRock>()?.Ore == ore).ToList();

    private static string Living(GameState g)
    {
        var c = new Conversation(g, ErrandTests.Elder(g));
        c.Options.Single(r => r.Label == Speech.Say("you.living", null)).Do();
        return c.Text;
    }

    // 有熔爐、託了送礦石的採礦村
    private static (GameState G, Quest Q, (int x, int y) Home) Village()
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.Where(v => VillageTrades.LivelihoodOf(g.World, v.x, v.y) == VillageTrades.Mining
                && g.World.SettlementAt(v.x, v.y)!.Kind == SettlementKind.Village && VillagePlan.Of(g.World, v.x, v.y).HouseOf("SmelterHouse") != null).ToList())
            {
                g.GoTo(v.x, v.y);
                if (g.OfferQuest(q => q.Kind == QuestKind.Goods) is { } q) return (g, q, v);
            }
        }
        throw new InvalidOperationException("找不到");
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 剩別種礦_剩另一區有_全部挖光_說的做的都對得上()
    {
        var (g, q, home) = Village();
        TestData.NeverTired(g);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        var town = g.World.SettlementAt(home.x, home.y)!;
        var ore = VillageTrades.ProductOf(g.World, home.x, home.y, VillageTrades.Mining);
        Assert.Equal(ore, q.Item);
        var around = ZoneManager.OutskirtsOf(town);
        Zone At((int x, int y) p) => g.World.GetZone(p.x, p.y, Zone.SurfaceZ);
        var smelter = g.Zone.AllObjects().Single(o => o.Blueprint == "Smelter");

        // 一開始：指得出方向，那裡真的有
        Assert.Contains("要挖礦？出", Living(g));
        Assert.Contains(around, p => Living(g).Contains($"往{GameState.Compass(p.x - home.x, p.y - home.y)}走，地面上就看得到。") && Rocks(At(p), ore).Count > 0);
        Assert.False(g.World.MinedOut(town) || WorkHouses.IsIdle(g.World, smelter));

        // 只留兩區有主礦，其中一區挖到剩別種礦：改指另一區
        var first = around.First(p => g.World.PromisesMine(p.x, p.y));
        var second = around.First(p => p != first && GameState.Compass(p.x - home.x, p.y - home.y) != GameState.Compass(first.x - home.x, first.y - home.y));
        foreach (var p in around.Where(p => p != first)) foreach (var r in Rocks(At(p), ore)) r.Zone!.Remove(r);
        var (sx, sy) = (from x in Enumerable.Range(3, 70) from y in Enumerable.Range(3, 18) where At(second).ObjectsAt(x, y).All(o => o.HasTag("Floor")) select (x, y)).First();
        At(second).Add(GameObjectFactory.Create(OreBuilder.BlueprintOf(ore)), sx, sy);
        foreach (var r in Rocks(At(first), ore))
        {
            var (x, y) = (r.X, r.Y);
            At(first).Remove(r);
            At(first).Add(GameObjectFactory.Create("StoneRock"), x, y);
        }
        Assert.False(g.World.HoldsOre(first.x, first.y, ore));
        Assert.True(g.World.HoldsOre(first.x, first.y, "Stone"));
        Assert.Contains($"往{GameState.Compass(second.x - home.x, second.y - home.y)}走，地面上就看得到。", Living(g));
        Assert.Contains(g.OffersHere, o => o.Kind == QuestKind.Goods);
        Assert.False(WorkHouses.IsIdle(g.World, smelter));

        // 先接下，再全部挖光
        q = g.OffersHere.Single(o => o.Kind == QuestKind.Goods);
        g.AcceptQuest(q);
        foreach (var r in Rocks(At(second), ore)) At(second).Remove(r);
        Assert.True(g.World.MinedOut(town));
        Assert.Contains(Gone, Living(g));
        Assert.DoesNotContain("要挖礦？", Living(g));
        Assert.StartsWith("挖礦，大家都是去挖", Living(g));
        // 已經接的照樣在、東西還在身上
        Assert.Same(q, g.CurrentQuest);
        Assert.NotNull(g.HeldFor(q));

        // 熔爐停工：沒有人再去顧爐子
        Assert.True(WorkHouses.IsIdle(g.World, smelter));
        foreach (var o in g.Zone.Creatures.Where(o => o.HasEffect<WorkingEffect>()).ToList()) o.RemoveEffect(o.GetEffect<WorkingEffect>()!);
        for (var i = 0; i < 300 && g.Now.IsDay; i++)
        {
            g.Wait();
            Assert.DoesNotContain(g.Zone.Creatures, o => o.GetEffect<WorkingEffect>()?.Does == "看著爐火");
        }

        // 存讀檔後還是一樣
        var back = ConditionTests.Reload(g);
        Assert.True(back.World.MinedOut(back.World.SettlementAt(home.x, home.y)!));
        Assert.Contains(Gone, Living(back));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 還沒接的送礦委託_挖光就收回_不再託()
    {
        var (g, q, home) = Village();
        var town = g.World.SettlementAt(home.x, home.y)!;
        foreach (var p in ZoneManager.OutskirtsOf(town))
            foreach (var r in Rocks(g.World.GetZone(p.x, p.y, Zone.SurfaceZ), q.Item)) r.Zone!.Remove(r);
        Assert.True(g.World.MinedOut(town));
        Assert.DoesNotContain(g.OffersHere, o => o.Kind == QuestKind.Goods);
        for (var i = 0; i < 6; i++)
        {
            foreach (var o in g.OffersHere.ToList()) { (o.TurnedIn, o.EndTurn) = (true, -100_000); g.Quests.Add(o); }
            g.Offers.Clear();
            Assert.DoesNotContain(g.OffersHere, o => o.Kind == QuestKind.Goods);
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 還沒接的採礦委託_說好的那裡挖光就收回_接了的不受影響()
    {
        var (g, q) = ErrandTests.Offered(QuestKind.Gather, q => GameState.IsOre(q.Item));
        var at = q.Source.Split('.').Select(int.Parse).ToArray();
        void Clear(int z)
        {
            foreach (var (x, y) in from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3) select (at[0] + dx, at[1] + dy))
                if (z == Zone.SurfaceZ || g.World.HasStairsDown(x, y, Zone.SurfaceZ))
                    foreach (var r in Rocks(g.World.GetZone(x, y, z), q.Item)) r.Zone!.Remove(r);
        }
        Assert.Contains(g.OffersHere, o => o == q);
        Clear(Zone.SurfaceZ);
        Clear(Zone.SurfaceZ + 1);
        Assert.DoesNotContain(g.OffersHere, o => o == q);
        // 先接下的照樣在
        g.AcceptQuest(q);
        Assert.Contains(g.Quests, o => o == q && !o.TurnedIn);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 郊外都蓋滿的大聚落_熔爐照舊開工_試生成的地底跟走進去一樣()
    {
        var (full, below) = (0, 0);
        foreach (var seed in Enumerable.Range(1, 4))
        {
            var zm = new ZoneManager(seed);
            foreach (var s in zm.Villages.Select(v => zm.SettlementAt(v.x, v.y)!))
            {
                if (VillageTrades.LivelihoodOf(zm, s.Home.x, s.Home.y) != VillageTrades.Mining) { Assert.False(zm.MinedOut(s)); continue; }
                if (ZoneManager.OutskirtsOf(s).Count == 0) { full++; Assert.False(zm.MinedOut(s)); continue; }
                var ore = OreBuilder.MainOre(zm.TerrainAt(s.Home.x, s.Home.y));
                foreach (var p in ZoneManager.OutskirtsOf(s))
                {
                    var told = zm.HoldsOreBelow(p.x, p.y, ore);
                    if (!zm.HasStairsDown(p.x, p.y, Zone.SurfaceZ)) { Assert.False(told); continue; }
                    Assert.False(zm.Zones.ContainsKey(ZoneManager.MakeId(p.x, p.y, Zone.SurfaceZ + 1)));
                    Assert.Equal(told, Rocks(zm.GetZone(p.x, p.y, Zone.SurfaceZ + 1), ore).Count > 0);
                    below++;
                }
            }
        }
        Assert.True(below >= 5, $"{full} {below}");
    }
}
