using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T3 裝填（D7-12）：弓記住裝著哪一種箭、射那一種；用完或沒指定用背包第一種；卸下不花時間
public class ReloadTests
{
    public ReloadTests() => TestData.Load();

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || MissileCombat.Blocks(g.Zone, o.X, o.Y) || o.HasPart<Door>())).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static int Arrows(GameState g, string blueprint) => g.Bag.Objects.Where(o => o.Blueprint == blueprint).Sum(o => o.Count);

    [Fact]
    public void 指定裝著的箭_射的是那一種_花一個動作_名字跟著變()
    {
        var g = Field();
        var bow = g.MissileWeaponObject!;
        g.Bag.Add(GameObjectFactory.Create("BronzeArrow"));
        g.Bag.Objects.First(o => o.Blueprint == "BronzeArrow").GetPart<Stacker>()!.Count = 5;
        Assert.Equal("短弓［木箭］", g.DisplayName(bow));
        Assert.True(g.LoadAmmo(bow, "BronzeArrow"));
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
        Assert.Equal("短弓［青銅箭］", g.DisplayName(bow));
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Zone.Add(wolf, 14, 12);
        g.Fire(14, 12);
        Assert.Contains(g.Log, l => l.Contains("青銅箭"));
        Assert.Equal(4, Arrows(g, "BronzeArrow"));
        Assert.Equal(20, Arrows(g, "WoodenArrow"));
    }

    [Fact]
    public void 裝著的箭用完了就用背包裡第一種()
    {
        var g = Field();
        var bow = g.MissileWeaponObject!;
        g.Bag.Add(GameObjectFactory.Create("BronzeArrow"));
        Assert.True(g.LoadAmmo(bow, "BronzeArrow"));
        g.Bag.Objects.RemoveAll(o => o.Blueprint == "BronzeArrow");
        Assert.Equal("短弓［木箭］", g.DisplayName(bow));
        g.Fire(14, 12);
        Assert.Equal(19, Arrows(g, "WoodenArrow"));
    }

    [Fact]
    public void 卸下箭清掉指定不花時間_動作選單有裝上別種箭與卸下箭()
    {
        var g = Field();
        var bow = g.MissileWeaponObject!;
        g.Bag.Add(GameObjectFactory.Create("BronzeArrow"));
        Assert.Contains(g.ActionsFor(bow), a => a.Command == MissileWeapon.ReloadAmmo && a.Text == "裝上別種箭");
        Assert.DoesNotContain(g.ActionsFor(bow), a => a.Command == MissileWeapon.UnloadAmmo);
        Assert.True(g.LoadAmmo(bow, "BronzeArrow"));
        Assert.Contains(g.ActionsFor(bow), a => a.Command == MissileWeapon.UnloadAmmo && a.Text == "卸下箭");
        var segments = g.Actions.Segments;
        g.Perform(bow, MissileWeapon.UnloadAmmo);
        Assert.Equal("", bow.GetPart<MissileWeapon>()!.LoadedAmmo);
        Assert.Equal(segments, g.Actions.Segments);
        Assert.Equal(2, g.AmmoChoices(bow).Count);
    }

    [Fact]
    public void 裝著的箭跟著存檔_敵人不受影響()
    {
        var g = Field(6);
        var bow = g.MissileWeaponObject!;
        g.Bag.Add(GameObjectFactory.Create("BronzeArrow"));
        Assert.True(g.LoadAmmo(bow, "BronzeArrow"));
        var path = Path.Combine(Path.GetTempPath(), $"fe-reload-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal("BronzeArrow", back.MissileWeaponObject!.GetPart<MissileWeapon>()!.LoadedAmmo);
            Assert.Equal("短弓［青銅箭］", back.DisplayName(back.MissileWeaponObject!));
        }
        finally { File.Delete(path); }
    }
}
