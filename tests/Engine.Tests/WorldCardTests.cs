using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 世界簡介卡：詞庫寫得對、同一個種子同一張、選項不打架、每個選項都有機會
public class WorldCardTests
{
    public WorldCardTests() => TestData.Load();

    private static readonly Lazy<List<WorldCard>> Many = new(() => Enumerable.Range(1, 3000).Select(WorldCard.Fill).ToList());

    private static CardOption[] Parts(WorldCard c) => new[] { c.Where, c.Place, c.Found, c.Danger, c.Life, c.Hope, c.But, c.Cause };

    [Fact]
    public void 詞庫的編號不重複_提到的編號與怪物都真的有()
    {
        var named = WorldCard.Options.Where(o => o.Slot != "hook").ToList();
        Assert.Empty(named.GroupBy(o => o.Id).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.DoesNotContain("", named.Select(o => o.Id));
        var ids = named.Select(o => o.Id).ToHashSet();
        var hopes = named.Where(o => o.Slot == "hope").Select(o => o.Id).ToHashSet();
        var buts = named.Where(o => o.Slot == "but").Select(o => o.Id).ToHashSet();
        Assert.All(WorldCard.Options, o =>
        {
            Assert.Subset(ids, o.Never.ToHashSet());
            Assert.Subset(hopes, o.Hopes.ToHashSet());
            Assert.Subset(buts, o.Buts.ToHashSet());
            Assert.All(o.Foes, f => Assert.True(GameObjectFactory.Has(f), f));
            Assert.InRange(o.Mood, -2, 2);
        });
        Assert.All(buts, b => Assert.True(WorldCard.Options.Count(o => o.Slot == "hook" && o.Buts.Contains(b)) >= 2, b));
    }

    [Fact]
    public void 同一個種子同一張_不同種子不一樣()
    {
        Assert.Equal(WorldCard.Fill(7).Text, WorldCard.Fill(7).Text);
        Assert.True(Many.Value.Select(c => c.Text).Distinct().Count() > 2950);
    }

    [Fact]
    public void 選項不打架_沒有沒換掉的代號_每個選項都出現過()
    {
        foreach (var c in Many.Value)
        {
            var parts = Parts(c);
            Assert.All(parts, a => Assert.DoesNotContain(parts, b => a.Never.Contains(b.Id)));
            var scene = parts.Take(5).ToList();
            Assert.InRange(scene.Max(p => p.Mood) - scene.Min(p => p.Mood), 0, 2);
            Assert.Contains(c.But.Id, c.Cause.Buts);
            Assert.Contains(c.Hope.Id, c.But.Hopes);
            Assert.NotEqual(c.From, c.To);
            Assert.DoesNotContain("{", c.Text + c.Truth);
            Assert.DoesNotContain("。。", c.Text + c.Truth);
        }
        var seen = Many.Value.SelectMany(Parts).ToHashSet();
        Assert.Empty(WorldCard.Options.Where(o => o.Slot != "hook" && !seen.Contains(o)).Select(o => o.Id));
    }
}
