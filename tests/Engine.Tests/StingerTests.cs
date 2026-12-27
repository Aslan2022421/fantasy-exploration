using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 巨蠍的尾針：多久螫一次、刺進去才麻痺、難度、幾回合（Stinger、ParalyzeOnSting）
public class StingerTests
{
    public StingerTests() => TestData.Load();

    [Fact]
    [Trait("Speed", "Slow")]
    public void 每次攻擊兩成機率再螫一下_被螫中會麻痺()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000_000;
        ConditionTests.Put(g, "GiantScorpion", 1, 0);
        for (var i = 0; i < 3000; i++) g.Wait();
        var stings = g.Log.Count(l => l.StartsWith("巨蠍用尾針"));
        var claws = g.Log.Count(l => l.StartsWith("巨蠍夾中你") || l.StartsWith("巨蠍沒夾中你"));
        Assert.True(claws > 1500);
        Assert.InRange(stings / (double)claws, 0.17, 0.23);
        Assert.Contains(g.Log, l => l.StartsWith("巨蠍用尾針螫中你"));
        Assert.Contains(g.Log, l => l == "你麻痺了！");
        Assert.Contains(g.Log, l => l == "你抵抗住巨蠍的毒。");
        Assert.DoesNotContain(g.Log, l => l.StartsWith("巨蠍用尾針") && l.Contains("穿透 2 次"));
    }

    // 難度 14＋2×2＝18，加上巨蠍的體質修正 −2 是 16：修正 0 的人擲 16 以上才過（75% 麻痺），修正 +5 擲 11 以上（50%）
    [Theory]
    [InlineData(16, 0.75)]
    [InlineData(26, 0.50)]
    public void 沒過體質麻痺二到四回合(int constitution, double share)
    {
        var scorpion = GameObjectFactory.Create("GiantScorpion");
        var tail = GameObjectFactory.Create(scorpion.GetPart<Stinger>()!.Weapon);
        Assert.Equal(18, tail.GetPart<ParalyzeOnSting>()!.SaveTarget);
        var rng = new Random(2);
        var turns = new List<int>();
        for (var i = 0; i < 4000; i++)
        {
            var victim = GameObjectFactory.Create("Goblin", rng);
            victim.GetStat(Stats.Constitution)!.BaseValue = constitution;
            Sting(tail, scorpion, victim, 1, rng);
            if (victim.GetEffect<ParalyzedEffect>() is { } p) turns.Add(p.Duration);
        }
        Assert.InRange(turns.Count / 4000.0, share - 0.03, share + 0.03);
        foreach (var n in new[] { 2, 3, 4 }) Assert.InRange(turns.Count(t => t == n) / (double)turns.Count, 0.29, 0.38);
        Assert.InRange(turns.Min(), 2, 4);
        Assert.InRange(turns.Max(), 2, 4);
    }

    [Fact]
    public void 沒刺穿護甲就沒事()
    {
        var scorpion = GameObjectFactory.Create("GiantScorpion");
        var tail = GameObjectFactory.Create("ScorpionStinger");
        var rng = new Random(2);
        for (var i = 0; i < 200; i++)
        {
            var victim = GameObjectFactory.Create("Goblin", rng);
            Sting(tail, scorpion, victim, 0, rng);
            Assert.False(victim.HasEffect<ParalyzedEffect>());
        }
    }

    private static void Sting(GameObject tail, GameObject scorpion, GameObject victim, int penetrations, Random rng)
    {
        var e = AttackHitEvent.FromPool();
        (e.Attacker, e.Target, e.Penetrations, e.Rng) = (scorpion, victim, penetrations, rng);
        tail.FireEvent(e);
        e.Return();
    }

    [Fact]
    public void 舊存檔的巨蠍也有尾針()
    {
        var g = ConditionTests.Field();
        ConditionTests.Put(g, "GiantScorpion", 6, 0);
        var path = Path.Combine(Path.GetTempPath(), $"fe-sting-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            Assert.Equal("ScorpionStinger", Tail(SaveGame.Load(path)!).Weapon);
            var root = JsonNode.Parse(File.ReadAllText(path))!;
            root["FormatVersion"] = 29;
            foreach (var o in root["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()))
                if (o!["Parts"]!.AsArray() is var parts && parts.FirstOrDefault(p => (string?)p!["Type"] == nameof(Stinger)) is { } later) parts.Remove(later);
            File.WriteAllText(path, root.ToJsonString());
            Assert.Equal(20, Tail(SaveGame.Load(path)!).Chance);
        }
        finally { File.Delete(path); }

        static Stinger Tail(GameState back) => back.Zone.Creatures.Single(o => o.Blueprint == "GiantScorpion").GetPart<Stinger>()!;
    }
}
