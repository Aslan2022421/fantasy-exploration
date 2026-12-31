using FantasyExploration.Engine;
using static FantasyExploration.Engine.Tests.PotionHelp;

namespace FantasyExploration.Engine.Tests;

// D7-6 藥水：七種的效果與回合數、餵別人、過量、投擲與近戰
public class PotionTests
{
    public PotionTests() => TestData.Load();

    [Theory]
    [InlineData("SalvePotion", 1, 5, 5)]
    [InlineData("SalvePotion", 20, 18, 5)]
    [InlineData("UbernostrumPotion", 1, 5, 10)]
    public void 回血剛好那麼多次(string potion, int level, int each, int times)
    {
        var g = Field();
        g.Player.GetStat(Stats.Level)!.BaseValue = level;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 900;
        Drink(g, potion);
        for (var i = 0; i < times + 3; i++) g.Wait();
        Assert.Equal(100 + each * times, Hp(g.Player));
        Assert.Empty(g.Player.Effects);
    }

    [Fact]
    public void 喝過就認得_用掉一瓶_花一個動作()
    {
        var g = Field();
        var salve = Give(g, "SalvePotion", 2);
        var before = g.Actions.Segments;
        g.Perform(salve, Tonic.Apply);
        Assert.Equal(1, salve.Count);
        Assert.Equal("癒傷藥水", salve.Name);
        Assert.Equal(before + ActionManager.SegmentsPerTurn, g.Actions.Segments);
        g.Perform(salve, Tonic.Apply);
        Assert.DoesNotContain(salve, g.Bag.Objects);
    }

    [Fact]
    public void 回春靈藥結束時清掉流血中毒生病()
    {
        var g = Field();
        g.Player.ApplyEffect(new IllEffect { Duration = 500 });
        g.Player.ApplyEffect(new BleedingEffect { SaveTarget = 1000 });
        Drink(g, "UbernostrumPotion");
        for (var i = 0; i < 10; i++) g.Wait();
        // 流過的血還沾在身上，不算
        Assert.Empty(g.Player.Effects.Where(e => e is not LiquidEffect));
    }

    [Theory]
    [InlineData("BlazePotion")]
    [InlineData("HulkHoneyPotion")]
    [InlineData("SkulkPotion")]
    [InlineData("RubbergumPotion")]
    public void 數值改變_存檔讀檔一樣_結束後退回(string potion)
    {
        var g = Field();
        var before = ConditionTests.Numbers(g.Player);
        Drink(g, potion);
        var during = ConditionTests.Numbers(g.Player);
        Assert.NotEqual(before, during);
        var back = ConditionTests.Reload(g);
        Assert.Equal(during, ConditionTests.Numbers(back.Player));
        Assert.Equal(g.Player.Effects.Single().Duration, back.Player.Effects.Single().Duration);
        back.Player.Effects.Single().Duration = 1;
        back.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        back.Wait();
        Assert.Empty(back.Player.Effects);
        Assert.False(back.Player.HasPart<LightSource>());
        back.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        Assert.Equal(before, ConditionTests.Numbers(back.Player));
    }

    [Fact]
    public void 熾血藥水_站著到體溫350就結束並著火_一直走不會()
    {
        var g = Field();
        Drink(g, "BlazePotion");
        Assert.Equal((120, 100, -50), (g.Player.Stat(Stats.Speed), g.Player.Stat(Stats.HeatResistance), g.Player.Stat(Stats.ColdResistance)));
        g.Wait();
        g.Wait();
        Assert.True(g.Player.HasEffect<BlazeEffect>());
        // 站著不動 +120，第三次到 385：藥效結束、體溫留著所以著火
        g.Wait();
        Assert.False(g.Player.HasEffect<BlazeEffect>());
        Assert.True(g.Player.HasEffect<BurningEffect>());
        Assert.True(Thermal.Of(g.Player) >= Thermal.BurningAt);

        // 一直走：超過 45 才每回合 −20，體溫不會升
        g.Player.RemoveEffects(e => e is BurningEffect or BlazeEffect);
        Thermal.Change(g.Player, Thermal.Normal - Thermal.Of(g.Player));
        Drink(g, "BlazePotion");
        for (var i = 0; i < 20; i++) g.PlayerStep(i % 2 == 0 ? 1 : -1, 0);
        Assert.True(g.Player.HasEffect<BlazeEffect>());
        Assert.True(Thermal.Of(g.Player) < Thermal.BurningAt);
    }

    [Fact]
    public void 熾血藥水_不怕火_自己放的火多四分之一()
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0);
        Drink(g, "BlazePotion");
        Assert.Equal(0, Damage.Deal(g.Player, 50, null, new[] { DamageTags.Fire, DamageTags.IgnoreResist }));
        Assert.Equal(13, Damage.Deal(goat, 10, g.Player, new[] { DamageTags.Heat }));
        Assert.Equal(10, Damage.Deal(goat, 10, g.Player));
    }

    [Fact]
    public void 蠻力蜜_數值_解除並擋住恐懼_耗生命()
    {
        var g = Field();
        g.Player.GetStat(Stats.Level)!.BaseValue = 4;
        g.Player.ApplyEffect(new TerrifiedEffect { Duration = 1, AtX = 70, AtY = 12 });
        var strength = g.Player.Stat(Stats.Strength);
        Drink(g, "HulkHoneyPotion");
        Assert.False(g.Player.HasEffect<TerrifiedEffect>());
        Assert.False(g.Player.ApplyEffect(new TerrifiedEffect { Duration = 5, AtX = 70, AtY = 12 }));
        Assert.Equal((strength + 9, 75, 1012), (g.Player.Stat(Stats.Strength), g.Player.Stat(Stats.MoveSpeed), g.Player.GetStat(Stats.Hitpoints)!.BaseValue));
        for (var i = 0; i < 9; i++) g.Wait();
        // 10 次、每次 10.12
        Assert.Equal(1012 - 101, Hp(g.Player));
    }

    [Theory]
    [InlineData(1000, 1)]
    [InlineData(1005, 1)]
    [InlineData(900, 100)]
    public void 蠻力蜜_重傷時收回上限至少留一(int hurt, int left)
    {
        var g = Field();
        g.Player.GetStat(Stats.Level)!.BaseValue = 4;
        g.Player.ApplyEffect(new HulkHoneyEffect { Duration = 5 });
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = hurt;
        g.Player.RemoveEffects(e => e is HulkHoneyEffect);
        Assert.Equal(left, Hp(g.Player));
        Assert.False(g.PlayerDead);
    }

    [Fact]
    public void 蠻力蜜_不會把自己耗死()
    {
        var g = Field(hp: 200);
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 198;
        Drink(g, "HulkHoneyPotion");
        for (var i = 0; i < 60; i++) g.Wait();
        Assert.Empty(g.Player.Effects);
        Assert.Equal(1, Hp(g.Player));
    }

    [Fact]
    public void 夜行藥水_白天變慢_夜裡變快_看得到黑暗_時間相加()
    {
        var g = Field();
        Drink(g, "SkulkPotion");
        Assert.True(g.Now.IsDay);
        Assert.Equal((80, 13), (g.Player.Stat(Stats.MoveSpeed), g.Player.Stat(Stats.Agility)));
        Assert.True(g.Player.GetPart<LightSource>() is { Radius: 8, Darkvision: true });
        while (g.Now.IsDay) g.Actions.Segments += 50 * ActionManager.SegmentsPerTurn;
        g.Wait();
        Assert.Equal((140, 20), (g.Player.Stat(Stats.MoveSpeed), g.Player.Stat(Stats.Agility)));
        var left = g.Player.GetEffect<SkulkEffect>()!.Duration;
        g.Player.ApplyEffect(new SkulkEffect { Duration = 1000 });
        Assert.Equal(left + 1000, Assert.Single(g.Player.Effects).Duration);
    }

    [Fact]
    public void 韌膠藥水_抗性_鈍擊與墜落剩四分之一_抵抗()
    {
        var g = Field();
        var armor = g.Player.ArmorValue;
        Drink(g, "RubbergumPotion");
        Assert.Equal((100, 50, armor - 1), (g.Player.Stat(Stats.ElectricResistance), g.Player.Stat(Stats.ColdResistance), g.Player.ArmorValue));
        Assert.Equal(10, Damage.Deal(g.Player, 40, null, new[] { DamageTags.Falling }));
        Assert.Equal(10, Damage.Deal(g.Player, 40, null, null, GameObjectFactory.Create("Club")));
        Assert.Equal(40, Damage.Deal(g.Player, 40, null, null, GameObjectFactory.Create("CopperLongSword")));
        // 固定擲 19
        var rng = new Fixed19();
        var roll = 19 + g.Player.StatMod(Stats.Strength);
        Assert.True(SavingThrow.Make(g.Player, Stats.Strength, roll + 5, rng, vs: "Stuck"));
        Assert.False(SavingThrow.Make(g.Player, Stats.Strength, roll + 6, rng, vs: "Stuck"));
        Assert.False(SavingThrow.Make(g.Player, Stats.Strength, roll - 4, rng, vs: "Bleeding"));
    }

    private sealed class Fixed19 : Random { public override int Next(int min, int max) => 19; }

    [Fact]
    public void 古神漿_多一點屬性點_不算藥效()
    {
        var g = Field();
        Drink(g, "NectarPotion");
        Assert.Equal(1, g.AttributePoints);
        Assert.Empty(g.Player.Effects);
        Assert.Contains("古神漿", g.Log[^1]);
    }

    [Fact]
    public void 餵旁邊的人_不願意_敵對_自己都不行_也不用掉()
    {
        var g = Field();
        var friend = Put(g, "Villager", 1, 0);
        Put(g, "Goblin", 0, 1, hostile: true);
        var salve = Give(g, "SalvePotion", 2);
        var before = g.Actions.Segments;
        g.GivePotion(salve, 41, 12);
        Assert.EndsWith("不想讓你用藥。要用只能拿藥打牠。", g.Log[^1]);
        g.GivePotion(salve, 40, 13);
        Assert.EndsWith("不想讓你用藥。要用只能拿藥打牠。", g.Log[^1]);
        g.GivePotion(salve, 40, 12);
        g.GivePotion(salve, 39, 12);
        g.GivePotion(salve, 44, 12);
        Assert.Equal((2, before), (salve.Count, g.Actions.Segments));
        friend.GetStat(Stats.Hitpoints)!.Penalty = 50;
        g.GivePotion(salve, 41, 12);
        Assert.True(friend.HasEffect<SalveEffect>());
        Assert.Equal((1, before + ActionManager.SegmentsPerTurn), (salve.Count, g.Actions.Segments));
        Assert.Equal("癒傷藥水", salve.Name);
        g.GivePotion(Give(g, "BlazePotion"), 41, 12);
        Assert.False(friend.HasEffect<BlazeEffect>());
    }

    [Fact]
    public void 沒有代謝的_不生效也不用掉()
    {
        var g = Field();
        var friend = Put(g, "Villager", 1, 0);
        friend.Tags["NoMetabolism"] = "1";
        friend.GetStat(Stats.Hitpoints)!.Penalty = 50;
        var salve = Give(g, "SalvePotion");
        g.GivePotion(salve, 41, 12);
        Assert.EndsWith("沒有作用。", g.Log[^1]);
        Assert.Contains(salve, g.Bag.Objects);
        Assert.Empty(friend.Effects);
    }

    // 擲最小（必定沒過）：舊的過量，新的照常；擲最大（必定過）：兩個都在
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void 第二種藥_舊的可能過量_新的照常(bool high, int effects)
    {
        var g = Field();
        Drink(g, "SalvePotion");
        Rig(g, high);
        Drink(g, "RubbergumPotion");
        Assert.Equal(effects, g.Player.Effects.Count());
        Assert.True(g.Player.HasEffect<RubbergumEffect>());
        Assert.Equal(!high, g.Log.Any(l => l.Contains("起了衝突")));
    }

    [Fact]
    public void 過量的難度十六_每多一種加三_古神漿不算但會引發()
    {
        var g = Field();
        GameObjectFactory.RegisterParts(typeof(SaveSpy).Assembly);
        var spy = g.Player.AddPart(new SaveSpy());
        Drink(g, "NectarPotion");
        Drink(g, "SalvePotion");
        Assert.Empty(spy.Difficulties);
        Rig(g, high: true);
        Drink(g, "RubbergumPotion");
        Assert.Equal(new[] { 16 }, spy.Difficulties);
        Drink(g, "NectarPotion");
        Assert.Equal(new[] { 16, 19, 19 }, spy.Difficulties);
    }

    public sealed class SaveSpy : Part, IHandle<SavingThrowEvent>
    {
        public List<int> Difficulties { get; } = new();
        public bool HandleEvent(SavingThrowEvent e)
        {
            if (e.Vs == "Overdose") Difficulties.Add(e.Difficulty);
            return true;
        }
    }

    [Fact]
    public void 各種過量()
    {
        var g = Field();
        var p = g.Player;
        void Over<T>(TonicKind kind) where T : TonicEffect
        {
            p.RemoveEffects(_ => true);
            p.ApplyEffect(TonicEffect.Of(kind, Random.Shared)!);
            p.GetEffect<T>()!.Overdose(Random.Shared);
        }
        Over<SalveEffect>(TonicKind.Salve);
        Assert.Empty(p.Effects);
        Over<UbernostrumEffect>(TonicKind.Ubernostrum);
        Assert.Empty(p.Effects);
        Over<SkulkEffect>(TonicKind.Skulk);
        Assert.InRange(Assert.IsType<BlindEffect>(Assert.Single(p.Effects)).Duration, 21, 30);
        Over<HulkHoneyEffect>(TonicKind.HulkHoney);
        Assert.Equal(p.GetEffect<HulkHoneyEffect>()!.Duration, p.GetEffect<ConfusedEffect>()!.Duration);
        Over<BlazeEffect>(TonicKind.Blaze);
        Assert.IsType<BurningEffect>(Assert.Single(p.Effects));
        Assert.True(Thermal.Of(p) >= BlazeEffect.OverdoseTemp);
        var hp = Hp(p);
        for (var i = 0; i < 8; i++) g.Wait();
        Assert.True(hp > Hp(p));
        Assert.True(p.HasEffect<BurningEffect>());
        for (var i = 0; i < 40 && p.HasEffect<BurningEffect>(); i++) g.Wait();
        Assert.False(p.HasEffect<BurningEffect>());
        Over<RubbergumEffect>(TonicKind.Rubbergum);
        Rig(g, high: false);
        g.Zone.TryMove(p, 41, 12);
        Assert.True(p.HasEffect<ProneEffect>());
    }

    // 敏捷、力量很高：一定丟得到、丟得準
    private static GameObject Hold(GameState g, string potion, int count, string slot)
    {
        g.Player.GetStat(Stats.Agility)!.BaseValue = 2_000_016;
        g.Player.GetStat(Stats.Strength)!.BaseValue = 26;
        var pile = Give(g, potion, count);
        if (g.Body.In(slot) != null) g.Unequip(Body.Slots.Single(s => s.Id == slot));
        Assert.True(g.Equip(pile, Body.Slots.Single(s => s.Id == slot)));
        return g.Body.In(slot)!;
    }

    private static int OnGround(GameState g) => g.Zone.AllObjects().Where(o => o.HasPart<Tonic>()).Sum(o => o.Count);

    [Fact]
    public void 投擲_穿透就生效並用掉_自動補一瓶()
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0, hostile: true);
        goat.GetStat(Stats.AV)!.BaseValue = 0;
        Hold(g, "BlazePotion", 2, Body.ThrownSlot);
        Rig(g, high: true);
        g.Throw(43, 12);
        Assert.True(goat.HasEffect<BlazeEffect>());
        Assert.Equal(0, OnGround(g));
        Assert.Equal("熾血藥水", g.Body.In(Body.ThrownSlot)?.Name);
    }

    [Fact]
    public void 投擲_沒穿透就碎_沒丟中可以撿回()
    {
        var g = Field();
        var goat = Put(g, "Goat", 3, 0, hostile: true);
        goat.GetStat(Stats.AV)!.BaseValue = 1000;
        Hold(g, "BlazePotion", 2, Body.ThrownSlot);
        g.Throw(43, 12);
        Assert.Empty(goat.Effects);
        Assert.Equal(0, OnGround(g));
        Assert.Contains(g.Log, l => l.EndsWith("色的藥水碎了。"));
        g.Throw(40, 9);
        Assert.Equal(1, OnGround(g));
        Assert.DoesNotContain(g.Log, l => l.Contains("熾血"));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1000, false)]
    public void 丟自己照同樣規則(int armor, bool works)
    {
        var g = Field();
        Hold(g, "BlazePotion", 1, Body.ThrownSlot);
        g.Player.GetStat(Stats.AV)!.BaseValue = armor;
        g.Throw(40, 12);
        Assert.Equal(works, g.Player.HasEffect<BlazeEffect>());
        Assert.Equal(0, OnGround(g));
    }

    [Fact]
    public void 近戰_穿透就用掉_沒穿透留著()
    {
        var g = Field();
        var goat = Put(g, "Goat", 1, 0, hostile: true);
        goat.GetStat(Stats.AV)!.BaseValue = 1000;
        var potion = Hold(g, "RubbergumPotion", 1, "RightHand");
        Rig(g, high: true);
        g.PlayerStep(1, 0);
        // 擲最大打不中暴擊；敏捷很高一定命中，但穿不過護甲
        Assert.Same(potion, g.Body.In("RightHand"));
        Assert.False(goat.HasEffect<RubbergumEffect>());
        goat.GetStat(Stats.AV)!.BaseValue = -5;
        g.PlayerStep(1, 0);
        Assert.True(goat.HasEffect<RubbergumEffect>());
        Assert.Null(g.Body.In("RightHand"));
        Assert.Equal("韌膠藥水", potion.Name);
    }

    [Fact]
    public void 生物不會拿藥水來丟()
    {
        var g = Field();
        var goblin = Put(g, "Goblin", 4, 0, hostile: true);
        for (var i = 0; i < 5; i++) goblin.GetPart<Inventory>()!.Add(GameObjectFactory.Create(All[i]));
        for (var i = 0; i < 12; i++) g.Wait();
        Assert.Equal(5, goblin.GetPart<Inventory>()!.Objects.Count);
        Assert.Equal(0, OnGround(g));
        Assert.DoesNotContain(g.Log, l => l.Contains("丟"));
    }
}
