using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class MissileTests
{
    public MissileTests() => TestData.Load();

    // 一片空地：清掉區裡所有生物、擋路的東西，冒險者站在 (10, 12)
    private static GameState Field(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || MissileCombat.Blocks(g.Zone, o.X, o.Y) || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        return g;
    }

    private static GameObject Put(GameState g, string blueprint, int x, int y)
    {
        var o = GameObjectFactory.Create(blueprint);
        // 身上隨機帶的東西拿掉，不然剛好是弓或匕首時會射、會丟
        if (o.IsCreature) o.GetPart<Inventory>()?.Objects.Clear();
        g.Zone.Add(o, x, y);
        return o;
    }

    private static int Arrows(GameState g) => g.Bag.Objects.Where(o => o.HasPart<Ammo>()).Sum(o => o.Count);

    [Fact]
    public void 開局帶著短弓與二十支木箭()
    {
        var g = new GameState(1);
        Assert.Equal("短弓", g.Body.In(Body.RightMissileSlot)!.Name);
        Assert.Equal(20, Arrows(g));
        Assert.Null(g.CannotFire());
    }

    // 照 Qud：每隻手一格遠程武器，弓佔兩格；裝哪一格兩格都算有，卸下時一起空出來
    [Fact]
    public void 弓佔兩格_裝上兩格都有_卸下兩格一起空()
    {
        var g = new GameState(1);
        var bow = g.Body.In(Body.RightMissileSlot)!;
        Assert.Same(bow, g.Body.In(Body.LeftMissileSlot));
        Assert.Equal(2, Body.Slots.Count(s => s.Type == "Missile"));
        Assert.Equal(2, Body.SlotsFor(bow).Count(s => s.Type == "Missile"));
        Assert.Equal(2, Body.Slots.Count(s => s.Name.EndsWith("遠程") && g.Body.In(s.Id) != null));
        var slot = Body.Slots.Single(s => s.Id == Body.LeftMissileSlot);
        g.Unequip(slot);
        Assert.Null(g.Body.In(Body.RightMissileSlot));
        Assert.Null(g.Body.In(Body.LeftMissileSlot));
        Assert.Contains(bow, g.Bag.Objects);
        var right = Body.Slots.Single(s => s.Id == Body.RightMissileSlot);
        Assert.True(g.Equip(bow, right));
        Assert.Same(bow, g.Body.In(Body.LeftMissileSlot));
        Assert.Equal(1, g.Body.Equipped.Count(kv => kv.Value == bow));
    }

    [Fact]
    public void 遠程武器取右手_右手空著才取左手_存檔兩格都回來()
    {
        var g = Field(1);
        var bow = g.Body.In(Body.RightMissileSlot)!;
        var left = Body.Slots.Single(s => s.Id == Body.LeftMissileSlot);
        g.Unequip(Body.Slots.Single(s => s.Id == Body.RightMissileSlot));
        Assert.Null(g.MissileWeaponObject);
        Assert.True(g.Equip(bow, left));
        Assert.Same(bow, g.MissileWeaponObject);
        var path = Path.Combine(Path.GetTempPath(), $"fe-bow-{Guid.NewGuid():N}.json");
        try
        {
            g.Bag.Objects.Add(GameObjectFactory.Create("WoodenShield"));
            var shield = g.Bag.Objects[^1];
            Assert.True(g.Equip(shield, Body.Slots.Single(s => s.Id == "RightArm")));
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal("短弓", back.Body.In(Body.RightMissileSlot)?.Name);
            Assert.Equal("短弓", back.Body.In(Body.LeftMissileSlot)?.Name);
            Assert.Equal(1, back.Body.Equipped.Count(kv => kv.Value.Blueprint == "ShortBow"));
            Assert.Equal(g.Player.CarriedWeight, back.Player.CarriedWeight);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 弓的名字後面寫背包裡會射出去的箭_沒有箭寫空()
    {
        var g = Field(1);
        var bow = g.Body.In(Body.RightMissileSlot)!;
        Assert.Equal("短弓［木箭］", g.DisplayName(bow));
        g.Bag.Objects.RemoveAll(o => o.HasPart<Ammo>());
        Assert.Equal("短弓［空］", g.DisplayName(bow));
        g.Bag.Objects.Add(GameObjectFactory.Create("BronzeArrow"));
        Assert.Equal("短弓［青銅箭］", g.DisplayName(bow));
        Assert.Equal("皮甲", g.DisplayName(g.Body.In("Body")!));
    }

    // 照 Qud：|2d20−21|−敏捷修正，最小 0；擲出小於 25 往一邊偏
    [Theory]
    [InlineData(21, 0, 0)]
    [InlineData(2, 0, -19)]
    [InlineData(40, 0, 19)]
    [InlineData(23, 0, -2)]
    [InlineData(25, 0, 4)]
    [InlineData(30, 3, 6)]
    [InlineData(22, 3, 0)]
    public void 偏移角度照Qud的算式(int roll, int aimMod, int expected) =>
        Assert.Equal(expected, MissileCombat.Variance(roll, aimMod));

    [Fact]
    public void 偏移角度的機率加起來是一()
    {
        Assert.Equal(1, MissileCombat.AngleOdds(0, 11, false).Values.Sum(), 6);
        Assert.Equal(1, MissileCombat.AngleOdds(2, 5, true).Values.Sum(), 6);
    }

    [Fact]
    public void 不偏時箭一定經過瞄準的那一格()
    {
        foreach (var (tx, ty) in new[] { (15, 12), (13, 20), (40, 3), (11, 13), (0, 0), (79, 24), (7, 18) })
            Assert.Contains((tx, ty), MissileCombat.Path(10, 12, tx, ty, 0));
    }

    // 畫面上寫的命中率要等於實際射中的比例：同一個位置射兩萬次，差距在 1.5% 以內
    [Fact]
    public void 命中率等於實際射中的比例()
    {
        var g = Field(3);
        var wolf = Put(g, "Wolf", 16, 14);
        var bow = g.MissileWeaponObject!.GetPart<MissileWeapon>()!;
        var arrow = GameObjectFactory.Create("WoodenArrow").GetPart<Ammo>()!;
        var percent = g.Aim(wolf.X, wolf.Y).Percent;
        var rng = new Random(7);
        var hits = 0;
        const int shots = 20000;
        for (var i = 0; i < shots; i++)
        {
            var angle = MissileCombat.RollAngle(g.Player.StatMod(bow.AimStat), bow.WeaponAccuracy, false, rng);
            var r = MissileCombat.Fly(g.Zone, g.Player, bow, arrow, MissileCombat.Path(10, 12, wolf.X, wolf.Y, angle), rng);
            if (r.Hit && r.Victim == wolf) hits++;
        }
        Assert.InRange(percent, 5, 95);
        Assert.InRange(100.0 * hits / shots, percent - 1.5, percent + 1.5);
    }

    [Fact]
    public void 中間有樹就射不到()
    {
        var g = Field(4);
        var wolf = Put(g, "Wolf", 16, 12);
        for (var y = 9; y <= 15; y++) Put(g, "OakTree", 13, y);
        Assert.Equal(0, g.Aim(wolf.X, wolf.Y).Percent);
    }

    [Fact]
    public void 射一發用掉一支箭_花一個動作()
    {
        var g = Field(5);
        g.Actions.VaryEnergy = false;
        var wolf = Put(g, "Wolf", 14, 12);
        g.Fire(wolf.X, wolf.Y);
        Assert.Equal(19, Arrows(g));
        Assert.Equal(10, g.Actions.Segments);
        Assert.Contains(g.Log, l => l.Contains("木箭") || l.Contains("短弓"));
    }

    // 照 Qud：先對著目前的目標，就算有別的敵人比較近
    [Fact]
    public void 瞄準先對著目前的目標()
    {
        var g = Field(10);
        var far = Put(g, "Wolf", 18, 12);
        var target = typeof(GameState).GetProperty("Target")!;
        target.SetValue(g, far);
        var near = Put(g, "Wolf", 12, 12);
        Assert.Equal(near, g.NearestVisibleFoe);
        Assert.Equal(far, g.DefaultAimTarget);
        target.SetValue(g, null);
        Assert.Equal(near, g.DefaultAimTarget);
    }

    // 照 Qud：射出時瞄準的生物就是目前的目標，射沒射中都一樣
    [Fact]
    public void 射出時瞄準的生物成為目前的目標()
    {
        for (var seed = 20; seed < 30; seed++)
        {
            var g = Field(seed);
            var wolf = Put(g, "Wolf", 20, 12);
            var goat = Put(g, "Goat", 13, 12);
            g.Fire(wolf.X, wolf.Y);
            if (!wolf.IsDead) Assert.Equal(wolf, g.Target);
        }
    }

    // 瞄準空地、箭打中別的敵人：原本沒有目標才換成牠
    [Fact]
    public void 沒有目標時打中的敵人成為目標()
    {
        var hits = 0;
        for (var seed = 30; seed < 60; seed++)
        {
            var g = Field(seed);
            var wolf = Put(g, "Wolf", 12, 12);
            g.Fire(20, 12);
            if (g.Target != null) { hits++; Assert.Equal(wolf, g.Target); }
        }
        Assert.True(hits > 0);
    }

    [Fact]
    public void 箭用完就不能射()
    {
        var g = Field(6);
        g.Bag.Objects.RemoveAll(o => o.HasPart<Ammo>());
        Assert.Equal("你沒有箭了。", g.CannotFire());
        g.Fire(14, 12);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 撿到同一種箭併成一疊()
    {
        var g = Field(7);
        var pile = Put(g, "WoodenArrow", g.Player.X, g.Player.Y);
        pile.GetPart<Stacker>()!.Count = 7;
        var count = pile.Count;
        g.PickUp(pile);
        Assert.Equal(20 + count, Arrows(g));
        Assert.Single(g.Bag.Objects, o => o.HasPart<Ammo>());
    }

    [Fact]
    public void 射中村民全村翻臉()
    {
        var g = Field(8);
        var villager = Put(g, "Villager", 12, 12);
        for (var i = 0; i < 30 && !g.IsHostile(villager); i++) g.Fire(villager.X, villager.Y);
        Assert.True(g.IsHostile(villager));
    }

    private static GameObject ArmedGoblin(GameState g, int x, int y)
    {
        var goblin = Put(g, "Goblin", x, y);
        var bag = goblin.GetPart<Inventory>()!.Objects;
        bag.Clear();
        bag.Add(GameObjectFactory.Create("ShortBow"));
        bag.Add(TestData.Arrows(20));
        return goblin;
    }

    private static int InventoryArrows(GameObject c) =>
        c.GetPart<Inventory>()!.Objects.Where(o => o.HasPart<Ammo>()).Sum(o => o.Count);

    [Fact]
    public void 有弓有箭的敵人會射冒險者_用掉一支箭()
    {
        var g = Field(11);
        var goblin = ArmedGoblin(g, 14, 12);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g.Wait();
        Assert.Equal(19, InventoryArrows(goblin));
        Assert.Contains(g.Log, l => l.Contains("哥布林") && (l.Contains("短弓") || l.Contains("木箭")));
    }

    // 箭的直線路線上不能有中立的生物、同伴，也不能有東西擋住；都沒有時才射
    [Fact]
    public void 直線上有中立生物或樹擋住_敵人就不射_走近()
    {
        foreach (var blocker in new[] { "Goat", "OakTree" })
        {
            var g = Field(12);
            var goblin = ArmedGoblin(g, 14, 12);
            // 跟哥布林同一派的山羊：不敵對的擋在中間就不射
            if (Put(g, blocker, 12, 12).GetPart<Brain>() is { } between) between.Faction = "Goblins";
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
            g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
            var before = g.Actions.Segments;
            g.Wait();
            Assert.Equal(20, InventoryArrows(goblin));
            Assert.DoesNotContain(g.Log, l => l.Contains("短弓"));
            Assert.True(g.Actions.Segments > before);
        }
    }

    [Fact]
    public void 直線上有別的敵人擋住_敵人就不射()
    {
        var g = Field(13);
        var goblin = ArmedGoblin(g, 14, 12);
        Put(g, "Goblin", 12, 12);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g.Wait();
        Assert.Equal(20, InventoryArrows(goblin));
        Assert.DoesNotContain(g.Log, l => l.Contains("短弓"));
    }

    [Fact]
    public void 相鄰的敵人用近戰不射箭_沒有箭也不射()
    {
        var g = Field(14);
        var goblin = ArmedGoblin(g, 11, 12);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g.Wait();
        Assert.Equal(20, InventoryArrows(goblin));
        var g2 = Field(15);
        var empty = Put(g2, "Goblin", 14, 12);
        empty.GetPart<Inventory>()!.Objects.Add(GameObjectFactory.Create("ShortBow"));
        g2.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g2.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g2.Wait();
        Assert.DoesNotContain(g2.Log, l => l.Contains("短弓"));
    }

    // 照 Qud 的 Brain.Attacked：被射到就鎖定，不管多遠
    [Fact]
    public void 遠處的敵人被射到就鎖定冒險者()
    {
        for (var seed = 40; seed < 80; seed++)
        {
            var g = Field(seed);
            var wolf = Put(g, "Wolf", 40, 12);
            wolf.GetPart<Brain>()!.Wanders = false;
            wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
            g.Wait();
            Assert.False(wolf.GetPart<Brain>()!.Locked);
            g.Fire(40, 12);
            if (!g.Log[^1].Contains("狼")) continue;
            Assert.True(wolf.GetPart<Brain>()!.Locked);
            // 能量有浮動，這一回合不一定輪到牠
            g.Wait();
            Assert.True(wolf.X < 40);
            return;
        }
        Assert.Fail("四十發都沒有碰到狼");
    }

    [Fact]
    public void 換上只佔一格的遠程武器_佔兩格的弓整把卸下()
    {
        var g = Field(1);
        var bow = g.Body.In(Body.RightMissileSlot)!;
        var small = GameObjectFactory.Create("ShortBow");
        small.GetPart<MissileWeapon>()!.UsesTwoSlots = false;
        g.Bag.Objects.Add(small);
        Assert.True(g.Equip(small, Body.Slots.Single(s => s.Id == Body.LeftMissileSlot)));
        Assert.Contains(bow, g.Bag.Objects);
        Assert.Same(small, g.Body.In(Body.LeftMissileSlot));
        Assert.Null(g.Body.In(Body.RightMissileSlot));
    }

    [Fact]
    public void 近戰攻擊留下命中圖示()
    {
        var g = Field(9);
        var wolf = Put(g, "Wolf", 11, 12);
        g.PlayerStep(1, 0);
        Assert.Contains(g.Marks, m => (m.X, m.Y) == (11, 12));
    }
}
