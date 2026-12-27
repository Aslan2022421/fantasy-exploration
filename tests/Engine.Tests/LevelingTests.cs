using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class LevelingTests
{
    public LevelingTests() => TestData.Load();

    private static void Award(GameState g, int amount) =>
        typeof(GameState).GetMethod("AwardXp", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(g, new object[] { amount });

    // 在旁邊放一隻一碰就死、不會還手的生物，打到死；回傳得到多少經驗
    private static int Kill(GameState g, string blueprint, int level = 0)
    {
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        var (dx, dy) = TestData.FreeDir(g);
        var foe = GameObjectFactory.Create(blueprint);
        foe.GetStat(Stats.Hitpoints)!.BaseValue = 1;
        if (level > 0) foe.GetStat(Stats.Level)!.BaseValue = level;
        foe.RemovePart(foe.GetPart<MeleeWeapon>()!);
        g.Zone.Add(foe, g.Player.X + dx, g.Player.Y + dy);
        var before = g.Xp;
        for (var n = 0; n < 500 && !foe.IsDead; n++) g.ForceAttack(dx, dy);
        Assert.True(foe.IsDead);
        return g.Xp - before;
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 220)]
    [InlineData(3, 505)]
    [InlineData(5, 1975)]
    [InlineData(10, 15100)]
    [InlineData(20, 120100)]
    public void 升級門檻照Qud的算式(int level, int xp) => Assert.Equal(xp, GameState.XpForLevel(level));

    [Fact]
    public void 打倒生物給的經驗看等級與身分()
    {
        var deer = GameObjectFactory.Create("Deer");
        Assert.Equal(25, GameState.XpValue(deer));
        Assert.Equal(10, GameState.XpValue(GameObjectFactory.Create("Goblin")));
        deer.Tags["Role"] = "Minion";
        Assert.Equal(10, GameState.XpValue(deer));
        deer.Tags["Role"] = "Hero";
        Assert.Equal(100, GameState.XpValue(deer));
        Assert.Equal(25, Kill(new GameState(3), "Deer"));
        Assert.Equal(10, Kill(new GameState(3), "Goblin"));
        // 狼照 Qud 的 Dog 是雜兵
        Assert.Equal(10, Kill(new GameState(3), "Wolf"));
    }

    [Theory]
    [InlineData(4, 1, 25)]
    [InlineData(5, 1, 12)]
    [InlineData(10, 1, 2)]
    [InlineData(15, 1, 0)]
    [InlineData(15, 15, 375)]
    [InlineData(5, 20, 500)]
    public void 打比自己弱很多的經驗會變少(int mine, int theirs, int expected)
    {
        var g = new GameState(3);
        g.Player.GetStat(Stats.Level)!.BaseValue = mine;
        g.Player.GetStat(Stats.XP)!.BaseValue = GameState.XpForLevel(mine);
        Assert.Equal(expected, Kill(g, "Deer", theirs));
    }

    [Fact]
    public void 升級加生命_三級給屬性點_六級每項屬性加一_受的傷不會補()
    {
        var g = new GameState(3);
        var hp = g.Player.GetStat(Stats.Hitpoints)!;
        hp.Penalty = 5;
        Award(g, 219);
        Assert.Equal(1, g.Level);
        Award(g, 1);
        Assert.Equal(2, g.Level);
        Assert.InRange(hp.BaseValue, 17, 20);
        Assert.Equal(5, hp.Penalty);
        Assert.Equal(0, g.AttributePoints);
        // 一次跨好幾級：每一級都算
        Award(g, GameState.XpForLevel(6) - g.Xp);
        Assert.Equal(6, g.Level);
        Assert.Equal(1, g.AttributePoints);
        Assert.Equal(new[] { 2, 3, 4, 5, 6 }, g.LevelUps.Select(u => u.Level));
        Assert.Contains("屬性點 +1", g.LevelUps[1].Gains);
        Assert.Contains("每項屬性 +1", g.LevelUps[4].Gains);
        foreach (var (stat, _) in GameState.Attributes) Assert.Equal(17, g.Player.Stat(stat));
    }

    [Fact]
    public void 花屬性點加一項屬性_沒點數或到一百就不能加()
    {
        var g = new GameState(3);
        Assert.False(g.RaiseAttribute(Stats.Strength));
        g.Player.GetStat(Stats.AP)!.BaseValue = 2;
        Assert.True(g.RaiseAttribute(Stats.Strength));
        Assert.Equal((17, 1), (g.Player.Stat(Stats.Strength), g.AttributePoints));
        Assert.Equal(0, g.Actions.Segments);
        g.Player.GetStat(Stats.Charisma)!.BaseValue = 100;
        Assert.False(g.RaiseAttribute(Stats.Charisma));
        Assert.Equal(1, g.AttributePoints);
    }

    // 體質 17 → 18：生命 +1，修正 0 → 1，過去四級各補 1
    [Fact]
    public void 等級高時體質的修正變多少_每一級都補()
    {
        var me = GameObjectFactory.Create("Adventurer");
        me.GetStat(Stats.Level)!.BaseValue = 5;
        me.GetStat(Stats.Constitution)!.BaseValue = 17;
        me.GetStat(Stats.Hitpoints)!.BaseValue = 30;
        me.ChangeBase(Stats.Constitution, 1);
        Assert.Equal(35, me.GetStat(Stats.Hitpoints)!.BaseValue);
    }

    [Fact]
    public void 第一次走進別的村莊給經驗_開局的村莊不給_回報任務給經驗()
    {
        var g = new GameState(3);
        var home = (g.Zone.WX, g.Zone.WY);
        Assert.Equal(0, g.Xp);
        var village = (from x in Enumerable.Range(0, ZoneManager.WorldWidth) from y in Enumerable.Range(0, ZoneManager.WorldHeight)
            where g.World.IsVillage(x, y) && (x, y) != home select (x, y)).First();
        TestData.Travel(g, village.x, village.y);
        var found = 250 * g.Zone.Tier;
        Assert.Equal(found, g.Xp);
        TestData.Travel(g, home.WX, home.WY);
        TestData.Travel(g, village.x, village.y);
        Assert.Equal(found, g.Xp);
        var q = TestData.AnyQuest(g);
        g.AcceptQuest(q);
        q.Progress = q.Need;
        g.TurnInQuest(q);
        Assert.Equal(found + 100, g.Xp);
    }

    [Fact]
    public void 等級與經驗跟著存檔()
    {
        var g = new GameState(3);
        Award(g, 600);
        var path = Path.Combine(Path.GetTempPath(), $"fe-level-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal((g.Level, g.Xp, g.AttributePoints), (back.Level, back.Xp, back.AttributePoints));
            Assert.Equal((3, 600, 1), (back.Level, back.Xp, back.AttributePoints));
        }
        finally { File.Delete(path); }
    }
}
