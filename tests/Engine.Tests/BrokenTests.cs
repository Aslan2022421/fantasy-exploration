using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T1 損壞（D7-3）：生命掉到上限四分之一以下就壞掉，不消失；名字、價值、裝備與功能、容器漏液、存檔
public class BrokenTests
{
    public BrokenTests()
    {
        TestData.Load();
        Liquid.LoadXml("""
            <liquids>
              <liquid Name="TBreakWater" DisplayName="水" Color="Blue" Evaporativity="0" />
            </liquids>
            """);
        GameObjectFactory.LoadXml("""
            <objects>
              <object Name="TBreakBottle" Inherits="Item">
                <part Name="Render" DisplayName="水瓶" />
                <part Name="Physics" Takeable="true" Weight="1" />
                <part Name="LiquidVolume" MaxVolume="64" />
              </object>
            </objects>
            """);
    }

    // 冒險者旁邊沒有別人，時間不浮動
    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static void Hurt(GameObject o, int amount) => Damage.Deal(o, amount, null, null, null);

    [Fact]
    public void 生命掉到四分之一以下就壞掉_名字價值與不能再裝備()
    {
        var g = Quiet(2);
        var cap = GameObjectFactory.Create("LeatherCap");
        g.Bag.Add(cap);
        var value = cap.ValueEach;
        // 25 → 7（7×4＝28 還在上限 25 的四分之一以上），再打 1 點到 6 才掉到以下
        Hurt(cap, 18);
        Assert.False(cap.IsBroken);
        Hurt(cap, 1);
        Assert.True(cap.IsBroken);
        Assert.Equal(6, cap.Stat(Stats.Hitpoints));
        Assert.Equal("皮帽（壞了）", cap.Name);
        Assert.Equal(value * 0.01, cap.ValueEach, 6);
        Assert.False(g.Equip(cap, Body.Slots.Single(s => s.Id == "Head")));
        Assert.Contains(g.Log, l => l.Contains("壞了") && l.Contains("不能裝備"));
    }

    [Fact]
    public void 穿在身上的自動卸下放回背包並寫訊息_護甲與武器功能停掉()
    {
        var g = Quiet(3);
        var armor = g.Body.In("Body")!;
        Assert.Equal(2, g.Player.ArmorValue);
        Hurt(armor, 19);
        Assert.True(armor.IsBroken);
        Assert.Null(g.Body.In("Body"));
        Assert.Contains(armor, g.Bag.Objects);
        Assert.Equal(0, g.Player.ArmorValue);
        Assert.Contains(g.Log, l => l.Contains("皮甲壞了"));
        // 壞掉的武器打不出傷害、不會出現武器名稱
        var sword = g.Body.In("RightHand")!;
        sword.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite });
        var (dx, dy) = TestData.FreeDir(g);
        var dummy = GameObjectFactory.Create("Goblin");
        dummy.RemovePart(dummy.GetPart<MeleeWeapon>()!);
        dummy.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Zone.Add(dummy, g.Player.X + dx, g.Player.Y + dy);
        g.Log.Clear();
        g.PlayerStep(dx, dy);
        Assert.DoesNotContain(g.Log, l => l.StartsWith("你用青銅長劍"));
        Assert.Equal(0, dummy.GetStat(Stats.Hitpoints)!.Penalty);
    }

    [Fact]
    public void 壞掉的盾不算閃避也不算格擋()
    {
        var g = Quiet(4);
        var shield = GameObjectFactory.Create("WoodenShield");
        g.Bag.Add(shield);
        Assert.True(g.Equip(shield, Body.Slots.Single(s => s.Id == "LeftArm")));
        Assert.Equal(5, g.Player.DodgeValue);
        shield.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite });
        Assert.Equal(6, g.Player.DodgeValue);
        Assert.Null(g.Body.ReadyShield);
    }

    [Theory]
    [InlineData("OakTree", 25)]
    [InlineData("HouseWall", 100)]
    [InlineData("StairsDown", 9999)]
    [InlineData("QuestItem", 25)]
    [InlineData("Corpse", 25)]
    public void 牆樹樓梯任務物品屍體不會壞掉(string blueprint, int hp)
    {
        var o = GameObjectFactory.Create(blueprint);
        // 從上限打過四分之一、還大於 0
        var left = Math.Max(1, hp / 4 - 1);
        Hurt(o, hp - left);
        Assert.True(o.Stat(Stats.Hitpoints) > 0);
        Assert.False(o.IsBroken);
    }

    [Fact]
    public void 壞掉的容器每回合漏一份到腳下()
    {
        var g = Quiet(5);
        var bottle = GameObjectFactory.Create("TBreakBottle");
        var v = bottle.GetPart<LiquidVolume>()!;
        (v.Contents, v.Volume) = ("TBreakWater:1000", 3);
        g.Bag.Add(bottle);
        bottle.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite });
        g.Wait();
        Assert.Equal(2, v.Volume);
        var pool = Assert.Single(g.Zone.ObjectsAt(g.Player.X, g.Player.Y), o => o.HasPart<LiquidVolume>());
        Assert.Equal(1, pool.GetPart<LiquidVolume>()!.Volume);
        g.Wait();
        Assert.Equal(1, v.Volume);
    }

    [Fact]
    public void 壞的不跟好的併_存檔讀檔後還是壞的()
    {
        var g = Quiet(6);
        var brokenCap = GameObjectFactory.Create("LeatherCap");
        Hurt(brokenCap, 19);
        Assert.True(brokenCap.IsBroken);
        g.Bag.Add(brokenCap);
        g.Bag.Add(GameObjectFactory.Create("LeatherCap"));
        Assert.Equal(2, g.Bag.Objects.Count(o => o.Blueprint == "LeatherCap"));
        var path = Path.Combine(Path.GetTempPath(), $"fe-broken-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var broken = Assert.Single(back.Bag.Objects, o => o.IsBroken);
            Assert.Equal("皮帽（壞了）", broken.Name);
        }
        finally { File.Delete(path); }
    }
}
