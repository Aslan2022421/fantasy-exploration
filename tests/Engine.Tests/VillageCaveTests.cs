using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// F1 村莊的洞口移到村外：村莊底下沒有樓梯，相鄰 8 區裡固定一區有洞口；
// 舊存檔去過的村莊維持原樣
public class VillageCaveTests
{
    public VillageCaveTests() => TestData.Load();

    [Fact]
    [Trait("Speed", "Slow")]
    public void 沒有村莊有往下的樓梯_每個村莊的洞口在村外而且走得到()
    {
        for (var seed = 0; seed < 8; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var (vx, vy) in zm.Villages)
            {
                Assert.False(zm.HasStairsDown(vx, vy, Zone.SurfaceZ), $"種子 {seed} 村莊 {vx}.{vy} 底下有樓梯");
                Assert.DoesNotContain(zm.GetZone(vx, vy, Zone.SurfaceZ).AllObjects(), o => o.HasPart<StairsDown>());
                var cave = zm.VillageCave(vx, vy);
                // R21：9 區的大聚落沒有郊外，也就沒有洞口（村長改給打倒怪物的任務）
                if (zm.SettlementAt(vx, vy) is { Zones.Count: 9 }) { Assert.Null(cave); continue; }
                Assert.NotNull(cave);
                var (cx, cy) = cave!.Value;
                Assert.True(ZoneManager.Exists(cx, cy, Zone.SurfaceZ));
                Assert.False(zm.IsVillage(cx, cy));
                Assert.Null(zm.Lairs.At(cx, cy));
                Assert.Null(zm.Ruins.At(cx, cy));
                Assert.True(Math.Max(Math.Abs(cx - vx), Math.Abs(cy - vy)) <= 2, $"種子 {seed} 洞口 {cx}.{cy} 離村莊太遠");
                var zone = zm.GetZone(cx, cy, Zone.SurfaceZ);
                var stairs = Assert.Single(zone.AllObjects(), o => o.HasPart<StairsDown>());
                var reach = ZoneBuilder.Reachable(zone, stairs.X, stairs.Y);
                var edge = Enumerable.Range(0, Zone.Width).Any(x => reach[x, 0] || reach[x, Zone.Height - 1])
                    || Enumerable.Range(0, Zone.Height).Any(y => reach[0, y] || reach[Zone.Width - 1, y]);
                Assert.True(edge, $"種子 {seed} 村莊 {vx}.{vy} 的洞口走不到邊緣");
            }
        }
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 同一個種子洞口每次都一樣()
    {
        for (var seed = 0; seed < 5; seed++)
        {
            var a = new ZoneManager(seed);
            var b = new ZoneManager(seed);
            Assert.All(a.Villages, v => Assert.Equal(a.VillageCave(v.x, v.y), b.VillageCave(v.x, v.y)));
        }
    }
}
