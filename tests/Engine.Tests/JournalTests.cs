using FantasyExploration.Engine;

namespace FantasyExploration.Engine.Tests;

// 日誌（D12-14）：地點、年表、筆記，世界地圖上標不標，記下時的提示，存檔
public class JournalTests
{
    public JournalTests() => TestData.Load();

    private static (int x, int y) Far(GameState g) => g.World.Villages[3];

    [Fact]
    public void 知道的地方才列_沒去過的寫得出來()
    {
        var g = new GameState(5);
        var home = Assert.Single(g.KnownPlaces());
        Assert.Equal(("村莊", "開局村", true, true), (home.Category, home.Name, home.Been, home.Marked));
        var v = Far(g);
        g.KnownVillages.Add($"{v.x}.{v.y}");
        g.HearOf(g.World.Lairs.All.ElementAt(0));
        Assert.Equal(3, g.KnownPlaces().Count);
        Assert.False(g.KnownPlaces().Single(p => (p.WX, p.WY) == v).Been);
    }

    [Fact]
    public void 取消標記_世界地圖就不畫_再選一次又畫()
    {
        var g = new GameState(5);
        var v = Far(g);
        g.KnownVillages.Add($"{v.x}.{v.y}");
        g.RefreshWorldMap();
        string Shown() => g.World.WorldMap.ObjectsAt(v.x / ZoneManager.ZonesPerCell, v.y / ZoneManager.ZonesPerCell).First(o => o.HasPart<TerrainTravel>()).Name;
        KnownPlace Place() => g.KnownPlaces().Single(p => p.Category == "村莊" && (p.WX, p.WY) == v);
        Assert.Equal("村莊", Shown());
        g.ToggleMark(Place());
        Assert.NotEqual("村莊", Shown());
        Assert.False(Place().Marked);
        g.ToggleMark(Place());
        Assert.Equal("村莊", Shown());
    }

    [Fact]
    public void 做過的事與自己寫的照時間排進年表()
    {
        var g = new GameState(5);
        g.Deeds.Add(new Deed { Kind = DeedKind.Lair, Foe = "哥布林", Turn = 5000 });
        g.WriteJournal(JournalPage.Chronicle, "  從這裡開始。 ");
        g.WriteJournal(JournalPage.Chronicle, "   ");
        var all = g.Chronicle();
        Assert.Equal(2, all.Count);
        Assert.EndsWith("，從這裡開始。", all[0].Text);
        Assert.EndsWith("你清掉了哥布林的據點。", all[1].Text);
        Assert.Null(all[1].Own);
        g.EraseJournal(all[0].Own!);
        Assert.Single(g.Chronicle());
    }

    [Fact]
    public void 新記下的只提示一次_本來就知道的不提示()
    {
        var g = new GameState(5);
        g.KnownVillages.Add($"{Far(g).x}.{Far(g).y}");
        Assert.Empty(g.NewJournalEntries());
        g.HearOf(g.World.Lairs.All.ElementAt(0));
        g.Learn(g.World.Facts.First());
        var lines = g.NewJournalEntries();
        Assert.Equal(2, lines.Count);
        Assert.StartsWith("你在日誌的「地點 > 據點」記下", lines[0]);
        Assert.StartsWith("你在日誌的「史事」記下", lines[1]);
        Assert.Contains(lines[0], g.Log);
        Assert.Single(g.Log, l => l == lines[1]);
        Assert.Empty(g.NewJournalEntries());
    }

    [Fact]
    public void 自己寫的與取消的標記存得起來()
    {
        var g = new GameState(5);
        g.WriteJournal(JournalPage.Notes, "鑰匙在箱子裡");
        g.WriteJournal(JournalPage.Places, "好營地");
        g.ToggleMark(g.KnownPlaces().First(p => p.Category == "村莊"));
        var path = Path.Combine(Path.GetTempPath(), $"fe-journal-{Guid.NewGuid():N}.json");
        try
        {
            SaveGame.Save(g, path);
            var back = SaveGame.Load(path)!;
            Assert.Equal("鑰匙在箱子裡", Assert.Single(back.OwnNotes()).Text);
            Assert.Equal(g.KnownPlaces().Select(p => (p.Id, p.Name, p.Marked)), back.KnownPlaces().Select(p => (p.Id, p.Name, p.Marked)));
            var root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            root.Remove("Journal");
            File.WriteAllText(path, root.ToJsonString());
            Assert.Empty(SaveGame.Load(path)!.JournalNotes);
        }
        finally { File.Delete(path); }
    }

    // 寫日誌由畫面開輸入框，記進筆記頁不花時間
    [Fact]
    public void 點自己有寫日誌_沒有寫詩與作曲()
    {
        var g = ConditionTests.Field();
        var texts = g.ActionsFor(g.Player).Select(a => a.Text).ToList();
        Assert.Single(texts, "寫日誌");
        Assert.DoesNotContain(texts, t => t is "寫詩" or "作曲");
        var turn = g.TurnsSurvived;
        g.WriteJournal(JournalPage.Notes, "今天沒事。");
        Assert.Equal(("今天沒事。", turn), (Assert.Single(g.OwnNotes()).Text, g.TurnsSurvived));
    }

    // 以前寫的詩與曲子是年表裡的一條；正在寫什麼本來就不存，讀回來是停著的
    [Fact]
    public void 舊存檔寫過的詩留在年表()
    {
        var g = ConditionTests.Field();
        g.WriteJournal(JournalPage.Chronicle, "寫了一首詩（佳作）：自己看了也覺得滿意。");
        var back = ConditionTests.Reload(g);
        Assert.EndsWith("寫了一首詩（佳作）：自己看了也覺得滿意。", Assert.Single(back.Chronicle(), e => e.Own != null).Text);
        Assert.False(back.AutoRunning);
        Assert.Single(back.ActionsFor(back.Player), a => a.Command == Writer.Write);
    }

    // R20：日誌食譜頁用清單列出學會的菜（菜名、材料、效果），沒學會的不列
    [Fact]
    public void 日誌的食譜頁列學會的菜()
    {
        var g = ConditionTests.Field();
        Assert.Empty(g.KnownDishList());
        var a = CookbookRecipes.Find("BoarJerky_ColdBerryJam")!;
        var b = CookbookRecipes.Find("ReedRootSheaf")!;
        g.KnownDishes.Add(a.Id);
        var list = g.KnownDishList();
        Assert.Equal(a.Id, Assert.Single(list).Id);
        Assert.Equal("野豬肉漿果燉菜", a.Name);
        Assert.Equal("野豬肉乾、寒地漿果醬", a.IngredientText);
        Assert.Equal("生命上限 +15%、自然回血 +15%，或抵抗流血 +12", a.EffectText);
        Assert.Equal("疲勞增加慢一半", b.EffectText);
        g.KnownDishes.Add("NotADish");
        Assert.Single(g.KnownDishList());
    }

    // R24：第一次走到某個聚落有建築的區，年表記下一條；再去不重複
    [Fact]
    public void 第一次到某個村子記進年表_只記一次()
    {
        var g = new GameState(5);
        var v = Far(g);
        g.GoTo(v.x, v.y);
        var entry = Assert.Single(g.Chronicle(), e => e.Text.EndsWith("第一次來到" + g.VillageName(v.x, v.y) + "。"));
        Assert.Null(entry.Own);
        g.GoTo(v.x, v.y);
        Assert.Single(g.Chronicle(), e => e.Text.EndsWith("第一次來到" + g.VillageName(v.x, v.y) + "。"));
        // 村民不會拿這件事當新聞
        if (g.Zone.Creatures.FirstOrDefault(o => o.HasPart<Person>() && o.HasPart<Talker>()) is { } who)
            Assert.DoesNotContain(g.NewsFor(who.GetPart<Person>()!), n => n.Deed.Kind == DeedKind.Visit);
    }
}
