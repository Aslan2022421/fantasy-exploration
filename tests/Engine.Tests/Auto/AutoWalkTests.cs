using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S3 自動走路：走到某格、走到旁邊使用、沒看過的格子、被擋住、走到邊緣與中央
public class AutoWalkTests
{
    public AutoWalkTests() => TestData.Load();

    // 一片空地：清掉生物、擋路的東西與門，冒險者站在 (10, 12)
    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed, openField: true);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        TestData.Look(g);
        g.Actions.VaryEnergy = false;
        return g;
    }

    // 跑到自動動作停為止（上限 steps 步）
    private static int Run(GameState g, int steps = 500)
    {
        var n = 0;
        while (g.TickAuto() && n++ < steps) { }
        return n;
    }

    [Fact]
    public void 走到指定格就停()
    {
        var g = Field();
        Assert.True(g.StartWalkTo(20, 12));
        Assert.True(g.AutoRunning);
        Assert.Contains("走路中", g.AutoProgress);
        Run(g);
        Assert.False(g.AutoRunning);
        Assert.Equal((20, 12), (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 走到能用的東西旁邊就停_交給畫面去用()
    {
        var g = Field();
        var chest = GameObjectFactory.Create("Chest");
        g.Zone.Add(chest, 20, 12);
        Assert.True(g.StartWalkTo(20, 12, chest));
        Run(g);
        Assert.False(g.AutoRunning);
        Assert.True(Math.Max(Math.Abs(chest.X - g.Player.X), Math.Abs(chest.Y - g.Player.Y)) <= 1);
        Assert.Same(chest, g.TakeAutoUseTarget());
        Assert.Null(g.TakeAutoUseTarget());
    }

    // 點了村民以後他走開：跟著他現在的位置走，到旁邊才交給畫面去說話，不是停在點下去的那一格
    [Fact]
    public void 走向會走動的村民_跟著他走到旁邊才說話()
    {
        var g = Field();
        var villager = GameObjectFactory.Create("Villager");
        villager.RemovePart(villager.GetPart<Brain>()!);
        g.Zone.Add(villager, 20, 12);
        TestData.Look(g);
        Assert.True(g.WalkOrStep(20, 12, villager));
        for (var i = 0; i < 6; i++)
        {
            Assert.True(g.TickAuto());
            Assert.True(g.Zone.TryMove(villager, villager.X, villager.Y + 1));
        }
        Run(g);
        Assert.Equal((20, 18), (villager.X, villager.Y));
        Assert.True(Math.Max(Math.Abs(villager.X - g.Player.X), Math.Abs(villager.Y - g.Player.Y)) <= 1);
        Assert.Same(villager, g.TakeAutoUseTarget());
    }

    // 走進沒去過、看不到的屋子裡，也跟得到見過的人；沒見過的人只走到點的那一格
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 見過的人走出視野也找得到(bool met)
    {
        var g = Field();
        var villager = GameObjectFactory.Create("Villager");
        villager.RemovePart(villager.GetPart<Brain>()!);
        g.Zone.Add(villager, 20, 12);
        for (var y = 3; y < Zone.Height; y++) g.Zone.Add(GameObjectFactory.Create("Wall"), 24, y);
        TestData.Look(g);
        Assert.True(villager.GetPart<Talker>()!.Met);
        Assert.True(g.StartWalkTo(20, 12, villager));
        Assert.True(g.Zone.TryMove(villager, 30, 20));
        for (var x = 25; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++) g.Zone.Seen[x, y] = false;
        TestData.Look(g);
        Assert.False(g.Visible[30, 20]);
        villager.GetPart<Talker>()!.Met = met;
        Run(g);
        if (met) Assert.Same(villager, g.TakeAutoUseTarget());
        else Assert.Null(g.TakeAutoUseTarget());
    }

    [Fact]
    public void 要找的人離開這一區_走到最後的地方說一聲()
    {
        var g = Field();
        var villager = GameObjectFactory.Create("Villager");
        villager.RemovePart(villager.GetPart<Brain>()!);
        g.Zone.Add(villager, 20, 12);
        TestData.Look(g);
        Assert.True(g.StartWalkTo(20, 12, villager));
        g.Zone.Remove(villager);
        Run(g);
        Assert.Null(g.TakeAutoUseTarget());
        Assert.Contains($"{villager.Name}已經離開這裡了。", g.Log);
    }

    // 把所有格子改成沒看過，只留冒險者腳下那一格：沒看過的格子當成走得過去
    [Fact]
    public void 沒看過的格子照樣走過去()
    {
        var g = Field();
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Seen[x, y] = false;
        g.Zone.Seen[g.Player.X, g.Player.Y] = true;
        Assert.Null(Pathfinder.FirstStep(g.Zone, g.Player, 20, 12));
        Assert.True(g.StartWalkTo(20, 12));
        Run(g);
        Assert.Equal((20, 12), (g.Player.X, g.Player.Y));
    }

    [Fact]
    public void 沒看過的格子上有樹牆_撞到重找_走不到就停()
    {
        var g = Field();
        for (var y = 0; y < Zone.Height; y++) g.Zone.Add(GameObjectFactory.Create("OakTree"), 15, y);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Seen[x, y] = false;
        g.Zone.Seen[g.Player.X, g.Player.Y] = true;
        Assert.True(g.StartWalkTo(20, 12));
        Run(g, 2000);
        Assert.False(g.AutoRunning);
        Assert.True(g.Player.X < 15);
        Assert.Contains(g.Log, l => l.StartsWith("你停下走路，因為"));
    }

    [Fact]
    public void 走到一半出現敵人_停下寫看到誰()
    {
        var g = Field();
        Assert.True(g.StartWalkTo(30, 12));
        Assert.True(g.TickAuto());
        var wolf = GameObjectFactory.Create("Wolf");
        // 被咬到流血也會停下，原因就不一樣了
        wolf.RemovePart(wolf.GetPart<BleedingOnHit>()!);
        g.Zone.Add(wolf, g.Player.X + 2, g.Player.Y);
        Assert.False(g.TickAuto());
        Assert.Equal((wolf.X, wolf.Y), g.InterruptCell);
        Assert.Contains(g.Log, l => l.StartsWith("你停下走路，因為看到狼"));
    }

    [Fact]
    public void 走到那一側邊緣_走到中央()
    {
        var g = Field();
        Assert.True(g.StartWalkEdge(1, 0));
        Run(g);
        Assert.Equal(Zone.Width - 1, g.Player.X);
        Assert.Equal((Zone.Width - 1, 12), (g.Player.X, g.Player.Y));
        Assert.True(g.StartWalkCenter());
        Run(g);
        Assert.Equal((Zone.Width / 2, Zone.Height / 2), (g.Player.X, g.Player.Y));
        Assert.True(g.StartWalkEdge(-1, -1));
        Run(g);
        Assert.Equal((0, 0), (g.Player.X, g.Player.Y));
    }

    // 在 x=15 築一道樹牆，只留 holes 那幾個 y 當門口
    private static void Wall(GameState g, params int[] holes)
    {
        for (var y = 0; y < Zone.Height; y++)
            if (!holes.Contains(y)) g.Zone.Add(GameObjectFactory.Create("OakTree"), 15, y);
    }

    // R1：唯一的門口站著村民，自動走路走到時換位，走得過去
    [Fact]
    public void 唯一的門口站著村民_走得過去()
    {
        var g = Field();
        Wall(g, 12);
        var villager = GameObjectFactory.Create("Villager");
        villager.GetPart<Brain>()!.Wanders = false;
        g.Zone.Add(villager, 15, 12);
        TestData.Look(g);
        Assert.True(g.StartWalkTo(20, 12));
        Run(g);
        Assert.Equal((20, 12), (g.Player.X, g.Player.Y));
        Assert.NotEqual((20, 12), (villager.X, villager.Y));
    }

    // R1：有別的路時不去擠人（加權重，繞開站著的人）
    [Fact]
    public void 有別的路時不去擠人()
    {
        var g = Field();
        Wall(g, 11, 12);
        var villager = GameObjectFactory.Create("Villager");
        villager.GetPart<Brain>()!.Wanders = false;
        g.Zone.Add(villager, 15, 12);
        TestData.Look(g);
        Assert.True(g.StartWalkTo(20, 12));
        Run(g);
        Assert.Equal((20, 12), (g.Player.X, g.Player.Y));
        Assert.Equal((15, 12), (villager.X, villager.Y));
    }

    // R1：門口的人睡著時走不過去
    [Fact]
    public void 門口的人睡著時走不過去()
    {
        var g = Field();
        Wall(g, 12);
        var villager = GameObjectFactory.Create("Villager");
        g.Zone.Add(villager, 15, 12);
        villager.ApplyEffect(new AsleepEffect { Duration = 100, Voluntary = true });
        TestData.Look(g);
        Assert.False(g.StartWalkTo(20, 12));
        Assert.False(g.AutoRunning);
        Assert.Equal((10, 12), (g.Player.X, g.Player.Y));
        Assert.Equal((15, 12), (villager.X, villager.Y));
    }

    // R2：睡著的人換不動；叫醒後當下就能換位，牠還躺著也可以
    [Fact]
    public void 睡著換不動_叫醒後當下就能換位()
    {
        var g = Field();
        var villager = GameObjectFactory.Create("Villager");
        g.Zone.Add(villager, 11, 12);
        villager.ApplyEffect(new AsleepEffect { Duration = 100, Voluntary = true });
        TestData.Look(g);
        g.PlayerStep(1, 0);
        Assert.Equal("村民動不了。", g.Log[^1]);
        Assert.Equal((10, 12), (g.Player.X, g.Player.Y));
        Assert.Equal((11, 12), (villager.X, villager.Y));

        g.Perform(villager, AsleepEffect.Wake);
        Assert.False(villager.HasEffect<AsleepEffect>());
        Assert.True(villager.HasEffect<ProneEffect>());
        g.PlayerStep(1, 0);
        Assert.Equal((11, 12), (g.Player.X, g.Player.Y));
        Assert.Equal((10, 12), (villager.X, villager.Y));
    }

    [Fact]
    public void 已經在要到的格子_不花時間也不開始()
    {
        var g = Field();
        Assert.False(g.StartWalkTo(g.Player.X, g.Player.Y));
        Assert.False(g.AutoRunning);
        Assert.Equal(0, g.Actions.Segments);
    }
}
