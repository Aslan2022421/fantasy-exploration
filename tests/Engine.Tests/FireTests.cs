using FantasyExploration.Engine;
using static FantasyExploration.Engine.Tests.PotionHelp;

namespace FantasyExploration.Engine.Tests;

// F2 體溫、著火、拍火、火源與噴火機關
public class FireTests
{
    public FireTests() => TestData.Load();

    private static BodySlot Hand(string id) => Body.Slots.Single(s => s.Id == id);

    private static GameObject Place(GameState g, string blueprint, int x, int y)
    {
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, x, y);
        return o;
    }

    private static void SetTemp(GameObject o, int temp) => Thermal.Change(o, temp - Thermal.Of(o));

    private static void FireEndTurn(GameObject o, Random rng)
    {
        var e = EndTurnEvent.FromPool();
        e.Rng = rng;
        o.FireEvent(e);
        e.Return();
    }

    private static void FireHit(GameObject weapon, GameState g, GameObject target, Random rng)
    {
        var e = AttackHitEvent.FromPool();
        e.Attacker = g.Player;
        e.Target = target;
        e.Penetrations = 1;
        e.Rng = rng;
        weapon.FireEvent(e);
        e.Return();
    }

    [Theory]
    [InlineData(350, 1, 1)]
    [InlineData(450, 1, 1)]
    [InlineData(451, 1, 2)]
    [InlineData(650, 1, 2)]
    [InlineData(651, 2, 3)]
    [InlineData(850, 2, 3)]
    [InlineData(851, 3, 4)]
    [InlineData(1050, 3, 4)]
    [InlineData(1051, 4, 5)]
    [InlineData(1250, 4, 5)]
    [InlineData(1251, 5, 6)]
    [InlineData(5000, 5, 6)]
    public void 著火傷害照體溫超過350的量分六段(int temp, int min, int max) =>
        Assert.Equal((min, max), BurningEffect.DamageRange(temp));

    [Fact]
    public void 著火傷害擲骰在範圍內()
    {
        Assert.Equal((2, 3), (BurningEffect.RollDamage(700, new Rigged(false)), BurningEffect.RollDamage(700, new Rigged(true))));
        Assert.Equal((1, 1), (BurningEffect.RollDamage(400, new Rigged(false)), BurningEffect.RollDamage(400, new Rigged(true))));
    }

    // 體溫是內部數值，玩家看到的說明不寫幾度
    [Fact]
    public void 著火與熾血藥水的說明不寫體溫()
    {
        Assert.DoesNotMatch("[0-9]|體溫", new BurningEffect().Details);
        Assert.DoesNotMatch("350|體溫", new BlazeEffect().Details);
    }

    [Fact]
    public void 體溫平常25_第一次改才掛零件_夾在上下限_存讀檔一樣()
    {
        var g = Field();
        Assert.Equal(25, Thermal.Of(g.Player));
        Assert.Null(g.Player.GetPart<Thermal>());
        Thermal.Change(g.Player, 0);
        Assert.Null(g.Player.GetPart<Thermal>());
        var rock = Place(g, "Wall", 50, 12);
        Thermal.Change(rock, 100);
        Assert.Null(rock.GetPart<Thermal>());
        Assert.Equal(25, Thermal.Of(rock));
        Thermal.Change(g.Player, 100);
        Assert.Equal(125, Thermal.Of(g.Player));
        var back = ConditionTests.Reload(g);
        Assert.Equal(125, Thermal.Of(back.Player));
        Thermal.Change(g.Player, 99999);
        Assert.Equal(Thermal.Max, Thermal.Of(g.Player));
        Thermal.Change(g.Player, -99999);
        Assert.Equal(Thermal.Min, Thermal.Of(g.Player));
    }

    [Fact]
    public void 外來加熱超過50才乘抗熱_抗熱100不升溫不受傷()
    {
        var g = Field();
        g.Player.GetStat(Stats.HeatResistance)!.BaseValue = 50;
        Thermal.Heat(g.Player, 20);
        Assert.Equal(45, Thermal.Of(g.Player));
        Thermal.Heat(g.Player, 100);
        Assert.Equal(95, Thermal.Of(g.Player));

        var g2 = Field();
        g2.Player.GetStat(Stats.HeatResistance)!.BaseValue = 100;
        Thermal.Heat(g2.Player, 400);
        Assert.Equal(25, Thermal.Of(g2.Player));
        Assert.Null(g2.Player.GetPart<Thermal>());
        var hp = Hp(g2.Player);
        Assert.Equal(0, Damage.Deal(g2.Player, 50, null, new[] { DamageTags.Fire }));
        Assert.Equal(hp, Hp(g2.Player));
    }

    [Fact]
    public void 熾血藥水藥效中外來加熱全擋掉()
    {
        var g = Field();
        Drink(g, "BlazePotion");
        Thermal.Heat(g.Player, 400);
        Assert.Equal(25, Thermal.Of(g.Player));
        Assert.False(g.Player.HasEffect<BurningEffect>());
    }

    [Fact]
    public void 著火加熱周圍八格_隔兩格不會_著火的對方不降溫()
    {
        var g = Field();
        var near = Put(g, "Villager", 1, 0, hostile: false);
        var diag = Put(g, "Villager", -1, -1, hostile: false);
        var far = Put(g, "Villager", 2, 0, hostile: false);
        var burning = Put(g, "Villager", 0, 1, hostile: false);
        SetTemp(burning, 500);
        SetTemp(g.Player, 400);
        FireEndTurn(g.Player, new Rigged(false));
        // (400 − 5 − 25) × 0.035 = 12.95 → 12
        Assert.Equal(37, Thermal.Of(near));
        Assert.Equal(37, Thermal.Of(diag));
        Assert.Equal(25, Thermal.Of(far));
        Assert.Equal(500, Thermal.Of(burning));
        Assert.True(g.Player.HasEffect<BurningEffect>());
    }

    [Fact]
    public void 抗熱100著火不受傷()
    {
        var g = Field();
        g.Player.GetStat(Stats.HeatResistance)!.BaseValue = 100;
        SetTemp(g.Player, 500);
        Assert.True(g.Player.HasEffect<BurningEffect>());
        var hp = Hp(g.Player);
        g.Wait();
        Assert.Equal(hp, Hp(g.Player));
        Assert.True(Thermal.Of(g.Player) < 500);
    }

    [Fact]
    public void 體溫360度約兩回合熄()
    {
        var g = Field();
        SetTemp(g.Player, 360);
        Assert.True(g.Player.HasEffect<BurningEffect>());
        var hp = Hp(g.Player);
        g.Wait();
        Assert.True(g.Player.HasEffect<BurningEffect>());
        g.Wait();
        Assert.False(g.Player.HasEffect<BurningEffect>());
        Assert.True(Thermal.Of(g.Player) < Thermal.BurningAt);
        Assert.Equal(hp - 2, Hp(g.Player));
        Assert.Contains(g.Log, l => l.EndsWith("身上的火熄了。"));
    }

    [Fact]
    public void 體溫550度約二十回合熄()
    {
        var g = Field();
        SetTemp(g.Player, 550);
        Assert.True(g.Player.HasEffect<BurningEffect>());
        var hp = Hp(g.Player);
        var turns = 0;
        while (g.Player.HasEffect<BurningEffect>() && turns < 60) { g.Wait(); turns++; }
        Assert.False(g.Player.HasEffect<BurningEffect>());
        Assert.InRange(turns, 18, 28);
        Assert.True(Hp(g.Player) < hp);
        Assert.True(Thermal.Of(g.Player) < Thermal.BurningAt);
    }

    [Fact]
    public void 拍火100_倒地打滾200()
    {
        var g = Field();
        SetTemp(g.Player, 400);
        Assert.True(g.Player.HasEffect<BurningEffect>());
        var turns = g.TurnsSurvived;
        g.WaitOrBeatFire();
        Assert.False(g.Player.HasEffect<BurningEffect>());
        Assert.Equal(295, Thermal.Of(g.Player));
        Assert.Equal(turns + 1, g.TurnsSurvived);

        var g2 = Field();
        SetTemp(g2.Player, 400);
        Assert.True(g2.Player.ApplyEffect(new ProneEffect()));
        g2.WaitOrBeatFire();
        Assert.False(g2.Player.HasEffect<BurningEffect>());
        Assert.Equal(190, Thermal.Of(g2.Player));
    }

    [Fact]
    public void 著火不能休息等待睡覺_進行中的會中斷()
    {
        var g = Field();
        var bed = Place(g, "Bed", 41, 12);
        Assert.Null(g.CannotSleep(bed));
        Assert.True(g.Sleep(bed, 20));
        Assert.True(g.AutoRunning);
        SetTemp(g.Player, 350);
        Assert.False(g.AutoRunning);
        Assert.False(g.Player.HasEffect<AsleepEffect>());
        Assert.Contains(g.Log, l => l == "你停下睡覺，因為你著火了。");

        var g2 = Field();
        var bed2 = Place(g2, "Bed", 41, 12);
        SetTemp(g2.Player, 350);
        Assert.Contains("著火", g2.CannotSleep(bed2));
        Assert.False(g2.StartWait(20));
        Assert.Contains("你著火了，不能等待。", g2.Log);
        Assert.False(g2.StartRest());
        Assert.Contains("你著火了，不能休息。", g2.Log);
        Assert.False(g2.StartRestToDay());
        Assert.True(g2.StartWait(1));

        var g3 = Field();
        Assert.True(g3.StartWait(20));
        SetTemp(g3.Player, 350);
        Assert.False(g3.AutoRunning);
        Assert.Contains(g3.Log, l => l == "你停下等待，因為你著火了。");
    }

    [Fact]
    public void 生物自己拍火_要看生命一半與智力意志()
    {
        var g = Field();
        var villager = Put(g, "Villager", 1, 0, hostile: false);
        villager.GetStat(Stats.Hitpoints)!.BaseValue = 100;
        villager.GetStat(Stats.Hitpoints)!.Penalty = 60;
        SetTemp(villager, 400);
        g.Wait();
        Assert.False(villager.HasEffect<BurningEffect>());
        Assert.Equal(295, Thermal.Of(villager));

        var g2 = Field();
        var healthy = Put(g2, "Villager", 1, 0, hostile: false);
        SetTemp(healthy, 500);
        g2.Wait();
        Assert.True(healthy.HasEffect<BurningEffect>());

        var g3 = Field();
        var goat = Put(g3, "Goat", 1, 0, hostile: false);
        goat.GetStat(Stats.Hitpoints)!.BaseValue = 100;
        goat.GetStat(Stats.Hitpoints)!.Penalty = 60;
        SetTemp(goat, 500);
        g3.Wait();
        Assert.True(goat.HasEffect<BurningEffect>());
    }

    [Fact]
    public void 營火每回合機率加熱同一格_體溫600以上不加()
    {
        var g = Field();
        var fire = Place(g, "Campfire", 40, 12);
        FireEndTurn(fire, new Rigged(false));
        Assert.Equal(175, Thermal.Of(g.Player));

        FireEndTurn(fire, new Rigged(true));
        Assert.Equal(175, Thermal.Of(g.Player));

        SetTemp(g.Player, 600);
        FireEndTurn(fire, new Rigged(false));
        Assert.Equal(600, Thermal.Of(g.Player));
    }

    [Fact]
    public void 地上的火把加熱同一格_手上的不加()
    {
        var g = Field();
        var torch = Place(g, "Torch", 40, 12);
        torch.GetPart<Torch>()!.Set(true);
        Assert.True(torch.GetPart<Torch>()!.Lit);
        FireEndTurn(torch, new Rigged(false));
        Assert.Equal(425, Thermal.Of(g.Player));
        Assert.True(g.Player.HasEffect<BurningEffect>());

        var g2 = Field();
        g2.Options.AutoTorch = false;
        var held = Give(g2, "Torch");
        Assert.True(g2.Equip(held, Hand("LeftHand")));
        Assert.True(held.GetPart<Torch>()!.Lit);
        FireEndTurn(held, new Rigged(false));
        Assert.Equal(25, Thermal.Of(g2.Player));
        Assert.False(g2.Player.HasEffect<BurningEffect>());
    }

    [Fact]
    public void 拿點著的火把打中有四分之一機率著火_沒點著或對方400以上不加()
    {
        var g = Field();
        var goat = Put(g, "Goat", 1, 0, hostile: false);
        var torch = GameObjectFactory.Create("Torch");
        var part = torch.GetPart<Torch>()!;
        part.Set(true);
        FireHit(torch, g, goat, new Rigged(true));
        Assert.Equal(25, Thermal.Of(goat));
        part.Set(false);
        FireHit(torch, g, goat, new Rigged(false));
        Assert.Equal(25, Thermal.Of(goat));
        part.Set(true);
        FireHit(torch, g, goat, new Rigged(false));
        Assert.Equal(425, Thermal.Of(goat));
        Assert.True(goat.HasEffect<BurningEffect>());
        FireHit(torch, g, goat, new Rigged(false));
        Assert.Equal(425, Thermal.Of(goat));

        var (rng, lit) = (new Random(5), 0);
        for (var i = 0; i < 2000; i++)
        {
            SetTemp(goat, 25);
            FireHit(torch, g, goat, rng);
            if (goat.HasEffect<BurningEffect>()) lit++;
        }
        Assert.InRange(lit, 430, 570);
    }

    [Fact]
    public void 右鍵幫旁邊著火的人拍火_花一個動作_敵對可能拍空()
    {
        var g = Field();
        var friend = Put(g, "Villager", 1, 0, hostile: false);
        SetTemp(friend, 400);
        Assert.Contains(g.ActionsFor(friend), a => a.Command == BurningEffect.BeatFire && a.Text == "拍火" && a.Key == 'B');
        var turns = g.TurnsSurvived;
        g.Perform(friend, BurningEffect.BeatFire);
        Assert.False(friend.HasEffect<BurningEffect>());
        Assert.Equal(295, Thermal.Of(friend));
        Assert.Equal(turns + 1, g.TurnsSurvived);
        var far = Put(g, "Villager", 3, 0, hostile: false);
        SetTemp(far, 400);
        Assert.DoesNotContain(g.ActionsFor(far), a => a.Command == BurningEffect.BeatFire);

        var g2 = Field();
        Rig(g2, high: false);
        var foe = Put(g2, "Goblin", 1, 0, hostile: true);
        // 擲最小時牠反擊一定打中要害，濺到的血會讓牠降幾十度，所以燒旺一點
        SetTemp(foe, 800);
        g2.Perform(foe, BurningEffect.BeatFire);
        Assert.True(foe.HasEffect<BurningEffect>());
        Rig(g2, high: true);
        SetTemp(foe, 400);
        g2.Perform(foe, BurningEffect.BeatFire);
        Assert.False(foe.HasEffect<BurningEffect>());
    }

    [Fact]
    public void 噴火機關四邊噴六格_碰牆停_沒有次數上限()
    {
        var g = Field();
        var trap = GameObjectFactory.Create(RuinFurnisher.Trap);
        var wallTrap = trap.GetPart<WallTrap>()!;
        wallTrap.Flame = true;
        wallTrap.Seen = true;
        g.Zone.Add(trap, 55, 12);
        var near = Put(g, "Goat", 16, 0, hostile: false);
        var mid = Put(g, "Goat", 18, 0, hostile: false);
        var left = Put(g, "Goat", 10, 0, hostile: false);
        var far = Put(g, "Goat", 22, 0, hostile: false);
        Place(g, "Wall", 55, 13);
        var behind = Put(g, "Goat", 15, 3, hostile: false);
        Rig(g, high: false);
        for (var i = 0; i < 3; i++) g.Wait();
        // 3d5 擲最小是 3、＋12 是 15；2d50 擲最小是 2、＋200 是 202，之後每回合降溫 5
        foreach (var hit in new[] { near, mid, left })
        {
            Assert.Equal(100_000 - 15, Hp(hit));
            Assert.InRange(Thermal.Of(hit), 222, 227);
        }
        foreach (var safe in new[] { far, behind })
        {
            Assert.Equal(100_000, Hp(safe));
            Assert.Equal(25, Thermal.Of(safe));
        }
        Assert.Equal(30, wallTrap.Left);

        for (var i = 0; i < 3; i++) g.Wait();
        Assert.True(Hp(near) <= 100_000 - 30);
        Assert.Equal(30, wallTrap.Left);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 第四階以上才有噴火機關()
    {
        var flames = 0;
        for (var seed = 0; seed < 4; seed++)
            foreach (var (ruin, level) in Levels(new ZoneManager(seed)))
                foreach (var trap in level.AllObjects().Where(o => o.HasPart<WallTrap>()))
                {
                    if (!trap.GetPart<WallTrap>()!.Flame) continue;
                    flames++;
                    Assert.True(ruin.Tier >= 4);
                }
        Assert.True(flames > 0);
    }

    private static IEnumerable<(Ruin Ruin, Zone Level)> Levels(ZoneManager zm) =>
        zm.Ruins.All.SelectMany(r => Enumerable.Range(Zone.SurfaceZ, r.Below.Count + 1).Select(z => (r, zm.GetZone(r.WX, r.WY, z))));

    [Fact]
    public void 著火的生物照亮三格()
    {
        var g = Field();
        Assert.NotEqual(LightLevel.Light, Lighting.Compute(g.Zone, g.Player)[43, 12]);
        SetTemp(g.Player, 400);
        var map = Lighting.Compute(g.Zone, g.Player);
        Assert.Equal(LightLevel.Light, map[40, 12]);
        Assert.Equal(LightLevel.Light, map[43, 12]);
        Assert.NotEqual(LightLevel.Light, map[44, 12]);
    }

    [Fact]
    public void 舊存檔熾血藥水多出來的Heat屬性讀得進去()
    {
        var g = Field();
        Drink(g, "BlazePotion");
        var path = Path.Combine(Path.GetTempPath(), $"fe-fire-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var json = File.ReadAllText(path)
                .Replace($"\"FormatVersion\":{SaveGame.FormatVersion}", "\"FormatVersion\":34")
                .Replace("{\"Type\":\"BlazeEffect\"", "{\"Type\":\"BlazeEffect\",\"Heat\":\"350\"");
            File.WriteAllText(path, json);
            var back = SaveGame.Load(path)!;
            Assert.True(back.Player.HasEffect<BlazeEffect>());
            Assert.Equal(25, Thermal.Of(back.Player));
        }
        finally { File.Delete(path); }
    }
}
