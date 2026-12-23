using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 一區放哪些生物（data/populations/Creatures.xml、ZoneBuilder）、任務要打的在說好的那一區、報酬三選一
public class PopulationTests
{
    public PopulationTests() => TestData.Load();

    private static List<Zone> Zones(int z, int count)
    {
        var world = new ZoneManager(7);
        return (from x in Enumerable.Range(10, 200) from y in Enumerable.Range(10, 50) where !world.IsVillage(x, y) select (x, y))
            .Take(count).Select(p => world.GetZone(p.x, p.y, z)).ToList();
    }

    private static int Count(Zone z, string blueprint) => z.Creatures.Count(o => o.Blueprint == blueprint);

    [Fact]
    public void 地表的數量照生成表_每區不一樣()
    {
        var zones = Zones(Zone.SurfaceZ, 300);
        double Share(string b) => zones.Count(z => Count(z, b) > 0) / (double)zones.Count;
        // 山羊 95%×50%、狼 95%×25%、哥布林 1−0.91^10
        Assert.InRange(Share("Goat"), 0.39, 0.56);
        Assert.InRange(Share("Wolf"), 0.16, 0.32);
        Assert.InRange(Share("Goblin"), 0.52, 0.70);
        Assert.All(zones, z => Assert.True(Count(z, "Goat") is 0 or (>= 2 and <= 12)));
        Assert.All(zones, z => Assert.InRange(Count(z, "Wolf"), 0, 4));
    }

    [Fact]
    public void 地下越深哥布林越多()
    {
        double Mean(int z) => Zones(z, 25).Average(o => Count(o, "Goblin"));
        double shallow = Mean(11), middle = Mean(26), deep = Mean(46);
        Assert.InRange(shallow, 2, 6);
        Assert.True(shallow * 2 < middle && middle * 1.5 < deep, $"{shallow} {middle} {deep}");
    }

    [Fact]
    public void 一群放在一起()
    {
        var zone = Zones(Zone.SurfaceZ, 1)[0];
        foreach (var o in zone.Creatures.ToList()) zone.Remove(o);
        ZoneBuilder.AddPack(zone, "Goblin", 5, new Random(1));
        var pack = zone.Creatures.ToList();
        Assert.Equal(5, pack.Count);
        Assert.All(pack, o => Assert.InRange(Math.Max(Math.Abs(o.X - pack[0].X), Math.Abs(o.Y - pack[0].Y)), 0, 6));
    }

    [Fact]
    public void 打倒的任務_說好的那一區有足夠的數量()
    {
        var tested = 0;
        for (var seed = 0; seed < 30; seed++)
        {
            var g = new GameState(seed);
            var q = g.OfferQuest();
            if (q.Kind != QuestKind.Slay) continue;
            tested++;
            Assert.Equal(q.HuntZone, g.OfferQuest().HuntZone);
            Assert.Contains(q.Place, q.Text);
            g.AcceptQuest(q);
            Assert.True(Count(g.World.Zones[q.HuntZone], q.Target) >= q.Need);
        }
        Assert.True(tested >= 5);
    }

    [Fact]
    public void 報酬是三樣不同的_再看一次還是一樣_挑哪樣拿哪樣()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var g = new GameState(seed);
            var q = g.OfferQuest();
            g.Quests.Add(q);
            q.Progress = q.Need;
            string[] Names() => g.RewardsOf(q).Select(r => string.Join("、", r.Select(o => o.Name))).ToArray();
            var names = Names();
            Assert.Equal(3, g.RewardsOf(q).Select(r => r[0].Blueprint).Distinct().Count());
            Assert.Equal(names, Names());
            var want = g.RewardsOf(q)[2][0].Blueprint;
            int Have() => g.Bag.Objects.Where(o => o.Blueprint == want).Sum(o => o.Count);
            var before = Have();
            Assert.Equal(names[2], g.TurnInQuest(q, 2));
            Assert.True(Have() > before);
            Assert.True(q.TurnedIn);
        }
    }
}
