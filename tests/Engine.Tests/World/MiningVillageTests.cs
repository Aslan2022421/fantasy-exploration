using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 靠採礦維生的聚落，郊外真的有主礦的礦岩（ZoneManager.PromisesMine）
public class MiningVillageTests
{
    public MiningVillageTests() => TestData.Load();

    [Fact]
    [Trait("Speed", "Slow")]
    public void 採礦村的郊外一定有村子產的那種礦岩()
    {
        var villages = 0;
        foreach (var seed in Enumerable.Range(1, 8))
        {
            var zm = new ZoneManager(seed);
            foreach (var v in zm.Villages.Where(v => VillageTrades.LivelihoodOf(zm, v.x, v.y) == "採礦"))
            {
                var outskirts = ZoneManager.OutskirtsOf(zm.SettlementAt(v.x, v.y)!);
                if (outskirts.Count == 0) continue;
                villages++;
                var ore = VillageTrades.ProductOf(zm, v.x, v.y, "採礦");
                var sure = Assert.Single(outskirts, p => zm.PromisesMine(p.x, p.y));
                // 試生成看到的，跟真的走進去一樣，而且不算去過
                var told = outskirts.Select(p => zm.HoldsOre(p.x, p.y, ore)).ToList();
                Assert.All(outskirts, p => Assert.False(zm.Zones.ContainsKey(ZoneManager.MakeId(p.x, p.y, Zone.SurfaceZ))));
                Assert.True(told[outskirts.IndexOf(sure)]);
                Assert.Equal(told, outskirts.Select(p => zm.GetZone(p.x, p.y, Zone.SurfaceZ).AllObjects().Any(o => o.GetPart<OreRock>()?.Ore == ore)));
            }
        }
        Assert.True(villages >= 5, $"採礦村 {villages}");
    }

    [Fact]
    public void 抽中的那一區放不下就換下一區_都放不下就沒有()
    {
        var order = new[] { (1, 1), (2, 1), (3, 1) };
        Assert.Equal((2, 1), ZoneManager.FirstFit(order, p => p != (1, 1)));
        Assert.Null(ZoneManager.FirstFit(order, _ => false));
    }
}
