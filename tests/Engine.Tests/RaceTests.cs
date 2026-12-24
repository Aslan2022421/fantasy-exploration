using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 村民種族的資料與挑選規則；抽籤一律用固定種子的 Random，比例只驗寬鬆範圍
public class RaceTests
{
    private const int Draws = 20000;

    public RaceTests() => TestData.Load();

    // 同一種地形抽很多次，數各族幾次
    private static Dictionary<string, int> Count(string terrain)
    {
        var rng = new Random(1);
        var counts = Races.All.ToDictionary(r => r.Id, _ => 0);
        for (var i = 0; i < Draws; i++) counts[Races.Pick(terrain, rng)!.Id]++;
        return counts;
    }

    [Theory]
    [InlineData("Human", "U")]
    [InlineData("Dwarf", "d")]
    [InlineData("Elf", "e")]
    [InlineData("Halfling", "u")]
    public void 四族都有載入且字正確(string id, string glyph) => Assert.Equal(glyph, Races.Get(id).Glyph);

    [Fact]
    public void 山地一定是矮人() => Assert.Equal(Draws, Count("WorldMountains")["Dwarf"]);

    [Fact]
    public void 草原只有人類與矮人且約三比一()
    {
        var c = Count("WorldGrassland");
        Assert.Equal(Draws, c["Human"] + c["Dwarf"]);
        Assert.InRange((double)c["Human"] / Draws, 0.72, 0.78);
    }

    [Fact]
    public void 雨林三族約二比一比三()
    {
        var c = Count("WorldJungle");
        Assert.InRange((double)c["Human"] / Draws, 0.30, 0.37);
        Assert.InRange((double)c["Dwarf"] / Draws, 0.14, 0.20);
        Assert.InRange((double)c["Elf"] / Draws, 0.46, 0.54);
        Assert.Equal(0, c["Halfling"]);
    }

    [Theory]
    [InlineData("WorldHills")]
    [InlineData("WorldBananaGrove")]
    [InlineData("WorldFungalForest")]
    [InlineData("WorldCrystalLand")]
    [InlineData("WorldCraters")]
    [InlineData("WorldRuins")]
    [InlineData("WorldAncientCity")]
    [InlineData("WorldCoralReef")]
    public void 查不到哪一族住的地形沒有種族(string terrain) => Assert.Null(Races.Pick(terrain, new Random(1)));

    [Fact]
    public void 半身人不會是村莊的主要種族()
    {
        var terrains = Races.All.SelectMany(r => r.Homes.Keys).Distinct();
        foreach (var terrain in terrains) Assert.Equal(0, Count(terrain)["Halfling"]);
    }

    [Fact]
    public void 村民約百分之五是別族且抽得到半身人()
    {
        var main = Races.Get(Races.Human);
        var rng = new Random(1);
        var others = Enumerable.Range(0, Draws).Select(_ => Races.PickVillager(main, rng)).Where(r => r.Id != main.Id).ToList();
        Assert.InRange((double)others.Count / Draws, 0.04, 0.06);
        Assert.Contains(others, r => r.Id == "Halfling");
    }

    [Fact]
    public void 同一個世界種子的村莊種族相同()
    {
        var a = new ZoneManager(7);
        var b = new ZoneManager(7);
        Assert.NotEmpty(a.Villages);
        foreach (var (x, y) in a.Villages)
            Assert.Equal(Races.OfVillage(a, x, y)?.Id, Races.OfVillage(b, x, y)?.Id);
    }

    [Fact]
    public void 資料檔列的地形都是藍圖()
    {
        foreach (var race in Races.All)
            foreach (var terrain in race.Homes.Keys)
                Assert.True(GameObjectFactory.Has(terrain), $"{race.Id} 的地形 {terrain} 沒有藍圖");
    }
}
