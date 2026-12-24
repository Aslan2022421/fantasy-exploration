using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S1 打中會流血的生物、沒有血的生物、繃帶、老虎不再撲倒
public class BleedingTests
{
    public BleedingTests() => TestData.Load();

    [Theory]
    [InlineData("Wolf", 35)]
    [InlineData("Jackal", 10)]
    [InlineData("Hyena", 10)]
    [InlineData("BrownBear", 100)]
    [InlineData("Bat", 25)]
    [InlineData("CaveSpider", 25)]
    [InlineData("Ghoul", 25)]
    [InlineData("Troll", 33)]
    [InlineData("Tiger", 0)]
    [InlineData("Boar", 0)]
    public void 打中讓人流血的機率_沒穿透也算(string blueprint, int percent)
    {
        var attacker = GameObjectFactory.Create(blueprint);
        var rng = new Random(3);
        const int n = 5000;
        var bled = 0;
        for (var i = 0; i < n; i++)
        {
            var victim = GameObjectFactory.Create("Goblin", rng);
            var e = AttackHitEvent.FromPool();
            (e.Attacker, e.Target, e.Penetrations, e.Rng) = (attacker, victim, 0, rng);
            attacker.FireEvent(e);
            e.Return();
            if (victim.GetEffect<BleedingEffect>() is not { } wound) continue;
            bled++;
            Assert.Equal(("1", 20, false), (wound.DamageDice, wound.SaveTarget, wound.Bandaged));
            Assert.Same(attacker, wound.Owner);
        }
        Assert.InRange(100.0 * bled / n, percent - 2.5, percent + 2.5);
    }

    [Theory]
    [InlineData("Skeleton", false)]
    [InlineData("Ghost", false)]
    [InlineData("AmethystMan", false)]
    [InlineData("Statue", false)]
    [InlineData("Zombie", true)]
    [InlineData("Wolf", true)]
    public void 沒有血的不會流血(string blueprint, bool bleeds) =>
        Assert.Equal(bleeds, GameObjectFactory.Create(blueprint).ApplyEffect(new BleedingEffect()));

    [Fact]
    public void 真的被棕熊打中就流血()
    {
        var g = ConditionTests.Field();
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1_000_000;
        ConditionTests.Put(g, "BrownBear", 1, 0);
        for (var i = 0; i < 100 && !g.Player.HasEffect<BleedingEffect>(); i++) g.Wait();
        Assert.True(g.Player.HasEffect<BleedingEffect>());
        Assert.Contains("你流血了！", g.Log);
    }

    [Fact]
    public void 繃帶_難度先降再擲_用掉一條花一個動作_包過不能再包()
    {
        var g = PotionHelp.Field();
        // 抵抗一律擲 1，止不住
        PotionHelp.Rig(g, high: false);
        var pile = PotionHelp.Give(g, "Bandage", 3);
        g.Player.ApplyEffect(new BleedingEffect { SaveTarget = 100 });
        var start = g.TurnsSurvived;
        g.Perform(pile, Bandage.Apply);
        var wound = g.Player.GetEffect<BleedingEffect>()!;
        Assert.True(wound.Bandaged);
        // 1d4+4 擲最小是 5；回合結束那一次沒過再少 1
        Assert.Equal(100 - 5 - 1, wound.SaveTarget);
        Assert.Equal((2, 1), (pile.Count, (int)(g.TurnsSurvived - start)));

        g.Perform(pile, Bandage.Apply);
        Assert.Equal("你的傷口已經包紮過了。", g.Log[^1]);
        Assert.Equal((2, 1), (pile.Count, (int)(g.TurnsSurvived - start)));

        // 疊上比較輕的照舊，比較重的又能再包
        g.Player.ApplyEffect(new BleedingEffect { SaveTarget = 20 });
        Assert.True(wound.Bandaged);
        g.Player.ApplyEffect(new BleedingEffect { SaveTarget = 20, DamageDice = "2" });
        Assert.False(wound.Bandaged);
        g.Perform(pile, Bandage.Apply);
        Assert.Equal(1, pile.Count);
        g.Player.ApplyEffect(new BleedingEffect { SaveTarget = 200 });
        Assert.False(wound.Bandaged);
    }

    [Fact]
    public void 難度降到擲得過就止住_沒在流血不花時間()
    {
        var g = PotionHelp.Field();
        PotionHelp.Rig(g, high: true);
        var pile = PotionHelp.Give(g, "Bandage", 2);
        g.Perform(pile, Bandage.Apply);
        Assert.Equal("你沒有在流血。", g.Log[^1]);
        Assert.Equal(2, pile.Count);
        g.Player.ApplyEffect(new BleedingEffect { SaveTarget = 100 });
        g.Perform(pile, Bandage.Apply);
        Assert.False(g.Player.HasEffect<BleedingEffect>());
        Assert.Equal(1, pile.Count);
    }

    [Fact]
    public void 先包傷害最重的那一個()
    {
        var g = PotionHelp.Field();
        // 抵抗一律擲 1，止不住
        PotionHelp.Rig(g, high: false);
        var pile = PotionHelp.Give(g, "Bandage", 2);
        foreach (var dice in new[] { "1", "3", "2" }) g.Player.ApplyEffect(new BleedingEffect { SaveTarget = 200, Stacks = false, DamageDice = dice });
        g.Perform(pile, Bandage.Apply);
        Assert.Equal("3", Assert.Single(g.Player.Effects.OfType<BleedingEffect>(), w => w.Bandaged).DamageDice);
    }

    [Fact]
    public void 幫旁邊的人包_敵對的不讓包_動不了就可以()
    {
        var g = PotionHelp.Field();
        // 抵抗一律擲 1，止不住
        PotionHelp.Rig(g, high: false);
        var pile = PotionHelp.Give(g, "Bandage", 5);
        var villager = PotionHelp.Put(g, "Villager", 1, 0);
        var wolf = PotionHelp.Put(g, "Wolf", 0, 1, hostile: true);
        foreach (var o in new[] { villager, wolf }) o.ApplyEffect(new BleedingEffect { SaveTarget = 200 });
        g.BandageAt(pile, 41, 12);
        Assert.True(villager.GetEffect<BleedingEffect>()!.Bandaged);
        Assert.Equal(4, pile.Count);
        g.BandageAt(pile, 40, 13);
        Assert.Equal((4, "狼不讓你包紮。"), (pile.Count, g.Log[^1]));
        g.BandageAt(pile, 45, 12);
        Assert.Equal((4, "只能包紮旁邊的人。"), (pile.Count, g.Log[^1]));
        g.BandageAt(pile, 39, 12);
        Assert.Equal((4, "那裡沒有人。"), (pile.Count, g.Log[^1]));
        wolf.ApplyEffect(new ParalyzedEffect { Duration = 50 });
        g.BandageAt(pile, 40, 13);
        Assert.Equal(3, pile.Count);
        Assert.True(wolf.GetEffect<BleedingEffect>()!.Bandaged);
    }

    [Theory]
    [InlineData("Meds 1", 45.0 / 81, 3)]
    [InlineData("Meds 2", 35.0 / 66, 3)]
    [InlineData("Meds 3", 25.0 / 56, 3)]
    [InlineData("Meds 4", 100.0 / 411, 4)]
    public void 掉落的繃帶照各階的比例(string table, double share, int most)
    {
        var rng = new Random(4);
        const int n = 8000;
        var rolls = Enumerable.Range(0, n).SelectMany(_ => Populations.Roll(table, rng)).Where(p => p.Blueprint == "Bandage").ToList();
        Assert.InRange(rolls.Count / (double)n, share - 0.02, share + 0.02);
        Assert.Equal((1, most), (rolls.Min(p => p.Count), rolls.Max(p => p.Count)));
    }

    [Fact]
    public void 商人兩成機率有九到十一條()
    {
        var rng = new Random(4);
        const int n = 3000;
        var stock = Enumerable.Range(0, n).Select(_ => Populations.Roll("Wares 1", rng).Where(p => p.Blueprint == "Bandage" && p.Count >= 9).Sum(p => p.Count)).Where(c => c > 0).ToList();
        Assert.InRange(stock.Count / (double)n, 0.17, 0.23);
        Assert.All(stock, c => Assert.InRange(c, 9, 11));
    }

    [Fact]
    public void 舊存檔_老虎的撲倒略過_狼補上流血()
    {
        var g = ConditionTests.Field();
        ConditionTests.Put(g, "Tiger", 6, 0);
        ConditionTests.Put(g, "Wolf", 9, 0);
        var path = Path.Combine(Path.GetTempPath(), $"fe-bleed-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = JsonNode.Parse(File.ReadAllText(path))!;
            root["FormatVersion"] = 35;
            foreach (var o in root["Zones"]!.AsArray().SelectMany(z => z!["Objects"]!.AsArray()))
            {
                var parts = o!["Parts"]!.AsArray();
                if ((string?)o["Blueprint"] == "Tiger") parts.Add(new JsonObject { ["Type"] = "ProneOnHit", ["Chance"] = "20", ["SaveTarget"] = "10" });
                if (parts.FirstOrDefault(p => (string?)p!["Type"] == nameof(BleedingOnHit)) is { } later) parts.Remove(later);
            }
            File.WriteAllText(path, root.ToJsonString());
            var back = SaveGame.Load(path)!.Zone;
            Assert.Contains(back.Creatures, o => o.Blueprint == "Tiger");
            Assert.Equal(35, back.Creatures.Single(o => o.Blueprint == "Wolf").GetPart<BleedingOnHit>()!.Chance);
        }
        finally { File.Delete(path); }
    }
}
