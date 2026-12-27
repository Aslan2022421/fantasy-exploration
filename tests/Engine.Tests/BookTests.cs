using FantasyExploration.Engine;
using Xunit.Abstractions;

namespace FantasyExploration.Engine.Tests;

// 舊書：內容照這個世界寫、決定後不變、讀了會記下來、不同的書不疊
public class BookTests
{
    private readonly ITestOutputHelper output;

    public BookTests(ITestOutputHelper output)
    {
        this.output = output;
        TestData.Load();
    }

    private static GameObject NewBook(GameState g, string kind = "", string subject = "")
    {
        var o = GameObjectFactory.Create("OldBook");
        (o.GetPart<Book>()!.Kind, o.GetPart<Book>()!.Subject) = (kind, subject);
        return g.Bag.Add(o);
    }

    private static string Whole(BookText t) => t.Title + "\n" + string.Join("\n", t.Paragraphs);

    private static void IsClean(BookText t)
    {
        Assert.NotEmpty(t.Paragraphs);
        Assert.All(t.Paragraphs, p => Assert.EndsWith("。", p));
        Assert.DoesNotContain("{", Whole(t));
        Assert.DoesNotContain("。。", Whole(t));
    }

    [Fact]
    public void 三種書都寫得出來_國家的不寫原因()
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var zm = new ZoneManager(seed);
            foreach (var c in zm.Cards!.Nations)
            {
                var t = Books.Write(zm, Books.OfNation, c.Nation.Id.ToString());
                IsClean(t);
                Assert.Equal($"{c.Nation.Name}遊記", t.Title);
                var why = c.Cause.Text.Replace("{foe}", c.Foe == "" ? "" : GameObjectFactory.NameOf(c.Foe));
                Assert.All(why.Split('，', '。').Where(s => s.Length > 4), s => Assert.DoesNotContain(s, Whole(t)));
                if (seed == 1 && c.Nation.Id < 2) output.WriteLine(Whole(t) + "\n");
            }
            foreach (var v in zm.Villages)
            {
                var t = Books.Write(zm, Books.OfVillage, $"{v.x}.{v.y}");
                IsClean(t);
                Assert.Contains(zm.NationAt(v.x, v.y).Name, t.Paragraphs[0]);
                if (seed == 1 && v == zm.Villages[1]) output.WriteLine(Whole(t) + "\n");
            }
            foreach (var group in zm.Facts.GroupBy(f => f.Group))
            {
                var t = Books.Write(zm, Books.OfHistory, group.Key);
                IsClean(t);
                Assert.Equal(group.Count(), t.Paragraphs.Count);
                if (seed == 1 && group.Key == zm.Ruins.All.First().Name) output.WriteLine(Whole(t) + "\n");
            }
        }
    }

    [Fact]
    public void 決定後不變_名稱改成書名_存讀檔後一樣()
    {
        var g = new GameState(3);
        var o = NewBook(g);
        Assert.Equal("舊書", o.Name);
        g.Perform(o, Book.Read);
        var book = o.GetPart<Book>()!;
        Assert.NotEqual("", book.Kind);
        var first = g.ReadBook(o)!;
        Assert.Equal($"《{first.Title}》", o.Name);
        TestData.Travel(g, g.World.Villages[1].x, g.World.Villages[1].y);
        Assert.Equal(Whole(first), Whole(g.ReadBook(o)!));

        var path = Path.GetTempFileName();
        try
        {
            SaveGame.Save(g, path);
            var again = SaveGame.Load(path)!;
            var same = again.Bag.Objects.Single(i => i.HasPart<Book>());
            Assert.Equal(o.Name, same.Name);
            Assert.Equal(Whole(first), Whole(again.ReadBook(same)!));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void 讀歷史記進日誌_讀村莊記得在哪()
    {
        var g = new GameState(4);
        var group = g.World.Ruins.All.First().Name;
        g.ReadBook(NewBook(g, Books.OfHistory, group));
        Assert.All(g.World.Facts.Where(f => f.Group == group), f => Assert.Contains(f.Id, g.KnownFacts));
        var known = g.KnownFacts.Count;
        var (x, y) = g.World.Villages[^1];
        Assert.False(g.KnowsVillage(x, y));
        g.ReadBook(NewBook(g, Books.OfVillage, $"{x}.{y}"));
        Assert.True(g.KnowsVillage(x, y));
        Assert.Equal(known, g.KnownFacts.Count);
    }

    [Fact]
    public void 沒有空格的世界只有歷史()
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var zm = new ZoneManager(seed);
            // 只有讀舊存檔時會設，外面改不到
            typeof(ZoneManager).GetProperty(nameof(ZoneManager.Plain))!.SetValue(zm, true);
            var ruins = zm.Ruins.All.SelectMany(r => new[] { r.Name, r.Kingdom.Name }).ToHashSet();
            for (var i = 0; i < 30; i++)
            {
                var v = zm.Villages[i % zm.Villages.Count];
                var pick = Books.Pick(zm, v.x, v.y, new Random(i))!.Value;
                Assert.Equal(Books.OfHistory, pick.Kind);
                Assert.Contains(pick.Subject, ruins);
                IsClean(Books.Write(zm, pick.Kind, pick.Subject));
            }
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 一疊只變讀的那一本_不同的書不疊(bool held)
    {
        var g = new GameState(5);
        var pile = GameObjectFactory.Create("OldBook");
        pile.GetPart<Stacker>()!.Count = 3;
        if (held) pile = g.Bag.Add(pile);
        else g.Zone.Add(pile, g.Player.X, g.Player.Y);
        g.Perform(pile, Book.Read);
        var all = (held ? g.Bag.Objects : g.Zone.ObjectsAt(g.Player.X, g.Player.Y)).Where(o => o.HasPart<Book>()).ToList();
        Assert.Equal(2, all.Count);
        Assert.Equal(1, pile.Count);
        Assert.StartsWith("《", pile.Name);
        Assert.Equal("舊書 x2", all.Single(o => o != pile).Name);

        // 同一國的兩個村莊書名一樣，內容不同
        var twin = g.World.Villages.GroupBy(v => g.World.NationAt(v.x, v.y)).First(n => n.Count() > 1).Take(2).ToList();
        var books = twin.Select(v => NewBook(g, Books.OfVillage, $"{v.x}.{v.y}")).ToList();
        Assert.NotSame(books[0], books[1]);
        Assert.False(books[0].SameAs(books[1]));
    }

    [Fact]
    [Trait("Speed", "Slow")]
    public void 一百個種子都讀得到_三種都會出現()
    {
        var kinds = new HashSet<string>();
        for (var seed = 1; seed <= 100; seed++)
        {
            var zm = new ZoneManager(seed);
            for (var i = 0; i < 6; i++)
            {
                var v = zm.Villages[i % zm.Villages.Count];
                var (kind, subject) = Books.Pick(zm, v.x, v.y, new Random(seed * 100 + i))!.Value;
                kinds.Add(kind);
                IsClean(Books.Write(zm, kind, subject));
            }
        }
        Assert.Equal(3, kinds.Count);
    }
}
