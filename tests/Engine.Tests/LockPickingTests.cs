using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 撬鎖：成功率、機關只射一次、生命至少剩 1、選單、存檔
public class LockPickingTests
{
    public LockPickingTests() => TestData.Load();

    // 冒險者右邊一扇鎖著的鐵門；modifier 是敏捷與智力的修正
    private static (GameState Game, GameObject Door) AtDoor(int seed, int modifier = 0)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        SetMods(g, modifier, modifier);
        foreach (var o in g.Zone.ObjectsAt(g.Player.X + 1, g.Player.Y).ToList()) g.Zone.Remove(o);
        var door = GameObjectFactory.Create(RuinFurnisher.LockedDoor);
        door.GetPart<Door>()!.Key = "1.2.13";
        g.Zone.Add(door, g.Player.X + 1, g.Player.Y);
        return (g, door);
    }

    private static void SetMods(GameState g, int agility, int intelligence)
    {
        g.Player.GetStat(Stats.Agility)!.BaseValue = 16 + 2 * agility;
        g.Player.GetStat(Stats.Intelligence)!.BaseValue = 16 + 2 * intelligence;
    }

    private static int Arrows(GameState g) => g.Log.Count(l => l.Contains("門上的機關射出一支箭"));

    [Theory]
    [InlineData(0, 30)]
    [InlineData(1, 33)]
    [InlineData(-3, 21)]
    [InlineData(-9, 5)]
    [InlineData(-8, 6)]
    [InlineData(21, 93)]
    [InlineData(22, 95)]
    public void 成功率三十加三倍修正_最低五最高九十五(int modifier, int chance) => Assert.Equal(chance, GameState.PickChanceAt(modifier));

    [Fact]
    public void 敏捷與智力取修正高的()
    {
        var (g, _) = AtDoor(1);
        SetMods(g, 4, -2);
        Assert.Equal(42, g.PickChance);
        SetMods(g, -2, 3);
        Assert.Equal(39, g.PickChance);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 真的照成功率成功()
    {
        var (g, door) = AtDoor(1);
        var opened = 0;
        for (var i = 0; i < 2000; i++)
        {
            var part = door.GetPart<Door>()!;
            part.Set(false);
            (part.Locked, part.Sprung) = (true, true);
            g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
            g.PickLock(door);
            if (!part.Locked) opened++;
        }
        Assert.InRange(opened / 2000.0, 0.26, 0.34);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 第一次失敗才中箭_傷害三到八_之後不再射_花一個動作()
    {
        var tested = 0;
        for (var seed = 0; seed < 30; seed++)
        {
            var (g, door) = AtDoor(seed);
            g.Actions.VaryEnergy = false;
            var part = door.GetPart<Door>()!;
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 40;
            g.PickLock(door);
            Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
            if (!part.Locked)
            {
                Assert.Equal((true, false, 0, 40), (part.Open, part.Sprung, Arrows(g), g.Player.Stat(Stats.Hitpoints)));
                continue;
            }
            tested++;
            Assert.Equal((false, true, 1), (part.Open, part.Sprung, Arrows(g)));
            Assert.InRange(40 - g.Player.Stat(Stats.Hitpoints), 3, 8);
            for (var i = 0; i < 200 && part.Locked; i++) g.PickLock(door);
            Assert.True(part.Open);
            Assert.Equal(1, Arrows(g));
        }
        Assert.True(tested > 10);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [Trait("Speed", "Slow")]
    public void 中箭生命至少剩一(int left)
    {
        for (var seed = 0; seed < 25; seed++)
        {
            var (g, door) = AtDoor(seed, -20);
            g.Player.GetStat(Stats.Hitpoints)!.BaseValue = left;
            g.PickLock(door);
            Assert.False(g.PlayerDead);
            Assert.InRange(g.Player.Stat(Stats.Hitpoints), 1, left);
        }
    }

    [Fact]
    public void 站在門邊的選單寫得出成功率_有鑰匙或沒上鎖就沒有這一項_太遠撬不到()
    {
        var (g, door) = AtDoor(2);
        var pick = g.ActionsFor(door).Single(a => a.Command == Door.Pick);
        Assert.Equal("撬鎖（成功率 30%）", pick.Text);
        Assert.True(g.InReach(door, pick));
        Assert.Equal(pick, g.ActionsFor(door).MaxBy(a => a.Default));
        Assert.Equal(Door.Toggle, g.UseOf(door)!.Command);

        var key = GameObjectFactory.Create(RuinFurnisher.Key);
        key.Tags["Key"] = "1.2.13";
        g.Bag.Add(key);
        Assert.DoesNotContain(g.ActionsFor(door), a => a.Command == Door.Pick);
        g.Bag.Objects.Remove(key);

        g.Zone.Remove(door);
        g.Zone.Add(door, g.Player.X + 2, g.Player.Y);
        var before = g.Actions.Segments;
        g.Perform(door, Door.Pick);
        g.PickLock(door);
        Assert.Equal(before, g.Actions.Segments);
        door.GetPart<Door>()!.Locked = false;
        Assert.DoesNotContain(g.ActionsFor(door), a => a.Command == Door.Pick);
    }

    [Fact]
    public void 機關射過了沒有跟著存檔()
    {
        var (g, door) = AtDoor(3, -20);
        while (Arrows(g) == 0) g.PickLock(door);
        var path = Path.Combine(Path.GetTempPath(), $"fe-pick-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var again = back.Zone.ObjectsAt(door.X, door.Y).Single(o => o.HasPart<Door>());
            Assert.True(again.GetPart<Door>()!.Sprung);
            var arrows = Arrows(back);
            for (var i = 0; i < 300 && again.GetPart<Door>()!.Locked; i++) back.PickLock(again);
            Assert.Equal(arrows, Arrows(back));
            Assert.True(again.GetPart<Door>()!.Open);
        }
        finally { File.Delete(path); }
    }

    // 寶箱不上鎖：鎖只在門上，沒有別的東西帶著鎖
    [Fact]
    public void 上鎖的只有門_箱子直接打得開()
    {
        foreach (var name in GameObjectFactory.Names.Where(n => GameObjectFactory.Get(n).Parts.Any(p => p.Name == nameof(Container))))
            Assert.DoesNotContain(GameObjectFactory.Get(name).Parts, p => p.Attrs?.ContainsKey("Locked") == true || p.Name == nameof(Door));
    }
}
