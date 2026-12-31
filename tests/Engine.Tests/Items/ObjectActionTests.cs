using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 右鍵動作選單用到的規則：攻擊物體、鎖定目標、撿旁邊的東西與屍體、直接裝備
public class ObjectActionTests
{
    public ObjectActionTests() => TestData.Load();

    // 清掉生物，冒險者旁邊放一樣東西
    private static (GameState G, GameObject Thing) Beside(string blueprint, int seed = 2)
    {
        var g = new GameState(seed);
        g.Actions.VaryEnergy = false;
        foreach (var c in g.Zone.AllObjects().Where(o => o.IsCreature && o != g.Player).ToList()) g.Zone.Remove(c);
        var (dx, dy) = TestData.FreeDir(g);
        var o = GameObjectFactory.Create(blueprint, new Random(1));
        g.Zone.Add(o, g.Player.X + dx, g.Player.Y + dy);
        return (g, o);
    }

    [Theory]
    [InlineData("OakTree", 25, 2)]
    [InlineData("Table", 25, 2)]
    [InlineData("Chest", 25, 2)]
    [InlineData("CopperDagger", 25, 2)]
    [InlineData("Corpse", 25, 2)]
    [InlineData("Door", 300, 2)]
    [InlineData("Bed", 300, 3)]
    [InlineData("HouseWall", 100, 5)]
    [InlineData("Rock", 200, 10)]
    public void 物體的生命與護甲照Qud_不會動的閃避是負十(string blueprint, int hp, int av)
    {
        var o = GameObjectFactory.Create(blueprint, new Random(1));
        Assert.Equal((hp, av, -10), (o.Stat(Stats.Hitpoints), o.ArmorValue, o.DodgeValue));
    }

    [Fact]
    public void 地面沒有生命_不能攻擊()
    {
        foreach (var bp in new[] { "Dirt", "Grass", "WoodFloor", "CaveFloor" })
            Assert.Null(GameObjectFactory.Create(bp).GetStat(Stats.Hitpoints));
    }

    [Fact]
    public void 砍樹砍到壞就消失_不給經驗()
    {
        var (g, tree) = Beside("OakTree");
        for (var i = 0; i < 2000 && !tree.IsDead; i++) g.AttackObject(tree);
        Assert.True(tree.IsDead);
        Assert.Null(tree.Zone);
        Assert.Null(g.Target);
        Assert.Contains("橡樹被打壞了。", g.Log);
        Assert.Equal(0, g.Xp);
    }

    [Fact]
    public void 打壞箱子_裡面的東西掉在原地()
    {
        var (g, chest) = Beside("Chest");
        var items = chest.GetPart<Inventory>()!.Objects.ToList();
        Assert.NotEmpty(items);
        var (x, y) = (chest.X, chest.Y);
        for (var i = 0; i < 2000 && !chest.IsDead; i++) g.AttackObject(chest);
        Assert.All(items, item => Assert.Contains(item, g.Zone.ObjectsAt(x, y)));
    }

    [Fact]
    public void 樓梯和任務物品打不壞()
    {
        foreach (var bp in new[] { "StairsDown", "QuestItem" })
        {
            var (g, o) = Beside(bp);
            for (var i = 0; i < 300; i++) g.AttackObject(o);
            Assert.NotNull(o.Zone);
            Assert.Equal(0, o.GetStat(Stats.Hitpoints)!.Penalty);
        }
    }

    [Fact]
    public void 不在旁邊打不到()
    {
        var (g, _) = Beside("Table");
        var far = GameObjectFactory.Create("OakTree");
        g.Zone.Add(far, (g.Player.X + 10) % Zone.Width, g.Player.Y);
        g.AttackObject(far);
        Assert.Equal(0, g.Actions.Segments);
        Assert.Equal(25, far.Stat(Stats.Hitpoints));
    }

    [Fact]
    public void 鎖定與取消不花時間_自己和沒有生命的不能鎖定()
    {
        var (g, tree) = Beside("OakTree");
        g.SetTarget(tree);
        Assert.Same(tree, g.Target);
        g.SetTarget(null);
        Assert.Null(g.Target);
        g.SetTarget(g.Player);
        Assert.Null(g.Target);
        g.SetTarget(g.Zone.ObjectsAt(g.Player.X, g.Player.Y).First(o => o.HasTag("Floor")));
        Assert.Null(g.Target);
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 旁邊的東西可以直接撿起_花一個動作()
    {
        var (g, cap) = Beside("LeatherCap");
        g.PickUp(cap);
        Assert.Contains(cap, g.Bag.Objects);
        Assert.Equal(10, g.Actions.Segments);
    }

    [Fact]
    public void 地上的東西直接裝備_空的部位優先_沒空就換下原本的()
    {
        var (g, cap) = Beside("LeatherCap");
        g.EquipFromGround(cap);
        Assert.Same(cap, g.Body.In("Head"));
        Assert.Equal(10, g.Actions.Segments);
        var dagger = GameObjectFactory.Create("CopperDagger");
        g.Zone.Add(dagger, g.Player.X, g.Player.Y);
        g.EquipFromGround(dagger);
        Assert.Same(dagger, g.Body.In("LeftHand"));
        var old = g.Body.In("Body")!;
        var armor = GameObjectFactory.Create("LeatherArmor");
        g.Zone.Add(armor, g.Player.X, g.Player.Y);
        g.EquipFromGround(armor);
        Assert.Same(armor, g.Body.In("Body"));
        Assert.Contains(old, g.Bag.Objects);
    }

    [Theory]
    [InlineData("Wolf", 10)]
    [InlineData("Goat", 40)]
    [InlineData("Goblin", 40)]
    [InlineData("Villager", 80)]
    public void 屍體可以撿_重量照Qud的同類(string blueprint, int weight)
    {
        var (g, foe) = Beside(blueprint);
        foe.GetPart<Corpse>()!.Chance = 100;
        var (x, y) = (foe.X, foe.Y);
        var e = TakeDamageEvent.FromPool();
        e.Attacker = g.Player;
        e.Damage = 1000;
        foe.FireEvent(e);
        e.Return();
        var corpse = Assert.Single(g.Zone.ObjectsAt(x, y), o => o.HasTag("Corpse"));
        Assert.Equal(weight, corpse.GetPart<Physics>()!.Weight);
        g.PickUp(corpse);
        Assert.Contains(corpse, g.Bag.Objects);
    }

    [Fact]
    public void 桌子是容器_一開始是空的()
    {
        var table = GameObjectFactory.Create("Table");
        Assert.True(table.HasPart<Container>());
        Assert.Empty(table.GetPart<Inventory>()!.Objects);
    }

    [Fact]
    public void 受傷的樹存檔讀檔後傷還在()
    {
        var (g, tree) = Beside("OakTree");
        tree.GetStat(Stats.Hitpoints)!.Penalty = 7;
        var path = Path.Combine(Path.GetTempPath(), $"fe-tree-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Contains(back.Zone.ObjectsAt(tree.X, tree.Y), o => o.Blueprint == "OakTree" && o.Stat(Stats.Hitpoints) == 18);
        }
        finally { File.Delete(path); }
    }
}
