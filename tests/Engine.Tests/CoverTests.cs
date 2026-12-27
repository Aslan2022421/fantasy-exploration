using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S10 掩護（D6-2）：MissileCover 百分比零件；箭與投擲物每進一格對那格每樣東西擲一次，擋到打在它身上；瞄準命中率算進去
public class CoverTests
{
    public CoverTests() => TestData.Load();

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed, openField: true);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && !o.HasTag("Floor")).ToList())
            g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 10, 12);
        TestData.Look(g);
        for (var x = 0; x < Zone.Width; x++)
            for (var y = 0; y < Zone.Height; y++)
                g.Zone.Seen[x, y] = true;
        g.Actions.VaryEnergy = false;
        return g;
    }

    private static GameObject Put(GameState g, string blueprint, int x, int y)
    {
        var o = GameObjectFactory.Create(blueprint);
        // 身上隨機帶的東西拿掉，不然剛好是弓或匕首時會射、會丟
        if (o.IsCreature) o.GetPart<Inventory>()?.Objects.Clear();
        g.Zone.Add(o, x, y);
        return o;
    }

    private static GameObject CoverAt(GameState g, int x, int y, int percent)
    {
        var o = Put(g, "Chest", x, y);
        o.AddPart(new MissileCover { Percent = percent });
        return o;
    }

    // R13：桌子有 10% 掩護
    [Fact]
    public void 桌子有百分之十掩護() =>
        Assert.Equal(10, GameObjectFactory.Create("Table").GetPart<MissileCover>()!.Percent);

    [Fact]
    public void 掩護機率_沒擋到的機率相乘()
    {
        var g = Field();
        Assert.Equal(1.0, MissileCombat.CoverSurvive(g.Zone, 12, 12));
        CoverAt(g, 12, 12, 100);
        Assert.Equal(0.0, MissileCombat.CoverSurvive(g.Zone, 12, 12));
        var g2 = Field();
        CoverAt(g2, 12, 12, 50);
        Assert.Equal(0.5, MissileCombat.CoverSurvive(g2.Zone, 12, 12), 6);
        CoverAt(g2, 12, 12, 50);
        Assert.Equal(0.25, MissileCombat.CoverSurvive(g2.Zone, 12, 12), 6);
        var g3 = Field();
        CoverAt(g3, 12, 12, 0);
        Assert.Equal(1.0, MissileCombat.CoverSurvive(g3.Zone, 12, 12), 6);
    }

    [Fact]
    public void 箭被掩護擋下_打在掩護的東西上_後面的目標沒事()
    {
        var g = Field();
        var chest = CoverAt(g, 12, 12, 100);
        var wolf = Put(g, "Wolf", 14, 12);
        wolf.RemovePart(wolf.GetPart<Brain>()!);
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        wolf.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g.Fire(14, 12);
        Assert.Equal(0, wolf.GetStat(Stats.Hitpoints)!.Penalty);
        Assert.True(chest.Zone == null || chest.GetStat(Stats.Hitpoints)!.Penalty > 0);
        Assert.Contains(g.Log, l => l.Contains(chest.Name) && (l.Contains("擋路") || l.Contains("沒有穿透") || l.Contains("穿透")));
    }

    [Fact]
    public void 瞄準命中率把掩護算進去()
    {
        var g = Field();
        var wolf = Put(g, "Wolf", 14, 12);
        wolf.RemovePart(wolf.GetPart<Brain>()!);
        var plain = g.Aim(14, 12).Percent;
        Assert.True(plain > 0);
        var chest = CoverAt(g, 12, 12, 100);
        Assert.Equal(0, g.Aim(14, 12).Percent);
        chest.GetPart<MissileCover>()!.Percent = 50;
        var half = g.Aim(14, 12).Percent;
        Assert.InRange(half, plain / 2 - 1, plain / 2 + 1);
    }

    [Fact]
    public void 投擲也被掩護擋下_打在掩護的東西上_後面目標沒事()
    {
        var g = Field();
        g.Player.GetStat(Stats.Agility)!.BaseValue = 2_000_016;
        g.Player.GetStat(Stats.Strength)!.BaseValue = 26;
        var wolf = Put(g, "Wolf", 14, 12);
        wolf.RemovePart(wolf.GetPart<Brain>()!);
        wolf.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        wolf.GetStat(Stats.Hitpoints)!.Penalty = 0;
        var dagger = GameObjectFactory.Create("CopperDagger");
        g.Bag.Add(dagger);
        Assert.True(g.Equip(g.Bag.Objects.First(o => o.Blueprint == "CopperDagger"), Body.Slots.Single(s => s.Id == Body.ThrownSlot)));
        Assert.True(g.AimThrow(14, 12).Percent > 0);
        var chest = CoverAt(g, 12, 12, 100);
        Assert.Equal(0, g.AimThrow(14, 12).Percent);
        g.Throw(14, 12);
        Assert.Equal(0, wolf.GetStat(Stats.Hitpoints)!.Penalty);
        Assert.True(chest.Zone == null || chest.GetStat(Stats.Hitpoints)!.Penalty > 0);
        // 傷害只算一次
        Assert.Single(g.Log, l => l.Contains("銅匕首") && l.Contains("箱子"));
        // 投擲物停在掩護那一格
        Assert.Contains(g.Zone.ObjectsAt(12, 12), o => o.Blueprint == "CopperDagger");
    }

    [Fact]
    public void 敵人射箭也被掩護擋下()
    {
        var g = Field();
        var goblin = Put(g, "Goblin", 14, 12);
        var bag = goblin.GetPart<Inventory>()!.Objects;
        bag.Clear();
        bag.Add(GameObjectFactory.Create("ShortBow"));
        bag.Add(TestData.Arrows(20));
        var chest = CoverAt(g, 12, 12, 100);
        g.Player.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        g.Player.GetStat(Stats.Hitpoints)!.Penalty = 0;
        g.Wait();
        Assert.Equal(19, bag.Where(o => o.HasPart<Ammo>()).Sum(o => o.Count));
        Assert.Equal(0, g.Player.GetStat(Stats.Hitpoints)!.Penalty);
        Assert.True(chest.Zone == null || chest.GetStat(Stats.Hitpoints)!.Penalty > 0);
    }

    [Fact]
    public void 掩護零件跟著存檔()
    {
        var g = Field();
        var chest = CoverAt(g, 12, 12, 35);
        var path = Path.Combine(Path.GetTempPath(), $"fe-cover-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            var b = back.Zone.ObjectsAt(12, 12).Single(o => o.Blueprint == "Chest");
            Assert.Equal(35, b.GetPart<MissileCover>()?.Percent);
        }
        finally { File.Delete(path); }
    }
}
