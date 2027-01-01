using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 靠採礦維生的聚落，郊外真的有礦坑（ZoneManager.PromisesMine）
public class MiningVillageTests
{
    public MiningVillageTests() => TestData.Load();

    [Fact]
    [Trait("Speed", "Slow")]
    public void 採礦村的郊外一定有礦坑_挖得到村子產的那種礦()
    {
        var (villages, promised, missing) = (0, 0, new List<string>());
        foreach (var seed in Enumerable.Range(1, 8))
        {
            var zm = new ZoneManager(seed);
            foreach (var v in zm.Villages.Where(v => VillageTrades.LivelihoodOf(zm, v.x, v.y) == "採礦"))
            {
                var s = zm.SettlementAt(v.x, v.y)!;
                var outskirts = (from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3)
                    let p = (x: v.x + dx, y: v.y + dy) where !s.Zones.Contains(p) select p).ToList();
                if (outskirts.Count == 0) continue;
                villages++;
                var sure = outskirts.Where(p => zm.PromisesMine(p.x, p.y)).ToList();
                Assert.InRange(sure.Count, 0, 1);
                promised += sure.Count;
                // 試生成看到的，跟真的走進去一樣
                Assert.True(zm.HoldsMine(sure[0].x, sure[0].y));
                Assert.Contains(zm.GetZone(sure[0].x, sure[0].y, Zone.SurfaceZ).AllObjects(), o => o.HasPart<Mine>());
                Assert.Contains(outskirts, p => MineBuilder.Expected(zm, p.x, p.y));
                var ore = VillageTrades.ProductOf(zm, v.x, v.y, "採礦");
                // 說好的那幾區先看，找到就不用生成其他的
                if (!outskirts.Where(p => MineBuilder.Expected(zm, p.x, p.y)).Any(p => zm.GetZone(p.x, p.y, Zone.SurfaceZ).AllObjects()
                    .Any(o => o.GetPart<Mine>() is { } m && Mine.ParseWeights(m.Yields).ContainsKey(ore))))
                    missing.Add($"種子 {seed} {v} {zm.TerrainAt(v.x, v.y)}");
            }
        }
        Assert.True(villages >= 5 && promised > 0, $"採礦村 {villages}，保底 {promised}");
        Assert.True(missing.Count == 0, $"{missing.Count}/{villages}：{string.Join("、", missing)}");
    }

    [Fact]
    public void 抽中的那一區放不下就換下一區_都放不下就沒有()
    {
        var order = new[] { (1, 1), (2, 1), (3, 1) };
        Assert.Equal((2, 1), ZoneManager.FirstFit(order, p => p != (1, 1)));
        Assert.Null(ZoneManager.FirstFit(order, _ => false));
    }
}
