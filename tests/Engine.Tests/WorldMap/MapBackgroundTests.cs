using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// R9 地圖底色：地表時刻表與中間平均過渡、地下深綠每層乘 0.88、最暗 0.2 倍
public class MapBackgroundTests
{
    [Theory]
    [InlineData(0, 8, 18, 38)]
    [InlineData(260, 10, 20, 43)]
    [InlineData(325, 46, 33, 48)]
    [InlineData(400, 23, 59, 61)]
    [InlineData(650, 20, 69, 66)]
    [InlineData(860, 28, 59, 51)]
    [InlineData(950, 56, 33, 28)]
    [InlineData(1010, 33, 23, 46)]
    [InlineData(1080, 10, 18, 41)]
    public void 地表照時刻表的色值(int turn, int r, int g, int b) =>
        Assert.Equal((r, g, b), MapBackground.At(turn, 0));

    [Fact]
    public void 兩個時刻中間平均過渡()
    {
        // 260 與 325 的正中間（292.5 取整 292）
        var a = MapBackground.At(260, 0);
        var b = MapBackground.At(325, 0);
        var mid = MapBackground.At(292, 0);
        Assert.InRange(mid.R, Math.Min(a.R, b.R), Math.Max(a.R, b.R));
        Assert.InRange(mid.G, Math.Min(a.G, b.G), Math.Max(a.G, b.G));
        Assert.InRange(mid.B, Math.Min(a.B, b.B), Math.Max(a.B, b.B));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void 地下深綠每層乘零點八八_最暗零點二倍()
    {
        Assert.Equal((13, 52, 51), MapBackground.At(650, 1));
        var fifteen = MapBackground.At(650, 15);
        Assert.Equal((3, 12, 12), fifteen);
        // 再深也不會比 0.2 倍暗
        Assert.Equal(fifteen, MapBackground.At(650, 40));
        // 不管地表是什麼時刻，地下都一樣
        Assert.Equal(MapBackground.At(0, 3), MapBackground.At(1000, 3));
    }

    [Fact]
    public void 選項預設打開() => Assert.True(new GameOptions().MapBackground);
}
