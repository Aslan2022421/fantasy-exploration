using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 一、兩隻狼或哥布林跑進聚落的委託：附近有來源才有、接下才放、解決後隔 30 天、村民打倒的也算
public class IntruderTests
{
    public IntruderTests() => TestData.Load();

    private static bool IsIntruders(Quest? q) => q is { Kind: QuestKind.Slay or QuestKind.Fetch, SiteId: "" };

    private static (GameState g, Quest q) Offered() => Enumerable.Range(0, 80).Select(s => new GameState(s)).Select(g => (g, q: g.OfferQuest(q => IsIntruders(q) && q.Target == "Wolf"))).First(t => t.q != null)!;

    private static Zone Hunted(GameState g, Quest q)
    {
        var at = q.HuntZone.Split('.').Select(int.Parse).ToArray();
        return g.World.GetZone(at[0], at[1], at[2]);
    }

    // 每個聚落都問一次：有來源才列，列出來的跟附近的巢穴、地形對得上
    [Fact]
    [Trait("Speed", "Slow")]
    public void 附近有巢穴或會出現狼群的地形才有()
    {
        var (some, none) = (0, 0);
        for (var seed = 1; seed <= 3; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.ToList())
            {
                g.GoTo(v.x, v.y);
                bool Near(string owner) => g.World.Lairs.All.Any(l => l.Owner == owner && Math.Max(Math.Abs(l.WX - v.x), Math.Abs(l.WY - v.y)) <= 4);
                var grass = (from dx in new[] { -3, 0, 3 } from dy in new[] { -3, 0, 3 } where ZoneManager.Exists(v.x + dx, v.y + dy, Zone.SurfaceZ)
                    select g.World.WildAt(v.x + dx, v.y + dy)).Any(land => land is "WorldGrassland" or "WorldTaiga");
                var kinds = g.IntrudersNear();
                Assert.Equal(Near("Wolf") || grass, kinds.Contains("Wolf"));
                Assert.Equal(Near("Goblin"), kinds.Contains("Goblin"));
                if (kinds.Count > 0) some++;
                else
                {
                    none++;
                    Assert.DoesNotContain(g.OffersHere, IsIntruders);
                }
            }
        }
        Assert.True(some > 0 && none > 0, $"{some}、{none}");
    }

    [Fact]
    public void 接下才放_一到兩隻_在自己的郊外()
    {
        var (g, q) = Offered();
        Assert.InRange(q.Need, 1, 2);
        Assert.Contains("跑進聚落", q.Text);
        var there = Hunted(g, q);
        Assert.Equal((g.Zone.WX, g.Zone.WY), g.World.SettlementAt(there.WX, there.WY)!.Home);
        Assert.Null(g.World.HomeOf(there.WX, there.WY));
        Assert.DoesNotContain(there.Creatures, g.IsHostile);
        g.AcceptQuest(q);
        var pack = there.Creatures.Where(g.IsHostile).ToList();
        Assert.Equal(q.Need, pack.Count);
        Assert.All(pack, o => Assert.Equal((q.Target, q.Id.ToString()), (o.Blueprint, o.Tags[GameState.IntruderTag])));
    }

    [Fact]
    public void 解決後三十天內不再有_過了才有()
    {
        var (g, q) = Offered();
        g.AcceptQuest(q);
        q.Progress = q.Need;
        g.TurnInQuest(q);
        Assert.Empty(g.IntrudersNear());
        // 一直換著託別的事，三十天內也輪不到
        for (var i = 0; i < 20; i++)
        {
            var next = g.OffersHere;
            Assert.DoesNotContain(next, IsIntruders);
            foreach (var o in next) o.TurnedIn = true;
            g.Quests.AddRange(next);
            g.Offers.Clear();
        }
        var deed = g.Deeds.Last(d => d.Kind == DeedKind.Slay);
        deed.Turn -= GameState.IntruderDays * Calendar.TurnsPerDay - 1;
        Assert.Empty(g.IntrudersNear());
        deed.Turn -= 1;
        Assert.Contains(q.Target, g.IntrudersNear());
    }

    [Fact]
    public void 村民打倒的也算處理掉_讀檔之後照樣算()
    {
        var (g, q) = Offered();
        g.AcceptQuest(q);
        g = ConditionTests.Reload(g);
        q = g.CurrentQuest!;
        var villager = g.Zone.Creatures.First(o => o.Blueprint == "Villager");
        foreach (var o in Hunted(g, q).Creatures.Where(o => o.Tags.ContainsKey(GameState.IntruderTag)).ToList()) Damage.Deal(o, 1000, villager);
        Assert.True(q.Ready);
        // 別處的同一種被別人打倒不算
        q.Progress = 0;
        var other = GameObjectFactory.Create(q.Target);
        var (dx, dy) = TestData.FreeDir(g);
        g.Zone.Add(other, g.Player.X + dx, g.Player.Y + dy);
        Damage.Deal(other, 1000, villager);
        Assert.Equal(0, q.Progress);
    }
}
