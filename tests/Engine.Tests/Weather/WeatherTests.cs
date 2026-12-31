using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 雨雪：哪天下、下多久、哪種地形；火把、著火、營火、視線、訊息
public class WeatherTests
{
    public WeatherTests() => TestData.Load();

    private const int Day = Calendar.TurnsPerDay;

    // 世界地圖的每一格
    private static IEnumerable<(int x, int y)> Cells => from x in Enumerable.Range(0, ZoneManager.MapWidth) from y in Enumerable.Range(0, ZoneManager.MapHeight) select (x, y);

    private static (int x, int y) CellOf(GameState g) => (g.Zone.WX / ZoneManager.ZonesPerCell, g.Zone.WY / ZoneManager.ZonesPerCell);

    // 冒險者所在的那一格，從現在起第一場開始的時候（Calendar.Ticks），而且前一刻是晴的
    private static (long From, long To) NextSpell(GameState g)
    {
        var (x, y) = CellOf(g);
        for (var day = g.Now.Ticks / Day + 1; ; day++)
            if (g.Weather.SpellOn(x, y, day) is { } spell && g.Weather.At(x, y, spell.From - 1) == Sky.Clear) return spell;
    }

    private static void JumpTo(GameState g, long ticks) => g.Actions.Segments += (ticks - g.Now.Ticks) * ActionManager.SegmentsPerTurn;

    // 空地，剛開始下雨之後
    private static GameState InRain()
    {
        var g = ConditionTests.Field();
        g.UseWeather = true;
        JumpTo(g, NextSpell(g).From + 5);
        Assert.Equal(Sky.Rain, g.SkyOver(g.Zone));
        return g;
    }

    // 到一個只下雪的地方，站在空地上，白天正在下雪
    private static GameState InSnow()
    {
        var g = ConditionTests.Field();
        var at = Cells.First(p => g.Weather.LandAt(p.x, p.y).Kind == Sky.Snow && g.World.Terrains.At(p.x, p.y) != TerrainFeatures.DeepSea
            && g.World.CanReach(p.x * ZoneManager.ZonesPerCell + 1, p.y * ZoneManager.ZonesPerCell + 1));
        g.GoTo(at.x * ZoneManager.ZonesPerCell + 1, at.y * ZoneManager.ZonesPerCell + 1);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList()) g.Zone.Remove(o);
        g.Zone.TryMove(g.Player, 40, 12);
        g.UseWeather = true;
        for (var ticks = NextSpell(g).From; ; ticks += 10)
            if (new Calendar(ticks).IsDay && new Calendar(ticks).DaylightRadius > 80 && g.Weather.At(at.x, at.y, ticks) == Sky.Snow)
            {
                JumpTo(g, ticks);
                break;
            }
        g.Wait();
        Assert.Equal(Sky.Snow, g.SkyOver(g.Zone));
        return g;
    }

    [Fact]
    public void 同一個世界每次一樣_長度六到十二小時_機率照地形()
    {
        var world = new ZoneManager(5);
        var (one, two) = (new Weather(world), new Weather(new ZoneManager(5)));
        foreach (var days in new[] { 3, 6, 30 })
        {
            var cells = Cells.Where(p => one.LandAt(p.x, p.y).OneIn == days).Take(40).ToList();
            if (cells.Count == 0) continue;
            var spells = cells.SelectMany(p => Enumerable.Range(0, 300).Select(d => one.SpellOn(p.x, p.y, d))).ToList();
            var share = spells.Count(s => s != null) / (double)spells.Count;
            Assert.InRange(share, 0.85 / days, 1.15 / days);
            Assert.All(spells.Where(s => s != null), s => Assert.InRange(s!.Value.To - s.Value.From, 300, 600));
        }
        var c = Cells.First();
        Assert.All(Enumerable.Range(0, 200), d => Assert.Equal(one.SpellOn(c.x, c.y, d), two.SpellOn(c.x, c.y, d)));
    }

    [Fact]
    public void 每一格都有天氣_有寫的照標籤_過了半夜還在下()
    {
        var world = new ZoneManager(5);
        var weather = new Weather(world);
        foreach (var (x, y) in Cells)
        {
            var land = world.Terrains.At(x, y);
            Assert.True(weather.LandAt(x, y).OneIn > 0);
            if (land is "WorldTundra" or "WorldIceField") Assert.Equal((Sky.Snow, 3), weather.LandAt(x, y));
            if (land is "WorldTaiga" or "WorldMountains") Assert.Equal((Sky.Snow, 6), weather.LandAt(x, y));
            if (land == "WorldGrassland") Assert.Equal((Sky.Rain, 6), weather.LandAt(x, y));
            if (land is "WorldDesert" or "WorldCanyon") Assert.Equal((Sky.Rain, 30), weather.LandAt(x, y));
        }
        var late = (from p in Cells from d in Enumerable.Range(1, 30)
                    let s = weather.SpellOn(p.x, p.y, d) where s is { } t && t.To > (d + 1) * Day select (p, s!.Value)).First();
        Assert.Equal(weather.LandAt(late.p.x, late.p.y).Kind, weather.At(late.p.x, late.p.y, late.Value.To - 1));
    }

    [Fact]
    public void 同一格的九區一樣_地底與屋裡沒有()
    {
        var g = InRain();
        var (x, y) = CellOf(g);
        for (var i = 0; i < 9; i++)
            Assert.Equal(Sky.Rain, g.SkyOver(new Zone { WX = x * 3 + i % 3, WY = y * 3 + i / 3, Z = Zone.SurfaceZ }));
        Assert.Equal(Sky.Clear, g.SkyOver(new Zone { WX = g.Zone.WX, WY = g.Zone.WY, Z = Zone.SurfaceZ + 1 }));
        Assert.Equal(Sky.Rain, g.SkyAt(g.Zone, 40, 12));
        g.Zone.Add(GameObjectFactory.Create("WoodFloor"), 40, 12);
        Assert.Equal(Sky.Clear, g.SkyAt(g.Zone, 40, 12));
    }

    [Fact]
    public void 開始下與停了各寫一句()
    {
        var g = ConditionTests.Field();
        g.UseWeather = true;
        var (from, to) = NextSpell(g);
        JumpTo(g, from - 2);
        g.Wait();
        for (var i = 0; i < 5; i++) g.Wait();
        Assert.Single(g.Log, l => l == "下起雨了。");
        JumpTo(g, to - 2);
        for (var i = 0; i < 5; i++) g.Wait();
        if (g.SkyOver(g.Zone) == Sky.Clear) Assert.Single(g.Log, l => l == "雨停了。");
    }

    [Fact]
    public void 淋雨時手上的火把燒兩份_不會熄_屋裡照舊()
    {
        var g = InRain();
        g.Options.AutoTorch = false;
        var torch = g.Bag.Add(GameObjectFactory.Create("Torch"));
        g.Equip(torch, Body.Slots.Single(s => s.Id == "LeftHand"));
        var held = g.Body.In("LeftHand")!.GetPart<Torch>()!;
        held.Set(true);
        var fuel = held.Fuel;
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.True(held.Lit);
        Assert.InRange(fuel - held.Fuel, 18, 22);
        g.Zone.Add(GameObjectFactory.Create("WoodFloor"), g.Player.X, g.Player.Y);
        fuel = held.Fuel;
        for (var i = 0; i < 10; i++) g.Wait();
        Assert.InRange(fuel - held.Fuel, 9, 11);
    }

    [Fact]
    public void 著火的人淋雨很快就熄()
    {
        int Turns(GameState g)
        {
            Thermal.Change(g.Player, 550 - Thermal.Of(g.Player));
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 500;
            Assert.True(g.Player.HasEffect<BurningEffect>());
            for (var i = 1; ; i++)
            {
                g.Wait();
                if (!g.Player.HasEffect<BurningEffect>()) return i;
            }
        }
        var dry = ConditionTests.Field();
        Assert.InRange(Turns(InRain()), 1, 3);
        Assert.True(Turns(dry) > 10);
    }

    [Fact]
    public void 露天營火淋雨熄掉變餘燼_雨停才點得著_屋裡不會熄()
    {
        var g = InRain();
        g.Zone.Add(GameObjectFactory.Create("Campfire"), 41, 12);
        g.Zone.Add(GameObjectFactory.Create("WoodFloor"), 39, 12);
        g.Zone.Add(GameObjectFactory.Create("Campfire"), 39, 12);
        g.Wait();
        g.Wait();
        Assert.Contains("營火被雨澆熄了。", g.Log);
        Assert.Contains(g.Zone.ObjectsAt(39, 12), o => o.HasPart<Campfire>());
        var ash = Assert.Single(g.Zone.ObjectsAt(41, 12), o => o.HasPart<CampfireRemains>());
        // 架新的、點舊的都不行，寫原因
        Assert.False(g.MakeCamp(40, 11));
        Assert.Equal("雨停之前生不了火。", g.Log.Last());
        var light = g.UseOf(ash)!;
        g.Perform(ash, light.Command);
        Assert.Contains(g.Zone.ObjectsAt(41, 12), o => o.HasPart<CampfireRemains>());
        g.UseWeather = false;
        g.Perform(ash, light.Command);
        Assert.Contains(g.Zone.ObjectsAt(41, 12), o => o.HasPart<Campfire>());
        Assert.True(g.MakeCamp(40, 11));
    }

    [Fact]
    public void 下雪只看得清四格_敵人也要四格內才找得到()
    {
        var g = InSnow();
        Assert.True(g.Visible[44, 12] && g.Visible[40, 16]);
        Assert.False(g.Visible[45, 12] || g.Visible[43, 15]);
        var wolf = GameObjectFactory.Create("Wolf");
        TestData.SetHostile(wolf, true);
        g.Zone.Add(wolf, 46, 12);
        Assert.False(FindsMe(46));
        Assert.True(FindsMe(44));
        // 晴天照舊看得遠
        g.UseWeather = false;
        g.Wait();
        Assert.True(g.Visible[60, 12]);
        Assert.True(FindsMe(46));

        // 把狼放在 (x, 12) 過幾回合，每回合放回去，看牠有沒有盯上冒險者
        bool FindsMe(int x)
        {
            var brain = wolf.GetPart<Brain>()!;
            brain.TargetId = 0;
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 500;
            for (var i = 0; i < 20 && brain.TargetId == 0; i++)
            {
                g.Zone.TryMove(wolf, x, 12);
                g.Wait();
            }
            return brain.TargetId == Brain.PlayerTarget;
        }
    }
}
