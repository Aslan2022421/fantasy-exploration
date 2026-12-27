using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 開局前填的空格：詞庫寫得對、同一個種子一樣、不打架、地方真的有才抽得到
public class WorldCardTests
{
    public WorldCardTests() => TestData.Load();

    private static readonly Lazy<List<ZoneManager>> Worlds = new(() => Enumerable.Range(1, 40).Select(s => new ZoneManager(s)).ToList());

    private static CardOption[] Parts(NationCard c) => new[] { c.Found, c.Danger, c.Life, c.Hope, c.But, c.Cause };

    [Fact]
    public void 詞庫的編號不重複_提到的編號與怪物都真的有()
    {
        var all = WorldCards.Options;
        Assert.Empty(all.GroupBy(o => o.Id).Where(g => g.Count() > 1).Select(g => g.Key));
        HashSet<string> Ids(string slot) => all.Where(o => o.Slot == slot).Select(o => o.Id).ToHashSet();
        Assert.All(all, o =>
        {
            Assert.Subset(all.Select(a => a.Id).ToHashSet(), o.Never.ToHashSet());
            Assert.Subset(Ids("hope"), o.Hopes.ToHashSet());
            Assert.Subset(Ids("but"), o.Buts.ToHashSet());
            Assert.All(o.Foes, f => Assert.True(GameObjectFactory.Has(f), f));
            Assert.InRange(o.Mood, -2, 2);
        });
    }

    [Fact]
    public void 同一個種子一樣_每個世界不一樣()
    {
        string Of(ZoneManager w) => string.Join("|", w.Cards!.Nations.Select(n => string.Join(",", Parts(n).Select(p => p.Id)) + n.Site)) + string.Join("|", w.Villages.Select(v => w.Cards!.Village(v.x, v.y)!.Place.Id));
        Assert.Equal(Of(Worlds.Value[0]), Of(new ZoneManager(1)));
        Assert.Equal(Worlds.Value.Count, Worlds.Value.Select(Of).Distinct().Count());
    }

    [Fact]
    public void 國家的不打架_地點在村莊附近()
    {
        foreach (var w in Worlds.Value)
            foreach (var c in w.Cards!.Nations)
            {
                Assert.All(Parts(c), a => Assert.DoesNotContain(Parts(c), b => a.Never.Contains(b.Id)));
                Assert.Contains(c.But.Id, c.Cause.Buts);
                Assert.Contains(c.Hope.Id, c.But.Hopes);
                if (c.But.Id == "war") Assert.NotNull(c.Neighbor);
                if (c.Neighbor != null) Assert.NotEqual(c.Nation, c.Neighbor);
                if (c.Village is { } v) Assert.Equal(c.Nation, w.NationAt(v.x, v.y));
                if (c.Site is not { } s) continue;
                Assert.InRange(Math.Max(Math.Abs(s.x - c.Village!.Value.x), Math.Abs(s.y - c.Village.Value.y)), 1, WorldCards.SiteZones);
                Assert.False(w.IsVillage(s.x, s.y));
            }
        var home = Worlds.Value.Select(w => w.Cards!.At(w.Villages[0].x, w.Villages[0].y)).ToList();
        Assert.All(home.Zip(Worlds.Value), p => Assert.Equal(p.Second.Villages[0], p.First.Village));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 村莊的條件真的有_每個選項都抽得到()
    {
        foreach (var w in Worlds.Value)
            foreach (var v in w.Villages.Select(v => w.Cards!.Village(v.x, v.y)!))
            {
                if (v.Place.Id == "market" || v.Where.Id == "inn") Assert.NotEqual(Roads.Sides.None, w.Roads.At(v.At.x, v.At.y));
                if (v.Where.Id == "caves") Assert.Contains(w.Lairs.All, l => Math.Max(Math.Abs(l.WX - v.At.x), Math.Abs(l.WY - v.At.y)) <= WorldCards.SiteZones);
            }
        Assert.Null(Worlds.Value[0].Cards!.Village(0, 0));
        var seen = Worlds.Value.SelectMany(w => w.Cards!.Nations.SelectMany(Parts).Concat(w.Villages.SelectMany(v => new[] { w.Cards!.Village(v.x, v.y)!.Where, w.Cards.Village(v.x, v.y)!.Place }))).ToHashSet();
        // eerie 要附近有死者的據點，據點照空格設置之後才有
        Assert.Empty(WorldCards.Options.Where(o => !seen.Contains(o) && o.Id != "eerie").Select(o => o.Id));
    }
}
