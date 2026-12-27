using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

public class AttributeTests
{
    public AttributeTests() => TestData.Load();

    [Fact]
    public void 舊檔三項屬性與護甲加成改名後能再存讀()
    {
        var g = new GameState(5);
        var stats = new[] { Stats.Constitution, Stats.Perception, Stats.Charisma };
        foreach (var stat in stats) g.Player.GetStat(stat)!.BaseValue += 2;
        var hat = GameObjectFactory.Create("BoneHelmet");
        hat.GetPart<Armor>()!.Constitution = 3;
        hat.GetPart<Armor>()!.Charisma = 4;
        Assert.True(g.Equip(g.Bag.Add(hat), Body.Slots.Single(s => s.Id == "Head")));
        var values = stats.Append(Stats.Hitpoints).Select(s => g.Player.Stat(s)).ToArray();
        var path = Path.Combine(Path.GetTempPath(), $"fe-attributes-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root["FormatVersion"] = 52;
            File.WriteAllText(path, root.ToJsonString().Replace("Constitution", "Toughness")
                .Replace("Perception", "Willpower").Replace("Charisma", "Ego"));
            for (int i = 0; i < 2; i++)
            {
                var back = SaveGame.Load(path)!;
                Assert.Equal(values, stats.Append(Stats.Hitpoints).Select(s => back.Player.Stat(s)));
                SaveGame.Save(back, path);
                Assert.DoesNotContain("Toughness", File.ReadAllText(path));
            }
        }
        finally { File.Delete(path); }
    }

    private static void Hit(GameObject o, int damage)
    {
        var e = TakeDamageEvent.FromPool();
        e.Attacker = o;
        e.Damage = damage;
        o.FireEvent(e);
        e.Return();
    }

    private static void Act(GameObject o, int times)
    {
        for (var i = 0; i < times; i++)
        {
            var e = BeginTakeActionEvent.FromPool();
            o.FireEvent(e);
            e.Return();
        }
    }

    [Theory]
    [InlineData(16, 0)]
    [InlineData(17, 0)]
    [InlineData(18, 1)]
    [InlineData(15, -1)]
    [InlineData(14, -1)]
    [InlineData(6, -5)]
    public void 屬性修正往下取整(int score, int modifier) =>
        Assert.Equal(modifier, new Statistic { BaseValue = score }.Modifier);

    [Fact]
    public void 防禦數值由屬性算出來()
    {
        var me = GameObjectFactory.Create("Adventurer");
        // 開局穿著皮甲，護甲值 2
        Assert.Equal((2, 6, 4), (me.ArmorValue, me.DodgeValue, me.MentalArmor));
        var wolf = GameObjectFactory.Create("Wolf");
        Assert.Equal((14, 14, 14), (wolf.Stat(Stats.Strength), wolf.Stat(Stats.Agility), wolf.Stat(Stats.Constitution)));
        Assert.Equal((5, -1), (wolf.DodgeValue, wolf.MentalArmor));
    }

    [Fact]
    public void 受傷後第十次行動才又開始累積_一般屬性五次行動回一點()
    {
        var me = GameObjectFactory.Create("Adventurer");
        var hp = me.GetStat(Stats.Hitpoints)!;
        Hit(me, 10);
        Act(me, 9);
        Assert.Equal(0, me.GetPart<NaturalHealing>()!.RegenCounter);
        Act(me, 5);
        Assert.Equal(6, hp.Value);
        Act(me, 1);
        Assert.Equal(7, hp.Value);
        Act(me, 5);
        Assert.Equal(8, hp.Value);
    }

    [Fact]
    public void 滿血時回復不會超過上限()
    {
        var me = GameObjectFactory.Create("Adventurer");
        Act(me, 50);
        Assert.Equal(16, me.Stat(Stats.Hitpoints));
        Assert.Equal(0, me.GetStat(Stats.Hitpoints)!.Penalty);
    }

    [Fact]
    public void 體質改變_生命上限跟著改變()
    {
        var me = GameObjectFactory.Create("Adventurer");
        var hp = me.GetStat(Stats.Hitpoints)!;
        Hit(me, 8);
        me.ChangeBase(Stats.Constitution, 4);
        Assert.Equal((20, 10), (hp.BaseValue, hp.Penalty));
        me.ChangeBase(Stats.Constitution, -4);
        Assert.Equal((16, 8), (hp.BaseValue, hp.Penalty));
    }

    [Fact]
    public void 時間往前跑時_冒險者與生物都會回復()
    {
        var z = new Zone();
        var me = GameObjectFactory.Create("Adventurer");
        var goblin = GameObjectFactory.Create("Goblin");
        z.Add(me, 1, 1);
        z.Add(goblin, 40, 10);
        Hit(me, 10);
        Hit(goblin, 2);
        var am = new ActionManager();
        for (var i = 0; i < 30; i++)
        {
            me.GetStat(Stats.Energy)!.BaseValue -= ActionManager.ActionCost;
            am.RunUntilReady(z, me, _ => ActionManager.ActionCost);
        }
        Assert.True(me.Stat(Stats.Hitpoints) > 6);
        Assert.True(goblin.Stat(Stats.Hitpoints) > 1);
    }
}
