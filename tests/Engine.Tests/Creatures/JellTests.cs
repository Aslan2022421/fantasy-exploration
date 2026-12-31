using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 兩種黏怪：數值、生鏽、濺一地、出現在哪裡
public class JellTests
{
    public JellTests() => TestData.Load();

    [Theory]
    [InlineData("BrownJell", "褐黏怪")]
    [InlineData("BlackJell", "黑黏怪")]
    public void 數值照Qud(string blueprint, string name)
    {
        var o = GameObjectFactory.Create(blueprint);
        Assert.Equal((name, 18, 25, 3), (o.Name, o.Stat(Stats.Level), o.Stat(Stats.Hitpoints), o.ArmorValue));
        var weapon = o.GetPart<MeleeWeapon>()!;
        Assert.Equal((2, 4, "Oozes"), (weapon.MinDamage, weapon.MaxDamage, o.GetPart<Brain>()!.Faction));
        Assert.NotEqual("", o.Description);
    }

    [Fact]
    public void 褐的打中百分之十五讓東西生鏽_精金不鏽()
    {
        var hits = 0;
        var rng = new Random(2);
        var g = PotionHelp.Field();
        var jell = GameObjectFactory.Create("BrownJell");
        for (var i = 0; i < 4000; i++)
        {
            g.Body.Equipped.Clear();
            g.Bag.Objects.Clear();
            PotionHelp.Give(g, "IronHelmet");
            jell.FireEvent(new AttackHitEvent { Attacker = jell, Target = g.Player, Rng = rng });
            if (g.Bag.Objects[0].IsRusted) hits++;
        }
        Assert.InRange(hits / 4000.0, 0.13, 0.17);
        g.Bag.Objects.Clear();
        PotionHelp.Give(g, "AdamantHelmet");
        for (var i = 0; i < 300; i++) jell.FireEvent(new AttackHitEvent { Attacker = jell, Target = g.Player, Rng = rng });
        Assert.False(g.Bag.Objects[0].IsRusted);
    }

    [Theory]
    [InlineData("BrownJell", "Sludge")]
    [InlineData("BlackJell", "Ooze")]
    public void 死了濺出一地_不留屍體(string blueprint, string liquid)
    {
        var g = PotionHelp.Field();
        var o = PotionHelp.Put(g, blueprint, 10, 0);
        Damage.Deal(o, 1_000_000, g.Player);
        var pools = g.Zone.AllObjects().Select(p => p.GetPart<LiquidVolume>()).OfType<LiquidVolume>().Where(v => v.IsPool).ToList();
        Assert.InRange(pools.Count, 4, 9);
        Assert.All(pools, v => Assert.True(v.IsPure(liquid) && v.Volume is >= 251 and <= 500 && v.Parent.GetPart<Render>()!.RenderString == "≈"));
        Assert.DoesNotContain(g.Zone.AllObjects(), p => p.HasTag("Corpse"));
    }

    // 沒有開放的病：黑黏怪打中不會怎樣（Qud 會染病）
    [Fact]
    public void 黑的不傳染()
    {
        var g = PotionHelp.Field();
        var jell = GameObjectFactory.Create("BlackJell");
        for (var i = 0; i < 50; i++) jell.FireEvent(new AttackHitEvent { Attacker = jell, Target = g.Player, Rng = new Random(i) });
        Assert.Empty(g.Player.Effects);
    }

    [Fact]
    public void 第四階起的洞穴才有窩_黏液長在黏怪旁邊()
    {
        var rng = new Random(4);
        foreach (var (table, some) in new[] { ("Cave 3", false), ("Cave 4", true), ("Cave 5", true), ("Cave 7", true) })
            Assert.Equal(some, Enumerable.Range(0, 1000).Any(_ => Populations.Roll(table, rng).Any(p => p.Blueprint == "BrownJell")));
        var g = PotionHelp.Field();
        var zone = g.Zone;
        // 別的不怕滑的生物不算黏怪
        PotionHelp.Put(g, "Slime", 38, 5);
        foreach (var (blueprint, count) in Populations.Roll("Jell Lair", rng)) ZoneBuilder.AddPack(zone, blueprint, count, rng);
        Assert.Contains(zone.Creatures, c => c.Blueprint == "BrownJell");
        Assert.Contains(zone.Creatures, c => c.Blueprint == "BlackJell");
        var slime = zone.AllObjects().Where(o => o.Blueprint == "SlimePuddle").ToList();
        Assert.InRange(slime.Count, 4, 36);
        Assert.Contains(slime, s => zone.Creatures.Any(c => c.HasPart<LiquidBurst>() && (c.X, c.Y) == (s.X, s.Y)));
    }
}
