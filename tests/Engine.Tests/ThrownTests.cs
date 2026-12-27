using System.Reflection;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S9 投擲（D6-1）：投擲武器格、任何東西都能裝；射程、偏移、準度、穿透與傷害；落地撿回、自動補同類
public class ThrownTests
{
    public ThrownTests() => TestData.Load();

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed, openField: true);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        TestData.Look(g);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Seen[x, y] = true;
        g.Actions.VaryEnergy = false;
        return g;
    }

    // 敏捷很高：偏移變 0、幾乎一定丟得準
    private static void SureHands(GameState g)
    {
        g.Player.GetStat(Stats.Agility)!.BaseValue = 2_000_016;
        g.Player.GetStat(Stats.Strength)!.BaseValue = 26;
    }

    private static GameObject EquipThrown(GameState g, string blueprint, int count = 1)
    {
        for (var i = 0; i < count; i++)
        {
            var o = GameObjectFactory.Create(blueprint);
            g.Bag.Add(o);
        }
        var item = g.Bag.Objects.First(o => o.Blueprint == blueprint);
        Assert.True(g.Equip(item, Body.Slots.Single(s => s.Id == Body.ThrownSlot)));
        return g.Body.In(Body.ThrownSlot)!;
    }

    private static IReadOnlySet<string> LastTags(GameObject o) =>
        (IReadOnlySet<string>)typeof(GameObject).GetProperty("LastDamageTags", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;

    private static GameObject Put(GameState g, string blueprint, int x, int y)
    {
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, x, y);
        return o;
    }

    [Fact]
    public void 開局投擲格是空的_沒裝就寫沒有投擲武器()
    {
        var g = Field();
        Assert.Null(g.Body.In(Body.ThrownSlot));
        Assert.Equal("你沒有投擲武器。", g.CannotThrow());
        g.Throw(12, 12);
        Assert.Equal("你沒有投擲武器。", g.Log[^1]);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 裝備欄有投擲武器格_任何東西都能裝()
    {
        var g = Field();
        var slot = Body.Slots.Single(s => s.Id == Body.ThrownSlot);
        Assert.Equal("投擲武器", slot.Name);
        // 不是武器的東西也能裝
        var food = GameObjectFactory.Create("QuestItem");
        g.Bag.Add(food);
        Assert.Contains(slot, Body.EquipSlotsFor(food));
        Assert.Empty(Body.SlotsFor(food));
        Assert.True(g.Equip(food, slot));
        Assert.Same(food, g.Body.In(Body.ThrownSlot));
        Assert.Null(g.CannotThrow());
        // 舊存檔沒有這一格，讀進來是空的；新存檔裝好的東西讀得回來
        var g2 = Field();
        Assert.Null(g2.Body.In(Body.ThrownSlot));
        var dagger = EquipThrown(g2, "CopperDagger");
        var path = Path.Combine(Path.GetTempPath(), $"fe-thrown-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g2, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal("銅匕首", back.Body.In(Body.ThrownSlot)?.Name);
            Assert.Same(back.Body.Equipped[Body.ThrownSlot], dagger.Zone == null ? back.Body.In(Body.ThrownSlot) : back.Body.In(Body.ThrownSlot));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 銅匕首照零件_其他東西鈍擊一d二穿透上限二()
    {
        var dagger = GameObjectFactory.Create("CopperDagger");
        Assert.Equal(new ThrowProfile(1, 2, 1, false), ThrowCombat.Profile(dagger));
        var club = GameObjectFactory.Create("Club");
        Assert.Equal(new ThrowProfile(1, 2, 2, true), ThrowCombat.Profile(club));
    }

    [Theory]
    [InlineData(0, 1, 5)]
    [InlineData(5, 6, 15)]
    [InlineData(-10, 1, 1)]
    public void 射程是四加力量修正加一至六(int strengthMod, int roll, int expected) =>
        Assert.Equal(expected, ThrowCombat.Range(strengthMod, roll));

    [Theory]
    [InlineData(10, 3, 7)]
    [InlineData(-10, 3, -7)]
    [InlineData(2, 5, 0)]
    [InlineData(-2, 5, 0)]
    [InlineData(5, -2, 7)]
    public void 偏移敏捷修正每點往零靠一度(int raw, int mod, int expected) =>
        Assert.Equal(expected, ThrowCombat.Offset(raw, mod));

    [Fact]
    public void 擲一d敏捷三以上才算準()
    {
        Assert.False(ThrowCombat.Accurate(1));
        Assert.False(ThrowCombat.Accurate(2));
        Assert.True(ThrowCombat.Accurate(3));
        Assert.True(ThrowCombat.Accurate(16));
        // 敏捷 16：1d16 有 14/16 會準（畫面四捨五入到整數百分比）
        Assert.Equal(0.875, ThrowCombat.AccurateChance(16));
    }

    [Fact]
    public void 丟到瞄準的格子_落地可以撿回_不另外花時間()
    {
        var g = Field();
        SureHands(g);
        EquipThrown(g, "CopperDagger");
        var before = g.Actions.Segments;
        g.Throw(15, 12);
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments - before);
        var landed = g.Zone.ObjectsAt(15, 12).Single(o => o.Blueprint == "CopperDagger");
        Assert.Same(g.Zone, landed.Zone);
        Assert.Equal((15, 12), (landed.X, landed.Y));
    }

    [Fact]
    public void 撞到擋路的東西停在前一格()
    {
        var g = Field();
        SureHands(g);
        Put(g, "OakTree", 13, 12);
        EquipThrown(g, "CopperDagger");
        g.Throw(15, 12);
        Assert.Empty(g.Zone.ObjectsAt(13, 12).Where(o => o.Blueprint == "CopperDagger"));
        var landed = g.Zone.ObjectsAt(12, 12).Single(o => o.Blueprint == "CopperDagger");
        Assert.Equal((12, 12), (landed.X, landed.Y));
    }

    [Fact]
    public void 打中生物_變成目前目標_傷害帶投擲標記()
    {
        var g = Field();
        SureHands(g);
        var wolf = Put(g, "Wolf", 12, 12);
        wolf.RemovePart(wolf.GetPart<MeleeWeapon>()!);
        wolf.RemovePart(wolf.GetPart<Brain>()!);
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        wolf.GetStat(Stats.Hitpoints)!.Penalty = 0;
        EquipThrown(g, "CopperDagger");
        g.Throw(12, 12);
        Assert.Contains("丟中狼", g.Log.Last(l => l.Contains("丟中狼")));
        Assert.Same(wolf, g.Target);
        Assert.Contains(DamageTags.Thrown, LastTags(wolf));
        Assert.Same(g.Zone, wolf.Zone);
        // 投擲物停在被打的那一格
        Assert.Contains(g.Zone.ObjectsAt(12, 12), o => o.Blueprint == "CopperDagger");
        // 俱樂部當投擲物加鈍擊
        var g2 = Field();
        SureHands(g2);
        var wolf2 = Put(g2, "Wolf", 12, 12);
        wolf2.RemovePart(wolf2.GetPart<MeleeWeapon>()!);
        wolf2.RemovePart(wolf2.GetPart<Brain>()!);
        wolf2.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        EquipThrown(g2, "Club");
        g2.Throw(12, 12);
        Assert.Contains(DamageTags.Blunt, LastTags(wolf2));
        Assert.Contains(DamageTags.Thrown, LastTags(wolf2));
    }

    [Fact]
    public void 沒丟準的會從所有生物身邊飛過去()
    {
        var g = Field();
        var goat = Put(g, "Goat", 12, 12);
        goat.RemovePart(goat.GetPart<Brain>()!);
        goat.GetStat(Stats.Hitpoints)!.BaseValue = 100000;
        goat.GetStat(Stats.Hitpoints)!.Penalty = 0;
        EquipThrown(g, "CopperDagger", 100);
        var missed = false;
        for (var i = 0; i < 100 && !missed; i++)
        {
            var before = goat.GetStat(Stats.Hitpoints)!.Penalty;
            var logCount = g.Log.Count;
            g.Throw(12, 12);
            if (g.Log.Skip(logCount).Any(l => l.Contains("沒有丟準")))
            {
                missed = true;
                Assert.Equal(before, goat.GetStat(Stats.Hitpoints)!.Penalty);
            }
            // 每次丟完都自動補了同類，可以繼續丟
            Assert.Equal("CopperDagger", g.Body.In(Body.ThrownSlot)?.Blueprint);
        }
        Assert.True(missed);
    }

    [Fact]
    public void 裝備格空了自動從背包補同一種()
    {
        var g = Field();
        SureHands(g);
        EquipThrown(g, "CopperDagger", 2);
        g.Bag.Add(GameObjectFactory.Create("Club"));
        g.Throw(12, 12);
        Assert.Equal("CopperDagger", g.Body.In(Body.ThrownSlot)?.Blueprint);
        Assert.DoesNotContain(g.Bag.Objects, o => o.Blueprint == "CopperDagger");
        Assert.Contains(g.Bag.Objects, o => o.Blueprint == "Club");
    }

    [Fact]
    public void 丟自己直接打在自己身上_東西掉在腳下()
    {
        var g = Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100;
        EquipThrown(g, "CopperDagger");
        var before = g.Actions.Segments;
        g.Throw(g.Player.X, g.Player.Y);
        Assert.Contains("丟向自己", g.Log.Last(l => l.Contains("丟向自己")));
        Assert.Contains(g.Zone.ObjectsAt(g.Player.X, g.Player.Y), o => o.Blueprint == "CopperDagger");
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments - before);
    }

    // 近、遠、超出射程、斜向、中間有別的生物
    [Theory]
    [InlineData(13, 12, false)]
    [InlineData(17, 12, false)]
    [InlineData(20, 12, false)]
    [InlineData(16, 15, false)]
    [InlineData(17, 12, true)]
    [Trait("Speed", "Slow")]
    public void 瞄準寫的命中率跟實際丟中的比例一致(int x, int y, bool other)
    {
        var g = Field();
        // 丟一千次會丟到天黑，看不到的不會變成目標
        g.UseLight = false;
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        GameObject Dummy(int dx, int dy)
        {
            var o = Put(g, "Wolf", dx, dy);
            o.RemovePart(o.GetPart<Brain>()!);
            o.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
            return o;
        }
        var target = Dummy(x, y);
        if (other) Dummy(14, 13);
        var dagger = GameObjectFactory.Create("CopperDagger");
        const int n = 1000;
        var percent = 0;
        var hits = 0;
        for (var i = 0; i < n; i++)
        {
            foreach (var o in g.Zone.AllObjects().Where(o => o.Blueprint == "CopperDagger").ToList()) g.Zone.Remove(o);
            dagger = GameObjectFactory.Create("CopperDagger");
            g.Body.Equipped[Body.ThrownSlot] = dagger;
            if (i == 0) percent = g.AimThrow(x, y).Percent;
            g.Log.Clear();
            g.Throw(x, y);
            if (g.Log.Any(l => l.StartsWith("你用銅匕首丟中")) && g.Target == target) hits++;
            g.SetTarget(null);
        }
        Assert.InRange(hits * 100.0 / n, percent - 5, percent + 5);
        Assert.InRange(percent, 5, 95);
    }

    [Fact]
    public void 放在投擲格的盾與護甲不加防禦_弓不會卸下遠程格()
    {
        var g = new GameState(5);
        var slot = Body.Slots.Single(s => s.Id == Body.ThrownSlot);
        var (av, dv) = (g.Player.ArmorValue, g.Player.DodgeValue);
        foreach (var blueprint in new[] { "LeatherCap", "WoodenShield", "CompoundBow" })
        {
            var item = GameObjectFactory.Create(blueprint);
            g.Bag.Objects.Add(item);
            Assert.True(g.Equip(item, slot));
            Assert.Same(item, g.ThrownWeaponObject);
            Assert.Equal((av, dv), (g.Player.ArmorValue, g.Player.DodgeValue));
            Assert.Null(g.Body.ReadyShield);
            Assert.Equal("ShortBow", g.Body.In(Body.RightMissileSlot)!.Blueprint);
        }
    }
}
