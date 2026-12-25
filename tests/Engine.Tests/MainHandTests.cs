using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 設主手（D12-13，照 Qud 的 SetAsPreferredDefault）與物品欄搜尋
public class MainHandTests
{
    public MainHandTests() => TestData.Load();

    private static GameState Armed()
    {
        var g = new GameState(5);
        foreach (var o in g.Zone.Creatures.Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
        g.Body.Equipped.Clear();
        g.Body.Equipped["RightHand"] = GameObjectFactory.Create("CopperLongSword");
        g.Body.Equipped["LeftHand"] = GameObjectFactory.Create("Club");
        return g;
    }

    [Fact]
    public void 預設右手_設了左手就是左手_那隻手空著換另一隻()
    {
        var g = Armed();
        Assert.Equal("RightHand", g.Body.MainSlot);
        Assert.True(g.SetMainHand("LeftHand"));
        Assert.Equal("LeftHand", g.Body.MainSlot);
        g.Body.Equipped.Remove("LeftHand");
        Assert.Equal("RightHand", g.Body.MainSlot);
    }

    [Fact]
    public void 主手每次都打()
    {
        var g = Armed();
        g.SetMainHand("LeftHand");
        for (var i = 0; i < 20; i++)
        {
            var wolf = GameObjectFactory.Create("Wolf");
            wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
            g.Zone.Add(wolf, g.Player.X, g.Player.Y);
            g.Log.Clear();
            typeof(GameState).GetMethod("Swing", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(g, [g.Player, wolf]);
            Assert.StartsWith("你用棍棒", g.Log[0]);
            g.Zone.Remove(wolf);
        }
    }

    [Fact]
    public void 不是手不行_附近有敵人不行_存檔記得()
    {
        var g = Armed();
        Assert.False(g.SetMainHand("Head"));
        g.SetMainHand("LeftHand");
        var path = Path.Combine(Path.GetTempPath(), $"fe-hand-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            Assert.Equal("LeftHand", SaveGame.Load(path)!.Body.MainHand);
        }
        finally { File.Delete(path); }
        var at = Enumerable.Range(-1, 3).SelectMany(dx => Enumerable.Range(-1, 3).Select(dy => (x: g.Player.X + dx, y: g.Player.Y + dy))).First(p => p != (g.Player.X, g.Player.Y) && g.Zone.CanEnter(g.Player, p.x, p.y));
        g.Zone.Add(GameObjectFactory.Create("Wolf"), at.x, at.y);
        Assert.False(g.SetMainHand("RightHand"));
        Assert.Equal("LeftHand", g.Body.MainHand);
    }

    [Theory]
    [InlineData("鋼長劍", "長劍", true)]
    [InlineData("鋼長劍", " 劍 ", true)]
    [InlineData("鋼長劍", "", true)]
    [InlineData("Iron 劍", "iron", true)]
    [InlineData("鋼長劍", "斧", false)]
    public void 搜尋看名稱裡有沒有(string name, string search, bool found) => Assert.Equal(found, ItemSorting.Matches(name, search));
}
