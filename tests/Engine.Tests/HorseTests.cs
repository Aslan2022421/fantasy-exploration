using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// G14 馬與騎馬：草原上的溫和動物，數值同駱駝；右鍵騎上／下來；速度 2.25 倍；跨區跟過來；馬死摔下來
public class HorseTests
{
    public HorseTests() => TestData.Load();

    private static GameState Quiet()
    {
        var g = new GameState(5) { UseLight = false };
        g.Actions.VaryEnergy = false;
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        TestData.NeverThirsty(g);
        TestData.Look(g);
        return g;
    }

    private static IEnumerable<(int x, int y)> FreeCells(GameState g) =>
        GameState.Neighbors(g.Player.X, g.Player.Y).Where(p => Zone.Inside(p.x, p.y) && !g.Zone.IsDeep(p.x, p.y)
            && g.Zone.CreatureAt(p.x, p.y) == null && g.Zone.CanEnter(g.Player, p.x, p.y));

    [Fact]
    public void 馬的藍圖數值同駱駝_性情溫和_草原才有()
    {
        var horse = GameObjectFactory.Create("Horse");
        var camel = GameObjectFactory.Create("Camel");
        var look = horse.GetPart<Render>()!;
        Assert.Equal(("馬", "H", DfColor.LightGray), (look.DisplayName, look.RenderString, look.Color));
        Assert.True(horse.GetPart<Brain>()!.Calm);
        foreach (var stat in new[] { Stats.Strength, Stats.Agility, Stats.Constitution, Stats.Hitpoints, Stats.AV, Stats.Level })
            Assert.Equal(camel.Stat(stat), horse.Stat(stat));
        var rng = new Random(7);
        var found = false;
        for (var i = 0; i < 300 && !found; i++)
            found = Populations.Roll("Grassland", rng).Any(p => p.Blueprint == "Horse");
        Assert.True(found);
    }

    [Fact]
    public void 靠近才能騎_速度和位置跟著_下來恢復_不是同伴也不能載貨()
    {
        var g = Quiet();
        var here = (g.Player.X, g.Player.Y);
        var cells = FreeCells(g).ToList();
        var horse = GameObjectFactory.Create("Horse");
        g.Zone.Add(horse, cells[0].x, cells[0].y);
        TestData.Look(g);
        Assert.Contains(g.ActionsFor(horse), a => a.Text == "騎上");
        var speed = g.PlayerMoveSpeed;
        var strength = g.Player.Stat(Stats.Strength);
        g.Perform(horse, Steed.Mount);
        Assert.True(horse.GetPart<Steed>()!.Mounted);
        Assert.True(g.Player.HasEffect<RidingEffect>());
        Assert.Equal(speed * 225 / 100, g.PlayerMoveSpeed);
        Assert.Equal(strength, g.Player.Stat(Stats.Strength));
        Assert.False(horse.IsCompanion);
        Assert.Null(horse.GetPart<Inventory>());

        // 走一步：馬移到冒險者剛才那一格
        var dest = cells[1];
        g.PlayerStep(dest.x - g.Player.X, dest.y - g.Player.Y);
        Assert.Equal(here, (horse.X, horse.Y));
        Assert.Equal((dest.x, dest.y), (g.Player.X, g.Player.Y));

        // 下來
        Assert.Contains(g.ActionsFor(horse), a => a.Text == "下來");
        g.Perform(horse, Steed.Dismount);
        Assert.False(horse.GetPart<Steed>()!.Mounted);
        Assert.False(g.Player.HasEffect<RidingEffect>());
        Assert.Equal(speed, g.PlayerMoveSpeed);
    }

    private static GameObject Ride(GameState g)
    {
        var at = FreeCells(g).First();
        var horse = GameObjectFactory.Create("Horse");
        g.Zone.Add(horse, at.x, at.y);
        g.Perform(horse, Steed.Mount);
        Assert.True(g.Player.HasEffect<RidingEffect>());
        return horse;
    }

    private static void RidingBeside(GameState g, GameObject horse)
    {
        Assert.False(g.OnWorldMap);
        Assert.Same(horse, g.MountedHorse);
        Assert.Equal(g.Zone, horse.Zone);
        Assert.Equal(1, Math.Max(Math.Abs(horse.X - g.Player.X), Math.Abs(horse.Y - g.Player.Y)));
        Assert.True(g.Player.HasEffect<RidingEffect>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 上世界地圖馬不出現在上面_下來時在旁邊還騎著(bool walks)
    {
        var g = Quiet();
        g.CanGetLost = false;
        var horse = Ride(g);
        Assert.True(g.EnterWorldMap());
        Assert.DoesNotContain(g.Zone.AllObjects(), o => o.HasPart<Steed>());
        Assert.True(g.Player.HasEffect<RidingEffect>());
        // 馬不在這裡，不能下馬
        Assert.DoesNotContain(g.ActionsFor(g.Player), a => a.Command == Steed.Dismount);
        Assert.False(g.Dismount());
        if (walks) g.PlayerStep(1, 0);
        Assert.DoesNotContain(g.Zone.AllObjects(), o => o.HasPart<Steed>());
        Assert.True(g.LeaveWorldMap());
        RidingBeside(g, horse);
        Assert.True(g.Dismount());
        Assert.False(horse.GetPart<Steed>()!.Mounted);
    }

    // R25：世界地圖上騎馬快 2.25 倍；帶著沒有坐騎的同伴時不加快
    [Fact]
    public void 世界地圖上騎馬快2_25倍_帶著沒有坐騎的同伴不加快()
    {
        long Cross(bool riding, bool company = false)
        {
            var g = Quiet();
            g.CanGetLost = false;
            if (riding) Ride(g);
            if (company)
            {
                var mate = GameObjectFactory.Create("Villager");
                g.Zone.Add(mate, g.Player.X, g.Player.Y);
                g.Join(mate);
            }
            Assert.True(g.EnterWorldMap());
            Assert.Equal(100, g.PlayerMoveSpeed);
            var start = g.Actions.Segments;
            g.PlayerStep(1, 0);
            return g.Actions.Segments - start;
        }
        var walk = Cross(false);
        Assert.True(walk >= 20, $"走一格 {walk} 段");
        Assert.Equal(Math.Max(1, (int)Math.Round(walk / 10.0 / 2.25)) * 10, Cross(true));
        Assert.True(Cross(true) < walk);
        Assert.Equal(walk, Cross(true, company: true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void 騎著馬存檔讀檔_在世界地圖上存的下來也還騎著(bool onMap)
    {
        var g = Quiet();
        g.CanGetLost = false;
        Ride(g);
        if (onMap)
        {
            Assert.True(g.EnterWorldMap());
            g.PlayerStep(1, 0);
        }
        var back = ConditionTests.Reload(g);
        Assert.Equal(onMap, back.OnWorldMap);
        if (onMap)
        {
            Assert.DoesNotContain(back.Zone.AllObjects(), o => o.HasPart<Steed>());
            Assert.True(back.LeaveWorldMap());
            Assert.True(g.LeaveWorldMap());
        }
        RidingBeside(back, back.MountedHorse!);
        Assert.Equal(g.PlayerMoveSpeed, back.PlayerMoveSpeed);
    }

    [Fact]
    public void 跨區時馬跟過來_馬死掉人摔下來()
    {
        var g = Quiet();
        var cells = FreeCells(g).ToList();
        var horse = GameObjectFactory.Create("Horse");
        g.Zone.Add(horse, cells[0].x, cells[0].y);
        g.Perform(horse, Steed.Mount);
        // 用世界地圖走到隔壁區（走的是 Arrive，會帶馬）
        var (wx, wy) = (g.Zone.WX, g.Zone.WY);
        g.GoTo(wx, wy == 0 ? 1 : wy - 1);
        Assert.Equal(g.Zone, horse.Zone);
        Assert.Equal(1, Math.Max(Math.Abs(horse.X - g.Player.X), Math.Abs(horse.Y - g.Player.Y)));

        // 馬死了：效果解除、寫摔下來
        Damage.Deal(horse, 1000, g.Player);
        Assert.False(g.Player.HasEffect<RidingEffect>());
        Assert.Contains(g.Log, l => l.Contains("摔了下來"));
        Assert.Null(g.MountedHorse);
    }
}
