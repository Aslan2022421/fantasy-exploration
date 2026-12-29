using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 種族的資料、種族在世界上的分布、國家與各國的種族比例（Races、Nations）
public class RaceTests
{
    public RaceTests() => TestData.Load();

    private static Nations World(int seed) => new ZoneManager(seed).Nations;

    private static IEnumerable<(int x, int y)> Cells() =>
        from x in Enumerable.Range(0, ZoneManager.MapWidth) from y in Enumerable.Range(0, ZoneManager.MapHeight) select (x, y);

    [Theory]
    [InlineData("Human", "U", 5)]
    [InlineData("Dwarf", "d", 2)]
    [InlineData("Elf", "e", 2)]
    [InlineData("Halfling", "u", 1)]
    [InlineData("Orc", "o", 2)]
    [InlineData("Gnome", "g", 1)]
    [InlineData("Dragonborn", "s", 1)]
    public void 七族都有載入(string id, string glyph, int branches) => Assert.Equal((glyph, branches), (Races.Get(id).Glyph, Races.Get(id).Branches.Count));

    [Fact]
    public void 十二個國家_每一格都有國家與種族_國土與比例對得上()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var zm = new ZoneManager(seed);
            var n = zm.Nations;
            Assert.Equal(Nations.Count, n.All.Count);
            var land = Cells().Where(p => !TerrainFeatures.IsOpenWater(zm.TerrainAt(p.x * ZoneManager.ZonesPerCell, p.y * ZoneManager.ZonesPerCell))).ToList();
            foreach (var nation in n.All)
            {
                var mine = land.Where(p => n.At(p.x, p.y) == nation).ToList();
                Assert.Equal((mine.Count, mine.Count), (nation.Size, nation.Land.Values.Sum()));
                Assert.Same(nation, n.At(nation.Capital.x, nation.Capital.y));
                foreach (var (race, cells) in nation.Land) Assert.Equal(mine.Count(p => n.RaceAt(p.x, p.y).Id == race), cells);
            }
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 地精與龍裔有些世界有有些沒有_人類每個世界都有()
    {
        var worlds = Enumerable.Range(1, 60).Select(s => World(s).All.SelectMany(a => a.Land.Keys).ToHashSet()).ToList();
        foreach (var race in new[] { "Gnome", "Dragonborn" }) Assert.InRange(worlds.Count(w => w.Contains(race)), 30, 59);
        Assert.All(worlds, w => Assert.Contains("Human", w));
    }

    [Fact]
    public void 國土連成一片_湖除外()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var n = World(seed);
            foreach (var nation in n.All)
            {
                var all = Cells().Where(p => n.At(p.x, p.y) == nation).ToHashSet();
                var seen = new HashSet<(int x, int y)> { nation.Capital };
                var queue = new Queue<(int x, int y)>(seen);
                while (queue.TryDequeue(out var at))
                    foreach (var p in new[] { (at.x + 1, at.y), (at.x - 1, at.y), (at.x, at.y + 1), (at.x, at.y - 1) })
                        if (all.Contains(p) && seen.Add(p)) queue.Enqueue(p);
                Assert.Equal(all.Count, seen.Count);
            }
        }
    }

    [Fact]
    public void 同一個種子每次一樣()
    {
        string Text(Nations n) => string.Join(";", n.All.Select(a => $"{a.Capital} {a.Size} {string.Join(",", a.Land)}"));
        Assert.Equal(Text(World(7)), Text(World(7)));
        Assert.NotEqual(Text(World(7)), Text(World(8)));
    }

    [Fact]
    public void 父母照國家的比例抽_少數是混血()
    {
        var nation = new Nation(0, (0, 0), 100, new Dictionary<string, int> { ["Human"] = 70, ["Dwarf"] = 30 });
        var rng = new Random(1);
        var picked = Enumerable.Range(0, 20000).Select(_ => nation.PickParents(rng)).ToList();
        Assert.InRange(picked.Count(p => p.Item1.Id == "Human") / 20000.0, 0.68, 0.72);
        Assert.InRange(picked.Count(p => p.Item2.Id == "Human") / 20000.0, 0.68, 0.72);
        // 另外抽的 30% 裡，兩邊不同族的機率是 2 × 0.7 × 0.3
        Assert.InRange(picked.Count(p => p.Item1.Id != p.Item2.Id) / 20000.0, 0.11, 0.142);
    }

    [Fact]
    public void 只有一族的國家沒有混血()
    {
        var nation = new Nation(0, (0, 0), 10, new Dictionary<string, int> { ["Elf"] = 10 });
        var rng = new Random(1);
        Assert.All(Enumerable.Range(0, 500), _ => Assert.Equal(("Elf", "Elf"), nation.PickParents(rng) is var (a, b) ? (a.Id, b.Id) : default));
    }
}
