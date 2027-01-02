using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// S5 自動撿東西：走上去就撿、不另外花時間；分類開關、有主人、自己丟下、附近有敵人；動作選單切換與存檔
public class AutoPickTests
{
    public AutoPickTests() => TestData.Load();

    // 清掉生物、擋路的東西與門，冒險者站在 (10, 12)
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

    // 冒險者旁邊放一樣東西，往那裡走一步
    private static GameObject StepOnto(GameState g, string blueprint)
    {
        var o = GameObjectFactory.Create(blueprint);
        g.Zone.Add(o, g.Player.X + 1, g.Player.Y);
        g.PlayerStep(1, 0);
        return o;
    }

    [Fact]
    public void 走上去就撿_不另外花時間()
    {
        var g = Field();
        var item = StepOnto(g, "QuestItem");
        Assert.Contains(item, g.Bag.Objects);
        // 只花走一步的時間（迅捷 100 走一步是 100 能量、10 段）
        Assert.Equal(ActionManager.SegmentsPerTurn, g.Actions.Segments);
    }

    // R14：寶石那一類（寶石原石）預設自動撿
    [Theory]
    [InlineData("Agate")]
    [InlineData("Sapphire")]
    [InlineData("Emerald")]
    public void 寶石預設自動撿(string blueprint)
    {
        var g = Field();
        var gem = StepOnto(g, blueprint);
        Assert.Contains(gem, g.Bag.Objects);
    }

    [Theory]
    [InlineData("CopperPickaxe")]
    [InlineData("Pickaxe")]
    [InlineData("Club")]
    [InlineData("LeatherCap")]
    [InlineData("Corpse")]
    public void 有重量的預設都不撿(string blueprint)
    {
        var g = Field();
        var item = StepOnto(g, blueprint);
        Assert.DoesNotContain(item, g.Bag.Objects);
        Assert.Same(g.Zone, item.Zone);
    }

    [Theory]
    [InlineData("Coin")]
    [InlineData("WoodenArrow")]
    [InlineData("Torch")]
    public void 錢幣與沒有重量的預設會撿_選項各管各的(string blueprint)
    {
        var g = Field();
        var item = GameObjectFactory.Create(blueprint);
        Assert.True(g.AutoPicks(item));
        g.Options.AutoPickCoins = false;
        Assert.Equal(blueprint != "Coin", g.AutoPicks(item));
        (g.Options.AutoPickCoins, g.Options.AutoPickWeightless) = (true, false);
        Assert.Equal(blueprint == "Coin", g.AutoPicks(item));
        g.Options.AutoPickWeightless = true;
        var there = g.Zone;
        item = StepOnto(g, blueprint);
        Assert.Contains(g.Bag.Objects, o => o.Blueprint == blueprint);
        Assert.DoesNotContain(item, there.AllObjects());
    }

    [Fact]
    public void 沒有重量的也照樣不撿別人的_自己丟下的_有敵人時的()
    {
        var g = Field();
        var arrow = GameObjectFactory.Create("BronzeArrow");
        g.Zone.Add(arrow, g.Player.X, g.Player.Y);
        arrow.GetPart<Physics>()!.Owner = "Village:1.1";
        Assert.False(g.WouldAutoPick(arrow));
        arrow.GetPart<Physics>()!.Owner = "";
        Assert.True(g.WouldAutoPick(arrow));
        arrow.Tags["DroppedByPlayer"] = "1";
        Assert.False(g.WouldAutoPick(arrow));
        arrow.Tags.Remove("DroppedByPlayer");
        g.Zone.Add(GameObjectFactory.Create("Wolf"), g.Player.X + 5, g.Player.Y);
        Assert.False(g.WouldAutoPick(arrow));
    }

    [Fact]
    public void 自動探索會去撿看得到的錢幣()
    {
        var g = Field();
        foreach (var o in g.Zone.AllObjects().Where(o => o.GetPart<Physics>()?.Takeable == true).ToList()) g.Zone.Remove(o);
        var coin = GameObjectFactory.Create("Coin");
        g.Zone.Add(coin, g.Player.X + 6, g.Player.Y);
        g.Wait();
        Assert.True(g.StartExplore());
        for (var i = 0; i < 20 && g.TickAuto(); i++) { }
        Assert.True(g.Coins >= 1);
    }

    [Fact]
    public void 分類開關打開以後就會撿()
    {
        var g = Field();
        g.Options.AutoPickCategories.Add("近戰武器");
        var club = StepOnto(g, "Club");
        Assert.Contains(club, g.Bag.Objects);
    }

    [Fact]
    public void 有主人的東西不撿()
    {
        var g = Field();
        var club = GameObjectFactory.Create("Club");
        club.GetPart<Physics>()!.Owner = "Village:1.1";
        g.Options.AutoPickCategories.Add("近戰武器");
        g.Zone.Add(club, g.Player.X + 1, g.Player.Y);
        g.PlayerStep(1, 0);
        Assert.DoesNotContain(club, g.Bag.Objects);
        Assert.Same(g.Zone, club.Zone);
    }

    [Fact]
    public void 自己丟下的不撿_再用G撿起來就恢復()
    {
        var g = Field();
        g.Options.AutoPickCategories.Add("近戰武器");
        var club = GameObjectFactory.Create("Club");
        g.Bag.Add(club);
        g.Drop(club);
        Assert.True(club.HasTag("DroppedByPlayer"));
        Assert.Equal(0, g.AutoPickHere());
        Assert.Same(g.Zone, club.Zone);
        // 手動撿起來
        g.PickUp(club);
        Assert.False(club.HasTag("DroppedByPlayer"));
        g.Drop(club);
        g.PickUp(club);
        Assert.Contains(club, g.Bag.Objects);
    }

    [Fact]
    public void 附近有敵人時不撿()
    {
        var g = Field();
        g.Options.AutoPickCategories.Add("近戰武器");
        var club = GameObjectFactory.Create("Club");
        g.Zone.Add(club, g.Player.X, g.Player.Y);
        var wolf = GameObjectFactory.Create("Wolf");
        wolf.RemovePart(wolf.GetPart<MeleeWeapon>()!);
        g.Zone.Add(wolf, g.Player.X + 5, g.Player.Y);
        Assert.Equal(0, g.AutoPickHere());
        g.Zone.Remove(wolf);
        Assert.Equal(1, g.AutoPickHere());
        Assert.Contains(club, g.Bag.Objects);
    }

    [Fact]
    public void 動作選單可以切換這一種要不要自動撿_蓋過預設()
    {
        var g = Field();
        var club = GameObjectFactory.Create("Club");
        g.Zone.Add(club, g.Player.X + 1, g.Player.Y);
        Assert.Contains(g.ActionsFor(club), a => a.Command == Physics.AutoPickOn && a.Text == "自動撿這一種");
        g.Perform(club, Physics.AutoPickOn);
        Assert.True(g.AutoPicks(club));
        // 只管這一種，同一類的別種不受影響
        Assert.False(g.AutoPicks(GameObjectFactory.Create("CopperDagger")));
        Assert.DoesNotContain(g.ActionsFor(club), a => a.Command == Physics.AutoPickOn);
        Assert.Contains(g.ActionsFor(club), a => a.Command == Physics.AutoPickOff && a.Text == "不要自動撿這一種");
        // 任務物品預設要撿，切換成不要就不撿
        g.Perform(GameObjectFactory.Create("QuestItem"), Physics.AutoPickOff);
        Assert.False(g.AutoPicks(GameObjectFactory.Create("QuestItem")));
        // 切換不花時間
        Assert.Equal(0, g.Actions.Segments);
    }

    [Fact]
    public void 這一局的開關跟著存檔()
    {
        var g = Field();
        GameObject club = GameObjectFactory.Create("Club"), quest = GameObjectFactory.Create("QuestItem");
        g.SetAutoPick(club, true);
        g.SetAutoPick(quest, false);
        var path = Path.Combine(Path.GetTempPath(), $"fe-autopick-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            Assert.Contains($"\"FormatVersion\":{SaveGame.FormatVersion}", File.ReadAllText(path));
            var back = SaveGame.Load(path)!;
            Assert.True(back.AutoPicks(club));
            Assert.False(back.AutoPicks(quest));
        }
        finally { File.Delete(path); }
    }
}
