using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class CombatTests
{
    public CombatTests() => TestData.Load();

    [Theory]
    [InlineData(0, 5, 75)]
    [InlineData(0, 6, 70)]
    [InlineData(-1, 6, 65)]
    [InlineData(0, 30, 5)]
    [InlineData(10, -20, 100)]
    public void 命中率由敏捷與閃避值換算(int toHit, int dodge, int percent) =>
        Assert.Equal(percent, MeleeCombat.HitPercent(toHit, dodge));

    // 對照值：把 Qud 的擲骰全部列舉算出來的機率
    [Theory]
    [InlineData(0, 0, 99)]
    [InlineData(0, 2, 94)]
    [InlineData(0, 4, 78)]
    [InlineData(0, 6, 49)]
    [InlineData(0, 7, 25)]
    [InlineData(0, 8, 22)]
    [InlineData(0, 10, 17)]
    [InlineData(2, 10, 22)]
    public void 穿透率由加值與護甲值換算(int bonus, int armor, int percent) =>
        Assert.Equal(percent, MeleeCombat.PenetrationPercent(bonus, 1000, armor));

    [Fact]
    public void 力量修正超過武器上限的部分不算() =>
        Assert.Equal(MeleeCombat.PenetrationPercent(1, 1000, 6), MeleeCombat.PenetrationPercent(5, 1, 6));

    // 單次判定的機率拿 Qud 的擲法（1d10−2，擲到 8 累加重擲）直接擲來對
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 4)]
    [InlineData(0, 7)]
    [InlineData(3, 12)]
    public void 單次穿透機率跟_Qud_的擲法一致(int bonus, int armor)
    {
        var rng = new Random(1);
        var n = 200_000;
        var hits = 0;
        for (var i = 0; i < n; i++)
        {
            int total = 0, d;
            while ((d = rng.Next(1, 11) - 2) == 8) total += 8;
            if (total + d + bonus > armor) hits++;
        }
        Assert.InRange((double)hits / n, MeleeCombat.SingleChance(bonus, armor) - 0.005, MeleeCombat.SingleChance(bonus, armor) + 0.005);
    }

    [Theory]
    [InlineData(0, 1.56)]
    [InlineData(2, 1.11)]
    [InlineData(6, 0.49)]
    public void 平均穿透次數(int armor, double average)
    {
        var rng = new Random(2);
        var sum = 0;
        for (var i = 0; i < 100_000; i++) sum += MeleeCombat.RollPenetrations(0, 1000, armor, rng);
        Assert.InRange(sum / 100_000.0, average - 0.02, average + 0.02);
    }

    [Fact]
    public void 冒險者打狼_命中率暴擊率與傷害()
    {
        var me = GameObjectFactory.Create("Adventurer");
        var wolf = GameObjectFactory.Create("Wolf");
        Assert.Equal(2, wolf.ArmorValue);
        var weapon = me.GetPart<MeleeWeapon>()!;
        var rng = new Random(3);
        const int n = 50_000;
        int hits = 0, crits = 0;
        for (var i = 0; i < n; i++)
        {
            var r = MeleeCombat.Resolve(me, wolf, weapon, rng);
            Assert.Equal(75, r.HitPercent);
            Assert.InRange(r.Damage, r.Penetrations * weapon.MinDamage, r.Penetrations * weapon.MaxDamage);
            if (r.Hit) hits++;
            if (!r.Critical) continue;
            crits++;
            Assert.True(r.Hit && r.Penetrations >= 1);
        }
        Assert.InRange((double)hits / n, 0.74, 0.76);
        Assert.InRange((double)crits / n, 0.045, 0.055);
    }

    [Fact]
    public void 命中圖示記下穿透次數與盾擋()
    {
        var one = HitMark.FromMelee(1, 2, new MeleeResult(true, false, 0, 1, 3, 75, 50));
        Assert.Equal(HitKind.Penetrated, one.Kind);
        Assert.Equal(1, one.Penetrations);
        Assert.False(one.Blocked);
        var three = HitMark.FromMelee(1, 2, new MeleeResult(true, false, 0, 3, 9, 75, 50));
        Assert.Equal(3, three.Penetrations);
        var six = HitMark.FromMelee(1, 2, new MeleeResult(true, false, 0, 6, 12, 75, 50));
        Assert.Equal(6, six.Penetrations);
        var blocked = HitMark.FromMelee(1, 2, new MeleeResult(true, false, 1, 0, 0, 75, 20, true));
        Assert.Equal(HitKind.NoPenetration, blocked.Kind);
        Assert.True(blocked.Blocked);
        var miss = HitMark.FromMelee(1, 2, new MeleeResult(false, false, 0, 0, 0, 75, 0));
        Assert.Equal(HitKind.Miss, miss.Kind);
    }

    [Fact]
    public void 死掉以後存檔搬到死亡紀錄_死因是打死你的生物()
    {
        var g = new GameState(6);
        g.Actions.VaryEnergy = false;
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) g.Zone.Remove(o);
        var (dx, dy) = TestData.FreeDir(g);
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 100000;
        var bite = wolf.GetPart<MeleeWeapon>()!;
        bite.MinDamage = bite.MaxDamage = bite.PenBonus = 50;
        g.Zone.Add(wolf, g.Player.X + dx, g.Player.Y + dy);
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 15;
        g.Player.GetStat(Stats.DV)!.BaseValue = -100;
        var dir = Path.Combine(Path.GetTempPath(), $"fe-death-{Guid.NewGuid():N}");
        var path = Path.Combine(dir, "save.json");
        try
        {
            g.SavePath = path;
            SaveGame.Save(g, path);
            Assert.True(File.Exists(path));
            g.PlayerStep(dx, dy);
            Assert.True(g.PlayerDead);
            Assert.Equal("被狼殺死", g.DeathCause);
            Assert.False(File.Exists(path));
            var record = Assert.Single(Directory.GetFiles(Path.Combine(dir, "deaths"), "*.json"));
            Assert.Matches(@"\d{4}-\d{2}-\d{2}-\d{6}\.json$", record);
            Assert.Contains("\"Blueprint\":\"Wolf\"", File.ReadAllText(record));
            Assert.DoesNotContain(g.Log, l => l.Contains("你倒下了"));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void 實際打一場_訊息寫出百分比()
    {
        var g = FactionTests.Quiet(6);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        var (dx, dy) = TestData.FreeDir(g);
        var wolf = GameObjectFactory.Create("Wolf");
        g.Zone.Add(wolf, g.Player.X + dx, g.Player.Y + dy);
        for (var i = 0; i < 60 && !wolf.IsDead && !g.PlayerDead; i++) g.PlayerStep(wolf.X - g.Player.X, wolf.Y - g.Player.Y);
        Assert.True(wolf.IsDead);
        Assert.Contains(g.Log, l => l.StartsWith("你用青銅長劍砍中狼") && l.Contains("點傷害。[命中率 75%，穿透率 9"));
        Assert.Contains("狼死了。", g.Log);
        Assert.DoesNotContain(g.Log, l => l.Contains("擲出"));
    }
}
