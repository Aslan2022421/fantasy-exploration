using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// R7 飄字：暴擊「要害」、盾擋下「格擋」、五種狀態的名字；看不到的格子不飄；自願躺下不飄
public class FloatTextTests
{
    public FloatTextTests() => TestData.Load();

    private static GameState Quiet(int seed = 5)
    {
        var g = new GameState(seed) { UseLight = false };
        g.Actions.VaryEnergy = false;
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        TestData.NeverThirsty(g);
        TestData.Look(g);
        return g;
    }

    private static (int dx, int dy) FreeDir(GameState g) => TestData.FreeDir(g);

    // 冒險者一直打不還手、生命很高的山羊，總會打到一次暴擊
    [Fact]
    public void 暴擊飄要害()
    {
        var g = Quiet();
        var (dx, dy) = FreeDir(g);
        var target = GameObjectFactory.Create("Goat");
        target.RemovePart(target.GetPart<Brain>()!);
        target.GetStat(Stats.Hitpoints)!.BaseValue = 100000;
        g.Zone.Add(target, g.Player.X + dx, g.Player.Y + dy);
        TestData.Look(g);
        var found = false;
        for (var i = 0; i < 500 && !found; i++)
        {
            g.Floats.Clear();
            g.ForceAttackCell(target.X, target.Y);
            found = g.Floats.Any(f => f.Text == "要害" && f.Who == target && f.Color == 'y');
        }
        Assert.True(found);
    }

    // R32：打在冒險者身上的要害是橘紅
    [Fact]
    public void 冒險者被打中要害飄橘紅()
    {
        var g = Quiet();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100000;
        var (dx, dy) = FreeDir(g);
        var foe = GameObjectFactory.Create("Wolf");
        TestData.SetHostile(foe, true);
        g.Zone.Add(foe, g.Player.X + dx, g.Player.Y + dy);
        TestData.Look(g);
        FloatMark? mark = null;
        for (var i = 0; i < 500 && mark == null; i++)
        {
            g.Floats.Clear();
            g.Wait();
            mark = g.Floats.Where(f => f.Text == "要害" && f.Who == g.Player).Cast<FloatMark?>().FirstOrDefault();
        }
        Assert.Equal('R', mark!.Value.Color);
    }

    // 冒險者戴盾挨打，擋到的那一下飄「格擋」
    [Fact]
    public void 盾擋下飄格擋()
    {
        var g = Quiet();
        var shield = GameObjectFactory.Create("WoodenShield");
        g.Bag.Add(shield);
        Assert.True(g.Equip(shield, Body.Slots.Single(s => s.Id == "LeftArm")));
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100000;
        var (dx, dy) = FreeDir(g);
        var foe = GameObjectFactory.Create("Wolf");
        TestData.SetHostile(foe, true);
        g.Zone.Add(foe, g.Player.X + dx, g.Player.Y + dy);
        TestData.Look(g);
        var found = false;
        for (var i = 0; i < 300 && !found; i++)
        {
            g.Floats.Clear();
            g.Wait();
            found = g.Floats.Any(f => f.Text == "格擋" && f.Who == g.Player && f.Color == 'G');
        }
        Assert.True(found);
    }

    [Theory]
    [InlineData("暈眩")]
    [InlineData("昏迷")]
    [InlineData("倒地")]
    [InlineData("卡住")]
    [InlineData("麻痺")]
    public void 五種狀態掛上那一刻飄名字(string name)
    {
        var g = Quiet();
        var (dx, dy) = FreeDir(g);
        var target = GameObjectFactory.Create("Goat");
        target.RemovePart(target.GetPart<Brain>()!);
        g.Zone.Add(target, g.Player.X + dx, g.Player.Y + dy);
        TestData.Look(g);
        g.Floats.Clear();
        Effect effect = name switch
        {
            "暈眩" => new DazedEffect { Duration = 3 },
            "昏迷" => new StunEffect { Duration = 3 },
            "倒地" => new ProneEffect(),
            "卡住" => new StuckEffect { Duration = 3 },
            _ => new ParalyzedEffect { Duration = 3 },
        };
        Assert.True(target.ApplyEffect(effect));
        Assert.Contains(g.Floats, f => f.Text == name && f.Who == target && f.Color == 'R');
    }

    // 自願躺下不是倒地
    [Fact]
    public void 自願躺下不飄倒地()
    {
        var g = Quiet();
        g.Floats.Clear();
        Assert.True(g.Player.ApplyEffect(new ProneEffect { Voluntary = true }));
        Assert.DoesNotContain(g.Floats, f => f.Text == "倒地");
    }

    // 看不到的格子不飄
    [Fact]
    public void 看不到的格子不飄()
    {
        var g = Quiet();
        var far = GameObjectFactory.Create("Goat");
        far.RemovePart(far.GetPart<Brain>()!);
        var spot = (from x in Enumerable.Range(0, Zone.Width) from y in Enumerable.Range(0, Zone.Height)
            where !g.Visible[x, y] && g.Zone.CanEnter(far, x, y) select (x, y)).First();
        g.Zone.Add(far, spot.x, spot.y);
        TestData.Look(g);
        Assert.False(g.Visible[far.X, far.Y]);
        g.Floats.Clear();
        Assert.True(far.ApplyEffect(new ParalyzedEffect { Duration = 3 }));
        Assert.DoesNotContain(g.Floats, f => f.Who == far);
    }
}
