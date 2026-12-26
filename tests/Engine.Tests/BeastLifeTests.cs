using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// G15 公母、成年與幼崽：野獸有公母（看得到）；一群偶爾有幼崽（名字看得到、較小較弱、肉少、跟著成年走）；人、怪物、蟲、不死族沒有
public class BeastLifeTests
{
    public BeastLifeTests() => TestData.Load();

    [Fact]
    public void 野獸有公母_人怪物蟲不死族沒有()
    {
        var sexes = new HashSet<BeastSex>();
        var rng = new Random(3);
        for (var i = 0; i < 30; i++) sexes.Add(GameObjectFactory.Create("Wolf", new Random(i)).GetPart<BeastLife>()!.Sex);
        Assert.Equal(2, sexes.Count);
        Assert.NotNull(GameObjectFactory.Create("Deer").GetPart<BeastLife>());
        Assert.NotNull(GameObjectFactory.Create("Camel").GetPart<BeastLife>());
        Assert.NotNull(GameObjectFactory.Create("Horse").GetPart<BeastLife>());
        foreach (var name in new[] { "Goblin", "Villager", "Skeleton", "CaveSpider", "GiantBeetle", "Ogre" })
            Assert.Null(GameObjectFactory.Create(name).GetPart<BeastLife>());
        var look = GameObjectFactory.Create("Wolf").GetPart<BeastLife>()!.Text;
        Assert.Contains("的。", look);
        Assert.True(look.StartsWith("公") || look.StartsWith("母"));
    }

    [Fact]
    public void 幼崽名字看得到_比較小比較弱_肉少_跟著成年走()
    {
        // 一群裡偶爾有幼崽（多試幾群）
        var young = new List<GameObject>();
        for (var seed = 0; seed < 80 && young.Count == 0; seed++)
        {
            var g = new GameState(5) { UseLight = false };
            var zone = g.Zone;
            foreach (var o in zone.AllObjects().Where(o => o != g.Player && o.IsCreature).ToList()) zone.Remove(o);
            var rng = new Random(seed);
            var reach = new bool[Zone.Width, Zone.Height];
            for (var x = 0; x < Zone.Width; x++) for (var y = 0; y < Zone.Height; y++)
                reach[x, y] = zone.ObjectsAt(x, y).All(o => o.GetPart<Physics>()?.Solid != true) && x > 2 && x < Zone.Width - 2 && y > 2 && y < Zone.Height - 2;
            young = ZoneBuilder.AddPack(zone, "Wolf", 5, rng, reach).Where(o => o.GetPart<BeastLife>() is { Young: true }).ToList();
        }
        Assert.NotEmpty(young);
        var cub = young[0];
        var adult = GameObjectFactory.Create("Wolf");
        Assert.StartsWith("幼", cub.Name);
        Assert.True(cub.Stat(Stats.Hitpoints) < adult.Stat(Stats.Hitpoints));
        Assert.True(cub.Stat(Stats.Strength) < adult.Stat(Stats.Strength));
        Assert.True(cub.GetPart<Corpse>()!.Weight < adult.GetPart<Corpse>()!.Weight);

        // 肉：成年 2 份、幼崽 1 份
        var g2 = new GameState(5) { UseLight = false };
        g2.Actions.VaryEnergy = false;
        foreach (var o in g2.Zone.AllObjects().Where(o => o != g2.Player && o.IsCreature).ToList()) g2.Zone.Remove(o);
        TestData.NeverThirsty(g2);
        TestData.Look(g2);
        var cub2 = GameObjectFactory.Create("Wolf");
        cub2.GetPart<BeastLife>()!.GetType().GetMethod("MakeYoung", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(cub2.GetPart<BeastLife>(), null);
        var adult2 = GameObjectFactory.Create("Wolf");
        adult2.GetPart<Corpse>()!.Chance = 100;
        cub2.GetPart<Corpse>()!.Chance = 100;
        g2.Zone.Add(adult2, g2.Player.X, g2.Player.Y);
        g2.Zone.Add(cub2, g2.Player.X, g2.Player.Y);
        Damage.Deal(adult2, 1000);
        Damage.Deal(cub2, 1000);
        var corpses = g2.Zone.ObjectsAt(g2.Player.X, g2.Player.Y).Where(o => o.HasPart<Butcherable>()).ToList();
        Assert.Equal(2, corpses.Count);
        Assert.Contains(corpses, c => c.GetPart<Butcherable>()!.Amount == 2);
        Assert.Contains(corpses, c => c.GetPart<Butcherable>()!.Amount == 1);

        // 幼崽沒事時會往成年同一種走過去
        var g3 = new GameState(5) { UseLight = true };
        foreach (var o in g3.Zone.AllObjects().Where(o => o != g3.Player && o.IsCreature).ToList()) g3.Zone.Remove(o);
        var parent = GameObjectFactory.Create("Wolf");
        var baby = GameObjectFactory.Create("Wolf");
        baby.GetPart<BeastLife>()!.GetType().GetMethod("MakeYoung", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(baby.GetPart<BeastLife>(), null);
        var (dx, dy) = TestData.FreeDir(g3);
        g3.Zone.Add(parent, g3.Player.X + dx * 2, g3.Player.Y + dy * 2);
        g3.Zone.Add(baby, g3.Player.X + dx * 3, g3.Player.Y + dy * 3);
        g3.Zone.TryMove(parent, g3.Player.X + dx * 2, g3.Player.Y + dy * 2);
        var before = Math.Max(Math.Abs(parent.X - baby.X), Math.Abs(parent.Y - baby.Y));
        for (var i = 0; i < 15 && Math.Max(Math.Abs(parent.X - baby.X), Math.Abs(parent.Y - baby.Y)) >= before; i++) g3.Wait();
        Assert.True(Math.Max(Math.Abs(parent.X - baby.X), Math.Abs(parent.Y - baby.Y)) <= 1);
    }
}
