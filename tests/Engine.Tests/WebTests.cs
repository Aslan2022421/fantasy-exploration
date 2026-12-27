using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// G6 蛛網：踩到黏住、掙脫破網、蜘蛛不會黏、打死不壞、生成與自動走路繞開
public class WebTests
{
    public WebTests() => TestData.Load();

    private static GameState Field() => ConditionTests.Field();

    [Fact]
    public void 踩到蛛網黏住12回合_難度15_蜘蛛不會黏()
    {
        var g = Field();
        var web = GameObjectFactory.Create("Web");
        g.Zone.Add(web, g.Player.X + 1, g.Player.Y);
        Assert.True(web.HasTag("NoBreak"));
        Assert.False(web.GetPart<Physics>()!.Takeable);
        g.PlayerStep(1, 0);
        Assert.Equal((g.Player.X, g.Player.Y), (web.X, web.Y));
        var stuck = g.Player.GetEffect<StuckEffect>()!;
        Assert.Equal(Web.SaveTarget, stuck.SaveTarget);
        Assert.NotEqual(0, stuck.HeldBy);
        Assert.Equal(web.Id, stuck.HeldBy);
        Assert.InRange(stuck.Duration, Web.StuckTurns - 1, Web.StuckTurns);
        // 12 回合後自己脫困
        for (var i = 0; i < Web.StuckTurns; i++) g.Wait();
        Assert.False(g.Player.HasEffect<StuckEffect>());
        // 蜘蛛有 WebWalker 標籤，踩到網不會黏
        var spider = ConditionTests.Put(g, "CaveSpider", 5, 0, hostile: false);
        Assert.True(spider.HasTag("WebWalker"));
        var other = GameObjectFactory.Create("Web");
        g.Zone.Add(other, spider.X, spider.Y);
        Assert.False(spider.HasEffect<StuckEffect>());
    }

    [Fact]
    public void 掙脫失敗留在網上_成功網就破了()
    {
        // 失敗：難度 99，幾乎都掙脫不開，網還在
        var g = Field();
        var web = GameObjectFactory.Create("Web");
        g.Zone.Add(web, g.Player.X + 1, g.Player.Y);
        g.PlayerStep(1, 0);
        var stuck = g.Player.GetEffect<StuckEffect>()!;
        stuck.SaveTarget = 99;
        stuck.Duration = 50;
        var x = g.Player.X;
        var failed = false;
        for (var i = 0; i < 20 && g.Player.X == x; i++)
        {
            g.PlayerStep(1, 0);
            if (g.Player.X != x) break;
            failed = true;
            Assert.True(g.Player.HasEffect<StuckEffect>());
            Assert.NotNull(web.Zone);
        }
        Assert.True(failed);
        // 成功：難度很低，掙脫以後網從那一格拿掉，寫網破了
        var h = Field();
        var web2 = GameObjectFactory.Create("Web");
        h.Zone.Add(web2, h.Player.X + 1, h.Player.Y);
        h.PlayerStep(1, 0);
        var stuck2 = h.Player.GetEffect<StuckEffect>()!;
        stuck2.SaveTarget = -100;
        stuck2.Duration = 50;
        var start = h.Player.X;
        for (var i = 0; i < 50 && h.Player.X == start; i++) h.PlayerStep(1, 0);
        Assert.Equal(start + 1, h.Player.X);
        Assert.False(h.Player.HasEffect<StuckEffect>());
        Assert.Null(web2.Zone);
        Assert.DoesNotContain(h.Zone.AllObjects(), o => o.HasPart<Web>());
        Assert.Contains("網破了。", h.Log);
    }

    [Fact]
    public void 蛛網生命低於四分之一不會壞掉()
    {
        var g = Field();
        var web = GameObjectFactory.Create("Web");
        g.Zone.Add(web, g.Player.X + 2, g.Player.Y);
        Assert.Equal(50, web.Stat(Stats.Hitpoints));
        // 生命剩 10，已經低於上限四分之一（12.5）；一般東西會壞掉，蛛網有 NoBreak 不會
        Damage.Deal(web, 40);
        Assert.Equal(10, web.Stat(Stats.Hitpoints));
        Assert.NotNull(web.Zone);
        Assert.False(web.IsBroken);
    }

    [Fact]
    public void 自動走路會繞開蛛網_不踩上去()
    {
        var g = new GameState(5, openField: true);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList()) g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        TestData.Look(g);
        g.Actions.VaryEnergy = false;
        var web = GameObjectFactory.Create("Web");
        g.Zone.Add(web, 12, 12);
        Assert.True(g.Zone.WebAt(12, 12));
        Assert.True(g.StartWalkTo(20, 12));
        var n = 0;
        while (g.TickAuto() && n++ < 500) { }
        Assert.Equal((20, 12), (g.Player.X, g.Player.Y));
        Assert.False(g.Player.HasEffect<StuckEffect>());
        Assert.NotNull(web.Zone);
    }

    [Fact]
    public void 蛛網生成_每層1到3張_巨蜘蛛附近一窩2到8張_只放在地面上()
    {
        static Zone FloorZone()
        {
            var zone = new Zone();
            for (var x = 0; x < Zone.Width; x++)
                for (var y = 0; y < Zone.Height; y++)
                    zone.Add(GameObjectFactory.Create("CaveFloor"), x, y);
            return zone;
        }

        // 沒有蜘蛛：只散放 1～3 張
        var zm = new ZoneManager(1);
        var plain = FloorZone();
        WebBuilder.Place(zm, plain, null);
        var lone = plain.AllObjects().Where(o => o.HasPart<Web>()).ToList();
        Assert.InRange(lone.Count, 1, WebBuilder.ScatterMost);
        Assert.All(lone, w => Assert.Contains(plain.ObjectsAt(w.X, w.Y), o => o.HasTag("Floor")));

        // 有巨蜘蛛：附近 4 格內一窩 2～8 張，再加上散放的 1～3 張
        var zm2 = new ZoneManager(1);
        var den = FloorZone();
        var spider = GameObjectFactory.Create("CaveSpider");
        den.Add(spider, 10, 5);
        WebBuilder.Place(zm2, den, null);
        var webs = den.AllObjects().Where(o => o.HasPart<Web>()).ToList();
        Assert.InRange(webs.Count, WebBuilder.NestLeast + 1, WebBuilder.NestMost + WebBuilder.ScatterMost);
        var near = webs.Count(w => Math.Max(Math.Abs(w.X - 10), Math.Abs(w.Y - 5)) <= WebBuilder.NestRadius);
        Assert.InRange(near, WebBuilder.NestLeast, WebBuilder.NestMost + WebBuilder.ScatterMost);
        Assert.All(webs, w =>
        {
            Assert.DoesNotContain(spider, den.ObjectsAt(w.X, w.Y));
            Assert.True(den.ObjectsAt(w.X, w.Y).All(o => o.HasTag("Floor") || o.HasPart<Web>()));
        });
    }
}
