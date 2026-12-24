using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// T2 裝備組（D7-9）：存成一組、換上（缺什麼寫出來、不花時間）、覆蓋、刪除、存檔
public class LoadoutTests
{
    public LoadoutTests() => TestData.Load();

    private static GameState Quiet(int seed)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(o);
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static BodySlot Slot(string id) => Body.Slots.Single(s => s.Id == id);

    [Fact]
    public void 存成一組照號碼命名_換上從背包找同一種_不花時間()
    {
        var g = Quiet(2);
        // 開局：銅長劍、皮甲；存成第 1 組
        var first = g.SaveLoadout();
        Assert.Equal("第 1 組", first.Name);
        Assert.Equal("CopperLongSword", first.Slots["RightHand"]);
        Assert.Equal("LeatherArmor", first.Slots["Body"]);
        // 換上青銅戰斧與皮帽，再存第 2 組
        g.PickUp(PutAndGet(g, "BronzeBattleAxe"));
        g.PickUp(PutAndGet(g, "LeatherCap"));
        Assert.True(g.Equip(g.Bag.Objects.Single(o => o.Blueprint == "BronzeBattleAxe"), Slot("RightHand")));
        Assert.True(g.Equip(g.Bag.Objects.Single(o => o.Blueprint == "LeatherCap"), Slot("Head")));
        var second = g.SaveLoadout();
        Assert.Equal("第 2 組", second.Name);
        var segments = g.Actions.Segments;
        // 換回第 1 組：銅長劍與皮甲都在背包，頭部沒記所以維持皮帽
        g.EquipLoadout(first);
        Assert.Equal(segments, g.Actions.Segments);
        Assert.Equal("CopperLongSword", g.Body.In("RightHand")?.Blueprint);
        Assert.Equal("LeatherArmor", g.Body.In("Body")?.Blueprint);
        Assert.Equal("LeatherCap", g.Body.In("Head")?.Blueprint);
        Assert.Contains(g.Bag.Objects, o => o.Blueprint == "BronzeBattleAxe");
        // 換回第 2 組
        g.EquipLoadout(second);
        Assert.Equal("BronzeBattleAxe", g.Body.In("RightHand")?.Blueprint);
        Assert.Equal("LeatherCap", g.Body.In("Head")?.Blueprint);
    }

    private static GameObject PutAndGet(GameState g, string blueprint)
    {
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, g.Player.X, g.Player.Y);
        return o;
    }

    [Fact]
    public void 找不到的部位維持原樣並寫出缺什麼()
    {
        var g = Quiet(3);
        var loadout = g.SaveLoadout();
        // 把身上的銅長劍丟掉，換上皮甲以外的身體裝備
        g.Drop(g.Body.In("RightHand")!);
        g.EquipLoadout(loadout);
        Assert.Null(g.Body.In("RightHand"));
        Assert.Equal("LeatherArmor", g.Body.In("Body")?.Blueprint);
        Assert.Contains(g.Log, l => l.Contains("銅長劍") && l.Contains("右手") && l.Contains("維持原樣"));
    }

    [Fact]
    public void 左右手對調的兩組換得過去()
    {
        var g = Quiet(5);
        g.Unequip(Slot("RightHand"));
        g.Bag.Add(GameObjectFactory.Create("CopperDagger"));
        void Wear(string blueprint, string slot) => Assert.True(g.Equip(g.Bag.Objects.First(o => o.Blueprint == blueprint), Slot(slot)));
        Wear("CopperLongSword", "RightHand");
        Wear("CopperDagger", "LeftHand");
        var first = g.SaveLoadout();
        g.Unequip(Slot("RightHand"));
        g.Unequip(Slot("LeftHand"));
        Wear("CopperDagger", "RightHand");
        Wear("CopperLongSword", "LeftHand");
        g.EquipLoadout(first);
        Assert.Equal("CopperLongSword", g.Body.In("RightHand")?.Blueprint);
        Assert.Equal("CopperDagger", g.Body.In("LeftHand")?.Blueprint);
        Assert.DoesNotContain(g.Log, l => l.Contains("維持原樣"));
    }

    [Fact]
    public void 可以覆蓋與刪除_存檔跟著走()
    {
        var g = Quiet(4);
        var loadout = g.SaveLoadout();
        g.Unequip(Slot("RightHand"));
        g.OverwriteLoadout(loadout);
        Assert.False(loadout.Slots.ContainsKey("RightHand"));
        var path = Path.Combine(Path.GetTempPath(), $"fe-loadout-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var saved = Assert.Single(back.Loadouts);
            Assert.Equal("第 1 組", saved.Name);
            Assert.Equal("LeatherArmor", saved.Slots["Body"]);
            Assert.False(saved.Slots.ContainsKey("RightHand"));
            back.DeleteLoadout(saved);
            Assert.Empty(back.Loadouts);
        }
        finally { File.Delete(path); }
    }
}
