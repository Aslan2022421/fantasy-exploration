using System.Text.Json.Nodes;
using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// W8 挖牆與箱子：每種岩石挖幾下、別人的牆先問、挖到指定的格子、箱子幾件
public class DiggingTests
{
    public DiggingTests() => TestData.Load();

    private static GameState Digger(string slot = "RightHand", bool armed = true)
    {
        var g = ConditionTests.Field();
        g.Body.Equipped.Clear();
        if (!armed) return g;
        g.Equip(g.Bag.Add(GameObjectFactory.Create("Pickaxe")), Body.Slots.Single(s => s.Id == slot));
        return g;
    }

    private static GameObject Wall(GameState g, string blueprint, int dx, int dy = 0)
    {
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return o;
    }

    [Theory]
    [InlineData("CopperPickaxe", 10)]
    [InlineData("BronzePickaxe", 9)]
    [InlineData("Pickaxe", 8)]
    [InlineData("SteelPickaxe", 5)]
    [InlineData("AdamantPickaxe", 2)]
    public void 石灰岩打穿次數(string id, int hits)
    {
        var g = Digger(armed: false);
        var pick = GameObjectFactory.Create(id).GetPart<MeleeWeapon>()!;
        var wall = Wall(g, "Limestone", 1);
        var rng = new Random(1);
        int hp = wall.GetStat(Stats.Hitpoints)!.BaseValue, count = 0;
        for (int i = 0; i < 100 && hp > 0; i++)
        {
            int damage = MeleeCombat.Resolve(g.Player, wall, pick, rng).Damage;
            if (damage > 0) count++;
            hp -= damage;
        }
        Assert.True(hp <= 0);
        Assert.Equal(hits, count);
    }

    [Fact]
    public void 精金鎬不能挖柵口()
    {
        var g = Digger(armed: false);
        g.Equip(g.Bag.Add(GameObjectFactory.Create("AdamantPickaxe")), Body.Slots.Single(s => s.Id == "RightHand"));
        var wall = Wall(g, "TrapWall", 1);
        for (int i = 0; i < 5; i++) g.PlayerStep(1, 0);
        Assert.Equal(0, wall.GetStat(Stats.Hitpoints)!.Penalty);
    }

    // 每次打穿至少扣 1/8，不會超過 8 下打穿；力量 16 的穿透加值 20，加上揮空（5%）平均多一點
    [Theory]
    [InlineData("Sandstone", 3, 9)]
    [InlineData("Shale", 5, 10)]
    [InlineData("Limestone", 8, 13)]
    public void 每種岩石挖幾下(string rock, int low, int high)
    {
        var total = 0;
        const int runs = 40;
        for (var i = 0; i < runs; i++)
        {
            var g = Digger();
            var wall = Wall(g, rock, 1);
            var turns = g.TurnsSurvived;
            for (var n = 0; n < 200 && !wall.IsDead; n++) g.PlayerStep(1, 0);
            Assert.True(wall.IsDead);
            Assert.Equal((40, 12), (g.Player.X, g.Player.Y));
            total += (int)(g.TurnsSurvived - turns);
        }
        Assert.InRange(total / (double)runs, low, high);
    }

    [Fact]
    public void 沒有工具或關掉選項就只是被擋住_不花時間()
    {
        foreach (var armed in new[] { false, true })
        {
            var g = Digger(armed: armed);
            g.Options.DigOnMove = !armed;
            var wall = Wall(g, "Shale", 1);
            var seg = g.Actions.Segments;
            g.PlayerStep(1, 0);
            Assert.Equal(0, wall.GetStat(Stats.Hitpoints)!.Penalty);
            Assert.Equal(seg, g.Actions.Segments);
            Assert.Contains("被頁岩擋住了。", g.Log);
        }
    }

    [Fact]
    public void 拿在左手也挖得動_挖開之後有地面()
    {
        var g = Digger("LeftHand");
        g.Bag.Add(GameObjectFactory.Create("BronzeBattleAxe"));
        g.Equip(g.Bag.Objects.First(o => o.Blueprint == "BronzeBattleAxe"), Body.Slots.Single(s => s.Id == "RightHand"));
        foreach (var o in g.Zone.ObjectsAt(41, 12).ToList()) g.Zone.Remove(o);
        var wall = Wall(g, "Shale", 1);
        for (var n = 0; n < 60 && !wall.IsDead; n++) g.PlayerStep(1, 0);
        Assert.True(wall.IsDead);
        Assert.Contains(g.Zone.ObjectsAt(41, 12), o => o.HasTag("Floor"));
        Assert.Contains("頁岩被打壞了。", g.Log);
    }

    [Fact]
    public void 對牆以外的東西沒有加成()
    {
        var rng = new Random(1);
        var pick = GameObjectFactory.Create("Pickaxe").GetPart<MeleeWeapon>()!;
        var me = GameObjectFactory.Create("Adventurer");
        var goat = GameObjectFactory.Create("Goat");
        goat.GetStat(Stats.Hitpoints)!.BaseValue = 1000;
        Assert.All(Enumerable.Range(0, 300), _ => Assert.InRange(MeleeCombat.Resolve(me, goat, pick, rng).Damage, 0, 60));
        Assert.Contains(Enumerable.Range(0, 300).Select(_ => MeleeCombat.Resolve(me, GameObjectFactory.Create("Limestone"), pick, rng).Damage), d => d >= 125);
    }

    [Fact]
    public void 別人的牆先問()
    {
        var g = Digger();
        var wall = Wall(g, "HouseWall", 1);
        wall.GetPart<Physics>()!.Owner = "Village:1.1";
        var v = ConditionTests.Put(g, "Villager", 0, 3, hostile: false);
        v.GetPart<Brain>()!.Faction = "Village:1.1";
        var seg = g.Actions.Segments;
        g.PlayerStep(1, 0);
        Assert.Equal((1, 0), g.AskDig);
        Assert.Equal(seg, g.Actions.Segments);
        g.AnswerDig(false);
        Assert.Null(g.AskDig);
        Assert.Equal(0, wall.GetStat(Stats.Hitpoints)!.Penalty);
        for (var i = 0; i < 20 && !wall.IsDead; i++) { g.PlayerStep(1, 0); g.AnswerDig(true); }
        Assert.True(wall.IsDead);
        Assert.True(v.GetPart<Brain>()!.HasOpinion(g.Player, OpinionKind.Trespass));
    }

    [Fact]
    public void 挖到指定的格子_看到敵人就停()
    {
        var g = Digger();
        foreach (var dx in new[] { 2, 3, 5 }) Wall(g, "Shale", dx);
        Assert.True(g.StartDigTo(46, 12));
        while (g.TickAuto()) { }
        Assert.Equal((46, 12), (g.Player.X, g.Player.Y));
        Assert.Equal("挖通了。", g.Log[^1]);

        var g2 = Digger();
        for (var y = 0; y < Zone.Height; y++) Wall(g2, "Shale", 2, y - 12);
        ConditionTests.Put(g2, "Wolf", 6, 0);
        g2.Wait();
        Assert.True(g2.StartDigTo(46, 12));
        while (g2.TickAuto()) { }
        Assert.True(g2.Player.X < 46);
        Assert.Contains(g2.Log, l => l.StartsWith("你停下挖掘，因為看到狼"));

        var g3 = Digger(armed: false);
        Assert.False(g3.StartDigTo(46, 12));
        Assert.Equal("你手上沒有挖掘工具。", g3.Log[^1]);
    }

    [Fact]
    public void 箱子九成五是二到四件_半成是特別的一箱()
    {
        var rng = new Random(3);
        var counts = new Dictionary<int, int>();
        var gems = 0;
        const int n = 4000;
        for (var i = 0; i < n; i++)
        {
            // 一次擲表是一樣東西（箭、錢幣、火把一次好幾個）；數擲了幾次
            var things = Populations.Roll("Chest 1", rng);
            // 寶石是另外擲的（G2），不算在件數裡
            var gem = things.Count(t => t.Blueprint is "Agate" or "Topaz" or "Jasper" or "Amethyst" or "Sapphire" or "Emerald" or "Peridot");
            Assert.InRange(gem, 0, 1);
            gems += gem;
            var rolled = things.Count - gem;
            counts[rolled] = counts.GetValueOrDefault(rolled) + 1;
        }
        Assert.InRange(gems / (double)n, 0.035, 0.065);
        Assert.Equal((2, 6), (counts.Keys.Min(), counts.Keys.Max()));
        Assert.InRange(counts[2] / (double)n, 0.28, 0.36);
        // 5 件以上只有特別的一箱：5% 的一半
        Assert.InRange((counts[5] + counts[6]) / (double)n, 0.015, 0.036);
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 只有開局村的商人固定賣鎬()
    {
        var g = new GameState(3);
        var merchant = g.Zone.Creatures.Single(o => o.Blueprint == "Merchant");
        Assert.Single(merchant.GetPart<Inventory>()!.Objects, o => o.Blueprint == "CopperPickaxe");
        Assert.All(g.World.Villages.Skip(1).Take(12), v => Assert.DoesNotContain(g.World.GetZone(v.x, v.y, Zone.SurfaceZ).Creatures, o => o.GetPart<Restocker>()?.Always == "CopperPickaxe"));
    }
}
