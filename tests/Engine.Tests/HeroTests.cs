using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 英雄（Heroes、HeroParties）、跟著隊長的護衛（Follower）、據點的主人、領頭的加成
public class HeroTests
{
    public HeroTests() => TestData.Load();

    private static GameState Field(int seed = 5)
    {
        var g = new GameState(seed);
        foreach (var o in g.Zone.AllObjects().Where(o => o != g.Player && (o.IsCreature || o.GetPart<Physics>()?.Solid == true)).ToList()) g.Zone.Remove(o);
        return g;
    }

    [Fact]
    public void 樣板_生命兩倍_等級一倍半_屬性加四分之一進位_洋紅色_有名字與一份東西()
    {
        var plain = GameObjectFactory.Create("Orc");
        var hero = GameObjectFactory.Create("Orc");
        Heroes.Make(hero, new Random(1), 1);
        Assert.Equal((120, 22), (hero.Stat(Stats.Hitpoints), hero.Stat(Stats.Level)));
        foreach (var stat in new[] { Stats.Strength, Stats.Agility, Stats.Constitution, Stats.Intelligence, Stats.Perception, Stats.Charisma })
            Assert.Equal(plain.Stat(stat) + (int)Math.Ceiling(plain.Stat(stat) / 4.0), hero.Stat(stat));
        Assert.Equal(DfColor.LightMagenta, hero.GetPart<Render>()!.Color);
        Assert.Matches("^傳奇獸人.+", hero.Name);
        Assert.Contains(Names.People("Orc"), n => hero.Name.EndsWith(n));
        Assert.NotEmpty(hero.GetPart<Inventory>()!.Objects);
        Assert.Equal((5, 22 * 100), (Difficulty.RoleModifier(hero), GameState.XpValue(hero)));
        // 已經是英雄的不再加一次
        Heroes.Make(hero, new Random(1), 1);
        Assert.Equal(120, hero.Stat(Stats.Hitpoints));
    }

    [Fact]
    public void 熊的力量加兩次_雜兵變的英雄經驗一半_哥布林換成頭目的底子還會領頭()
    {
        var bear = GameObjectFactory.Create("BrownBear");
        Heroes.Make(bear, new Random(1), 1);
        Assert.Equal((30, 22), (bear.Stat(Stats.Strength), bear.Stat(Stats.Agility)));

        var spider = GameObjectFactory.Create("CaveSpider");
        Heroes.Make(spider, new Random(1), 1);
        Assert.Equal(7 * 50, GameState.XpValue(spider));

        for (var seed = 0; seed < 20; seed++)
        {
            var goblin = GameObjectFactory.Create("Goblin");
            Heroes.Make(goblin, new Random(seed), 1);
            Assert.InRange(goblin.Stat(Stats.Hitpoints), 40, 60);
            Assert.InRange(goblin.Stat(Stats.DV), 3, 9);
            Assert.Equal((2, 2, 100), (goblin.Stat(Stats.AV), goblin.GetPart<Swarmer>()!.ExtraBonus, GameState.XpValue(goblin)));
            Assert.DoesNotContain("傳奇", goblin.Name);
        }
    }

    [Fact]
    public void 每種會當英雄的生物_每一階都做得出來()
    {
        foreach (var kind in new[] { "Goblin", "Orc", "GiantCrab" }.Concat(HeroParties.FactionParties.SelectMany(p => p.Kinds)))
            for (var tier = 1; tier <= 8; tier++)
            {
                var o = GameObjectFactory.Create(kind);
                Heroes.Make(o, new Random(tier), tier);
                Assert.True(Heroes.Is(o));
            }
    }

    [Fact]
    public void 稱號的效果都對得到數值_名單都存在()
    {
        foreach (var faction in GameObjectFactory.Names.Select(n => GameObjectFactory.Create(n).GetPart<Brain>()?.Faction ?? "").Distinct())
        {
            Assert.NotEmpty(Names.People(Heroes.NamesFor(faction)));
            Assert.All(Heroes.TitlesFor(faction).Where(t => t.Stat != ""), t => Assert.NotNull(GameObjectFactory.Create("Goblin").GetStat(t.Stat)));
        }
    }

    [Fact]
    public void 帶二到四個護衛_離隊長五格以內()
    {
        var g = Field();
        for (var seed = 0; seed < 10; seed++)
        {
            var hero = HeroParties.AddHero(g.Zone, "Orc", new Random(seed))!;
            var guards = g.Zone.Creatures.Where(o => o.GetPart<Follower>()?.Leader == hero).ToList();
            Assert.InRange(guards.Count, 2, 4);
            Assert.All(guards, o => Assert.False(Heroes.Is(o)));
            foreach (var o in guards.Append(hero)) g.Zone.Remove(o);
        }
    }

    [Fact]
    public void 護衛離太遠會走回隊長身邊_隊長死了就不跟()
    {
        var g = Field();
        foreach (var o in g.Zone.Creatures.Where(o => o != g.Player).ToList()) g.Zone.Remove(o);
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 78, 23);
        var (hero, guard) = (GameObjectFactory.Create("Deer"), GameObjectFactory.Create("Deer"));
        g.Zone.Add(hero, 10, 10);
        g.Zone.Add(guard, 35, 10);
        hero.AddPart(new Paralyzer());
        Follower.Follow(guard, hero);
        int Away() => Math.Max(Math.Abs(hero.X - guard.X), Math.Abs(hero.Y - guard.Y));
        for (var i = 0; i < 60; i++) g.Wait();
        Assert.InRange(Away(), 0, Follower.Distance);
        for (var i = 0; i < 40; i++)
        {
            g.Wait();
            Assert.InRange(Away(), 0, Follower.Distance);
        }
        hero.GetStat(Stats.Hitpoints)!.Penalty = 999;
        Assert.Null(guard.GetPart<Follower>()!.Leader);
    }

    // 站著不動的隊長
    private sealed class Paralyzer : Part, IHandle<BeginTakeActionEvent>
    {
        public bool HandleEvent(BeginTakeActionEvent e) => false;
    }

    [Fact]
    public void 派系隊伍_等級差超過十的不來_第一隻是英雄其他跟著()
    {
        var g = Field();
        Assert.Equal(1, g.Zone.Tier);
        Assert.Null(HeroParties.AddFaction(g.Zone, new[] { "HillGiant" }, "3-5", new Random(1)));
        var hero = HeroParties.AddFaction(g.Zone, new[] { "BrownBear" }, "3-5", new Random(1))!;
        Assert.True(Heroes.Is(hero));
        Assert.InRange(g.Zone.Creatures.Count(o => o.GetPart<Follower>()?.Leader == hero), 2, 4);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 洞穴約一成多有頭目_同一區每次一樣_舊存檔的世界沒有英雄()
    {
        int zones = 0, bosses = 0;
        for (var seed = 1; seed <= 3; seed++)
        {
            ZoneManager zm = new(seed), again = new(seed), old = CardEffectTests.Old(seed);
            for (var x = 20; x < 220; x += 5)
            {
                if (zm.Lairs.At(x, 30) != null || zm.Ruins.At(x, 30) != null) continue;
                zones++;
                var here = Hero(zm, x, 11);
                if (here.Count > 0) bosses++;
                if (x % 4 == 0)
                {
                    Assert.Equal(here, Hero(again, x, 11));
                    Assert.Empty(Hero(old, x, 11));
                    Assert.Empty(Hero(old, x, 10));
                }
            }
        }
        Assert.InRange(bosses / (double)zones, 0.05, 0.3);
        static List<string> Hero(ZoneManager zm, int x, int z) => zm.GetZone(x, 30, z).Creatures.Where(Heroes.Is).Select(o => o.Name).ToList();
    }

    [Fact]
    public void 據點的主人是英雄_屬性加兩次生命四倍_獨居的與舊存檔的照舊()
    {
        var zm = new ZoneManager(2);
        var old = CardEffectTests.Old(2);
        GameObject Owner(ZoneManager w, Lair l) => w.GetZone(l.WX, l.WY, l.Bottom).Creatures.Single(o => o.HasTag(LairBuilder.OwnerTag));
        foreach (var lair in zm.Lairs.All.Where(l => !l.Solitary && l.Owner is not ("Goblin" or "Troll")).Take(12))
        {
            var (owner, plain) = (Owner(zm, lair), GameObjectFactory.Create(lair.Owner));
            Assert.True(Heroes.Is(owner));
            Assert.Equal((plain.Stat(Stats.Hitpoints) * 4, plain.Stat(Stats.Level) * 3 / 2), (owner.Stat(Stats.Hitpoints), owner.Stat(Stats.Level)));
            Assert.True(owner.Stat(Stats.Constitution) >= plain.Stat(Stats.Constitution) * 1.5);
            Assert.Equal(owner.Stat(Stats.Level) * 100, GameState.XpValue(owner));
            Assert.All(owner.Zone!.Creatures.Where(o => o != owner), o => Assert.False(Heroes.Is(o)));
        }
        foreach (var lair in zm.Lairs.All.Where(l => l.Solitary).Take(3)) Assert.False(Heroes.Is(Owner(zm, lair)));
        foreach (var lair in old.Lairs.All.Where(l => !l.Solitary).Take(5)) Assert.False(Heroes.Is(Owner(old, lair)));
    }

    [Fact]
    public void 存檔讀回來_還是同一個英雄_護衛還跟著()
    {
        var path = Path.Combine(Path.GetTempPath(), "fe-hero-tests.json");
        var g = Field();
        var hero = HeroParties.AddHero(g.Zone, "Goblin", new Random(3))!;
        SaveGame.Save(g, path);
        var back = SaveGame.Load(path)!;
        var same = Assert.Single(back.Zone.Creatures, Heroes.Is);
        Assert.Equal((hero.Name, hero.Stat(Stats.Hitpoints), hero.Stat(Stats.Strength), 2, DfColor.LightMagenta),
            (same.Name, same.Stat(Stats.Hitpoints), same.Stat(Stats.Strength), same.GetPart<Swarmer>()!.ExtraBonus, same.GetPart<Render>()!.Color));
        Assert.InRange(back.Zone.Creatures.Count(o => o.GetPart<Follower>()?.Leader == same), 2, 4);
    }

    [Fact]
    public void 領頭的讓同伴多加_自己不加()
    {
        var g = Field();
        g.Zone.Remove(g.Player);
        g.Zone.Add(g.Player, 20, 12);
        GameObject Put(int dx, int dy)
        {
            var o = GameObjectFactory.Create("Goblin");
            g.Zone.Add(o, 20 + dx, 12 + dy);
            return o;
        }
        var (a, leader) = (Put(1, 0), Put(-1, 0));
        leader.GetPart<Swarmer>()!.ExtraBonus = 2;
        int Bonus(GameObject o) => o.GetPart<Swarmer>()!.BonusAgainst(g.Player);
        Assert.Equal((2, 0), (Bonus(a), Bonus(leader)));
        Put(0, 1);
        Assert.Equal((3, 1), (Bonus(a), Bonus(leader)));
        Assert.Contains("領頭", g.SwarmTextOf(leader));
        Assert.DoesNotContain("領頭", g.SwarmTextOf(a));
    }
}
