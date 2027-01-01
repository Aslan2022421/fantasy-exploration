using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 門外的掛牌、在屋子裡時上方寫的地方（Signboards）
public class SignboardTests
{
    public SignboardTests() => TestData.Load();

    private static List<GameObject> Signs(Zone z) => z.AllObjects().Where(o => o.HasPart<Signboard>()).ToList();

    [Fact]
    public void 每間房子門外一塊_不擋路_住家寫住在裡面的人()
    {
        for (var seed = 1; seed <= 3; seed++)
        {
            var g = new GameState(seed);
            foreach (var v in g.World.Villages.Take(4).ToList())
            {
                g.GoTo(v.x, v.y);
                var (zone, plan, signs) = (g.Zone, VillagePlan.Of(g.World, v.x, v.y), Signs(g.Zone));
                Assert.Equal(plan.Houses.Count(h => Signboards.TextOf(zone, h) != ""), signs.Count);
                Assert.All(signs, s =>
                {
                    Assert.Null(plan.HouseAt(s.X, s.Y));
                    Assert.False(s.GetPart<Physics>()!.Solid);
                    Assert.Equal($"掛牌：{s.GetPart<Signboard>()!.Text}", s.Name);
                    var door = s.GetPart<Signboard>()!.Door.Split(',').Select(int.Parse).ToArray();
                    Assert.InRange(Math.Max(Math.Abs(door[0] - s.X), Math.Abs(door[1] - s.Y)), 1, 4);
                });
                // 住在這一層的人，名字都寫在某一塊牌上；開店的寫行業
                foreach (var o in zone.Creatures.Where(o => o.HasPart<Talker>() && o.GetPart<Brain>() is { BedX: >= 0, BedUp: false }))
                {
                    var b = o.GetPart<Brain>()!;
                    if (plan.HouseAt(b.BedX, b.BedY) is { IsHome: true }) Assert.Contains(signs, s => s.Name.Contains(Person.Of(o).Name) && s.Name.EndsWith("的家"));
                }
                // 鐵匠鋪、穀倉這些都叫得出名字
                Assert.All(plan.Houses.Where(h => !h.IsHome && h.Use != "BurntHouse"), h => Assert.NotEqual("", Signboards.TextOf(zone, h)));
            }
        }
    }

    // 重要地點清單：只有看過的掛牌才算，旅店、每一家店、村長家都認得出門在哪、誰在顧
    [Fact]
    public void 看過掛牌才認得那是什麼店()
    {
        var g = new GameState(1);
        var plan = VillagePlan.Of(g.World, g.Zone.WX, g.Zone.WY);
        var signs = Signs(g.Zone);
        foreach (var s in signs) g.Seen[s.X, s.Y] = false;
        Assert.Empty(g.SeenShops());
        foreach (var s in signs) g.Seen[s.X, s.Y] = true;
        var shops = g.SeenShops().ToList();
        // 住家只有村長那一間，穀倉這些不是店的不列
        Assert.Equal(plan.Houses.Count(h => h.Use == VillageBuilder.Innkeeper || VillageTrades.ShopsOf(g.World, g.Zone.WX, g.Zone.WY).Contains(h.Use)) + 1, shops.Count);
        Assert.All(shops, s => Assert.True(s.Door.HasPart<Door>()));
        var inn = shops.Single(s => s.Text == "旅店");
        Assert.Equal("Innkeeper", inn.Keeper!.Blueprint);
        Assert.True(plan.HouseOf(VillageBuilder.Innkeeper)!.OnWall(inn.Door.X, inn.Door.Y));
        Assert.Single(shops, s => s.Keeper?.Blueprint == "VillageElder");
        Assert.Single(shops, s => s.Keeper?.Blueprint == "Blacksmith" && s.Text == "鐵匠鋪");
    }

    [Fact]
    public void 進屋寫是誰的家_出來寫地名()
    {
        var g = new GameState(1);
        Assert.Equal(g.Zone.Location, g.PlaceHere);
        var elder = g.Zone.Creatures.Single(o => o.Blueprint == "VillageElder");
        var home = VillagePlan.Of(g.World, g.Zone.WX, g.Zone.WY).Houses[0];
        var (x, y) = home.Cells.First(p => !home.OnWall(p.x, p.y) && g.Zone.CanEnter(g.Player, p.x, p.y));
        g.Zone.TryMove(g.Player, x, y);
        Assert.Equal($"{Person.Of(elder).Name}的家", g.PlaceHere);
    }

    [Fact]
    public void 沒有掛牌的舊存檔讀進來就補上_再讀一次不會多()
    {
        var g = new GameState(2);
        var count = Signs(g.Zone).Count;
        Assert.True(count > 0);
        foreach (var s in Signs(g.Zone)) g.Zone.Remove(s);
        g = ConditionTests.Reload(g);
        Assert.Equal(count, Signs(g.Zone).Count);
        g = ConditionTests.Reload(g);
        Assert.Equal(count, Signs(g.Zone).Count);
        // 打壞一塊不會長回來
        g.Zone.Remove(Signs(g.Zone)[0]);
        Assert.Equal(count - 1, Signs(ConditionTests.Reload(g).Zone).Count);
    }

    [Fact]
    public void 別的村子已經有人用的名字不再取()
    {
        var zm = new ZoneManager(4);
        var names = zm.Villages.Take(8).SelectMany(v => zm.GetZone(v.x, v.y, Zone.SurfaceZ).Creatures.Where(o => o.HasPart<Talker>()).Select(o => (Person.Of(o).Name, o.GetPart<Species>()!.Race))).ToList();
        // 名單還沒用完的種族都不重複
        foreach (var race in names.GroupBy(n => n.Race).Where(r => r.Count() * 2 < Names.People(r.Key).Count))
            Assert.Equal(race.Count(), race.Select(n => n.Name).Distinct().Count());
    }
}
