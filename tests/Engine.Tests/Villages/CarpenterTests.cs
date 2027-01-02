using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 木匠（VillageTrades、data/populations/Village.xml）
public class CarpenterTests
{
    public CarpenterTests() => TestData.Load();

    private static List<GameObject> Carpenters(Zone z) => z.Creatures.Where(o => o.Blueprint == "Carpenter").ToList();

    [Fact]
    [Trait("Speed", "Slow")]
    public void 開局村一定有一個木匠_在有工作台的屋子裡_沒有多的鐵砧()
    {
        var outside = 0;
        for (var seed = 1; seed <= 20; seed++)
        {
            var zone = new GameState(seed).Zone;
            var who = Assert.Single(Carpenters(zone));
            Assert.True(who.HasPart<Species>());
            Assert.NotEqual("", Person.Of(who).Name);
            Assert.Single(zone.AllObjects(), o => o.Blueprint == "Anvil");
            var room = VillageBuilder.Rooms(zone, elders: true).FirstOrDefault(r => r.Contains((who.X, who.Y)));
            if (room == null) { outside++; continue; }
            var things = room.SelectMany(p => zone.ObjectsAt(p.x, p.y)).ToList();
            Assert.Contains(things, o => o.Blueprint == "Workbench");
            Assert.All(things.Where(o => o.Blueprint is "Workbench" or "Table" or "Basket"), o => Assert.Equal(Factions.OfVillage(zone.WX, zone.WY), o.Owner));
        }
        Assert.InRange(outside, 0, 3);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 其他村的木匠約兩成五()
    {
        var found = Enumerable.Range(1, 6).AsParallel().SelectMany(seed =>
        {
            var zm = new ZoneManager(seed);
            return zm.Villages.Skip(1).Select(v => Carpenters(zm.GetZone(v.x, v.y, Zone.SurfaceZ)).Count).ToList();
        }).ToList();
        Assert.True(found.Count > 100);
        Assert.All(found, n => Assert.InRange(n, 0, 1));
        Assert.InRange(found.Average(), 0.17, 0.33);
    }

    [Fact]
    public void 賣弓_木箭_木盾_一種木材兩到四段()
    {
        var kinds = new HashSet<string>();
        for (var seed = 1; seed <= 20; seed++)
        {
            var bag = GameObjectFactory.Create("Carpenter", new Random(seed)).GetPart<Inventory>()!.Objects;
            int Count(string blueprint) => bag.Where(o => o.Blueprint == blueprint).Sum(o => o.Count);
            Assert.InRange(Count("ShortBow"), 3, 4);
            Assert.Equal(1, Count("CompoundBow"));
            Assert.InRange(Count("WoodenArrow"), 30, 50);
            Assert.Equal(1, Count("WoodenShield"));
            var wood = Assert.Single(bag, o => o.Tags.GetValueOrDefault("Material") == "Wood");
            Assert.InRange(wood.Count, 2, 4);
            kinds.Add(wood.Blueprint);
        }
        Assert.Equal("Wood", Assert.Single(kinds));
    }

    [Fact]
    public void 能交易_有自己的話()
    {
        var g = new GameState(5);
        var who = Carpenters(g.Zone).Single();
        var (dx, dy) = TestData.FreeDir(g);
        Assert.True(g.Zone.TryMove(who, g.Player.X + dx, g.Player.Y + dy));
        Assert.True(g.CanTrade(who, out _));
        var talk = new Conversation(g, who);
        Assert.EndsWith("木匠", who.GetPart<Render>()!.DisplayName);
        talk.Options.Single(p => p.Label == "這些東西是哪裡來的？").Do();
        Assert.Contains("木頭", talk.Text);
    }
}
