using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 老虎打中可能撲倒（ProneOnHit）
public class ProneOnHitTests
{
    public ProneOnHitTests() => TestData.Load();

    // 難度 10，加上老虎的力量修正 +2 是 12：修正 0 的人擲 12 以上才過（55% 倒地），−3 擲 15 以上（70%），+5 擲 7 以上（30%）；再乘兩成
    [Theory]
    [InlineData(10, 0.20 * 0.70)]
    [InlineData(16, 0.20 * 0.55)]
    [InlineData(26, 0.20 * 0.30)]
    public void 打中兩成機率_沒過力量才倒地(int strength, double share)
    {
        var tiger = GameObjectFactory.Create("Tiger");
        var rng = new Random(2);
        const int n = 20000;
        var victim = GameObjectFactory.Create("Goblin", rng);
        victim.GetStat(Stats.Strength)!.BaseValue = strength;
        var down = 0;
        for (var i = 0; i < n; i++)
        {
            var e = AttackHitEvent.FromPool();
            (e.Attacker, e.Target, e.Penetrations, e.Rng) = (tiger, victim, 0, rng);
            tiger.FireEvent(e);
            e.Return();
            if (victim.GetEffect<ProneEffect>() is not { } prone) continue;
            down++;
            victim.RemoveEffect(prone);
        }
        Assert.InRange(down / (double)n, share - 0.01, share + 0.01);
    }

    [Fact]
    public void 真的打起來會被撲倒_站起來之後還會再倒()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 100_000_000;
        ConditionTests.Put(g, "Tiger", 1, 0);
        for (var i = 0; i < 1000; i++) g.Wait();
        Assert.True(g.Log.Count(l => l == "你倒地了！") > 5);
        Assert.True(g.Log.Count(l => l == "你站起來了。") > 5);
        Assert.Contains(g.Log, l => l == "你站穩了，沒被老虎撲倒。");
    }

    [Theory]
    [InlineData(29)]
    [InlineData(30)]
    public void 舊存檔的老虎也會撲倒(int version)
    {
        var g = ConditionTests.Field();
        ConditionTests.Put(g, "Tiger", 6, 0);
        var path = Path.Combine(Path.GetTempPath(), $"fe-prone-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!;
            root["FormatVersion"] = version;
            foreach (var o in root["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()))
                if (o!["Parts"]!.AsArray() is var parts && parts.FirstOrDefault(p => (string?)p!["Type"] == nameof(ProneOnHit)) is { } later) parts.Remove(later);
            File.WriteAllText(path, root.ToJsonString());
            Assert.Equal(20, SaveGame.Load(path)!.Zone.Creatures.Single(o => o.Blueprint == "Tiger").GetPart<ProneOnHit>()!.Chance);
        }
        finally { File.Delete(path); }
    }
}
