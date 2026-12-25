using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 生鏽（D7-4，照 Qud 的 Rusted、RustOnHit、ModLacquered）與修好
public class RustTests
{
    public RustTests() => TestData.Load();

    private static BodySlot Slot(string id) => Body.Slots.Single(s => s.Id == id);
    private static GameObject Give(GameState g, string blueprint, int count = 1)
    {
        var o = GameObjectFactory.Create(blueprint);
        o.GetPart<Stacker>()!.Count = count;
        return g.Bag.Add(o);
    }

    [Fact]
    public void 穿著的金屬生鏽就卸下_不能再裝備_價值剩百分之一()
    {
        var g = new GameState(5);
        var helmet = Give(g, "IronHelmet");
        g.Equip(helmet, Slot("Head"));
        var armor = g.Player.ArmorValue;
        Assert.True(g.Rust(helmet));
        Assert.Null(g.Body.In("Head"));
        Assert.Contains(helmet, g.Bag.Objects);
        Assert.Equal(("鐵盔（生鏽）", 0.25, armor - 2), (helmet.Name, Math.Round(helmet.ValueEach, 6), g.Player.ArmorValue));
        Assert.Contains("鐵盔生鏽了，你把它卸下放回背包。", g.Log);
        Assert.False(g.Equip(helmet, Slot("Head")));
        Assert.Contains(g.Log, l => l.Contains("生鏽了，不能裝備"));
    }

    [Fact]
    public void 再鏽一次變成灰_一疊只鏽一個()
    {
        var g = new GameState(5);
        var daggers = Give(g, "IronDagger", 3);
        Assert.True(g.Rust(daggers));
        Assert.Equal(2, daggers.Count);
        var rusty = Assert.Single(g.Bag.Objects, o => o.IsRusted);
        Assert.Equal(1, rusty.Count);
        Assert.True(g.Rust(rusty));
        Assert.DoesNotContain(g.Bag.Objects, o => o.IsRusted);
        Assert.Contains(g.Log, l => l.Contains("鐵匕首鏽成了灰"));
        Assert.Equal(2, daggers.Count);
    }

    [Theory]
    [InlineData("LeatherCap")]
    [InlineData("Club")]
    [InlineData("AdamantHelmet")]
    [InlineData("AdamantLongSword")]
    [InlineData("AdamantShield")]
    [InlineData("Goblin")]
    public void 不是金屬的不會生鏽(string blueprint) => Assert.False(new GameState(5).Rust(GameObjectFactory.Create(blueprint)));

    [Fact]
    public void 上漆的不會生鏽_軟的布上不了漆()
    {
        var g = new GameState(5);
        var sword = Give(g, "SteelLongSword");
        Assert.True(ItemMods.Add(sword, ItemMods.Lacquered, 4));
        Assert.Equal("上漆的鋼長劍", sword.Name);
        Assert.False(g.Rust(sword));
        Assert.False(ItemMods.All.Single(m => m.Id == ItemMods.Lacquered).Fits(GameObjectFactory.Create("ClothTunic")));
    }

    [Fact]
    public void 修好同時解除壞掉與生鏽_跟好的併回一疊()
    {
        var g = new GameState(5);
        Give(g, "IronDagger");
        var bad = GameObjectFactory.Create("IronDagger");
        bad.ApplyEffect(new BrokenEffect { Duration = Effect.Indefinite });
        g.Bag.Add(bad);
        g.Rust(bad);
        Assert.Equal("鐵匕首（壞了）（生鏽）", bad.Name);
        Assert.True(bad.IsBusted && bad.Repair());
        Assert.Equal(2, Assert.Single(g.Bag.Objects, o => o.Blueprint == "IronDagger").Count);
        Assert.False(GameObjectFactory.Create("IronDagger").Repair());
    }

    [Fact]
    public void 打中就生鏽_只挑得到身上的東西()
    {
        var g = new GameState(5);
        var foe = GameObjectFactory.Create("Goblin");
        foe.AddPart(new RustOnHit { Chance = 100, Amount = "200" });
        foe.FireEvent(new AttackHitEvent { Attacker = foe, Target = g.Player, Rng = new Random(1) });
        // 銅長劍一定先鏽、再變成灰；皮甲沒事
        Assert.Null(g.Body.In("RightHand"));
        Assert.DoesNotContain(g.Bag.Objects, o => o.Blueprint == "CopperLongSword");
        Assert.NotNull(g.Body.In("Body"));
    }

    // 有自己一份標籤的東西，舊存檔裡沒有 Metal；補上才能跟新的併成一疊
    [Fact]
    public void 舊存檔的金屬東西補上標籤_跟新的併得成一疊()
    {
        var g = new GameState(5);
        var dagger = Give(g, "IronDagger");
        dagger.Tags["Important"] = "1";
        dagger.Tags.Remove("Metal");
        var path = Path.Combine(Path.GetTempPath(), $"fe-rust-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var more = GameObjectFactory.Create("IronDagger");
            more.Tags["Important"] = "1";
            Assert.Equal(2, back.Bag.Add(more).Count);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 存檔讀檔後還是生鏽的()
    {
        var g = new GameState(5);
        g.Rust(Give(g, "IronHelmet"));
        var path = Path.Combine(Path.GetTempPath(), $"fe-rust-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.True(Assert.Single(back.Bag.Objects, o => o.Blueprint == "IronHelmet").IsRusted);
        }
        finally { File.Delete(path); }
    }
}
