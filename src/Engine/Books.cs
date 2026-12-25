namespace FantasyExploration.Engine;

// 一本書的書名與內容，一段一個字串
public sealed record BookText(string Title, IReadOnlyList<string> Paragraphs);

// 書的內容：寫的都是這個世界真的有的地方與事，照 WorldCards 與史事寫出來
public static class Books
{
    // Subject 分別是國家的編號、村莊的區「wx.wy」、史事的 Group
    public const string OfNation = "Nation", OfVillage = "Village", OfHistory = "History";

    // 書裡會寫到幾格世界地圖以內的遺跡
    private const int RuinCells = 8;

    public static BookText Write(ZoneManager zm, string kind, string subject) => kind switch
    {
        OfNation => WriteNation(zm.Cards!.Nations[int.Parse(subject)]),
        OfVillage => WriteVillage(zm, VillageOf(subject)),
        OfHistory => new($"{subject}史", zm.Facts.Where(f => f.Group == subject).OrderBy(f => f.Year).Select(f => f.Text).ToList()),
        _ => throw new InvalidOperationException($"不認得的書 {kind}"),
    };

    public static (int x, int y) VillageOf(string subject)
    {
        var at = subject.Split('.').Select(int.Parse).ToArray();
        return (at[0], at[1]);
    }

    // 麻煩的原因不寫，那是玩家要自己查的
    private static BookText WriteNation(NationCard c)
    {
        var turns = c.Danger.Mood * c.Life.Mood < 0;
        return new($"{c.Nation.Name}遊記", new[]
        {
            $"{c.Found.Text}。",
            $"{c.Danger.Text}{(turns ? "，不過" : "。")}{c.Life.Text}。",
            $"大家都盼著{c.Hope.Text.Replace("{foe}", c.Foe == "" ? "" : GameObjectFactory.NameOf(c.Foe))}，可是{c.But.Text}。",
        });
    }

    private static BookText WriteVillage(ZoneManager zm, (int x, int y) at)
    {
        var card = zm.Cards!.Village(at.x, at.y)!;
        var nation = card.Nation.Nation;
        var (dx, dy) = (at.x / ZoneManager.ZonesPerCell - nation.Capital.x, at.y / ZoneManager.ZonesPerCell - nation.Capital.y);
        return new($"{nation.Name}村莊記", new[]
        {
            (dx, dy) == (0, 0) ? $"這個村莊在{nation.Name}的首都。" : $"這個村莊在{nation.Name}，從首都往{GameState.Compass(dx, dy)}走。",
            card.Where.Text.Replace("{land}", GameObjectFactory.NameOf(zm.TerrainAt(at.x, at.y))) + card.Place.Text,
        });
    }

    // 在那一區讀到的是哪一本：國家、村莊、歷史機會相同，沒有內容可寫的不選。這個世界沒有東西可寫是 null
    public static (string Kind, string Subject)? Pick(ZoneManager zm, int wx, int wy, Random rng)
    {
        var kinds = new List<(string Kind, List<string> Subjects)>();
        if (zm.Cards != null)
        {
            var nation = zm.NationAt(wx, wy);
            kinds.Add((OfNation, new() { nation.Id.ToString() }));
            kinds.Add((OfVillage, zm.Villages.Where(v => zm.NationAt(v.x, v.y) == nation).Select(v => $"{v.x}.{v.y}").ToList()));
        }
        kinds.Add((OfHistory, Histories(zm, wx, wy)));
        kinds.RemoveAll(k => k.Subjects.Count == 0);
        if (kinds.Count == 0) return null;
        var (kind, subjects) = kinds[rng.Next(kinds.Count)];
        return (kind, subjects[rng.Next(subjects.Count)]);
    }

    // 這一國的歷史、附近的遺跡和它們的古國。舊存檔的世界附近沒有遺跡時，寫最近的那一座，書才不會是空的
    private static List<string> Histories(ZoneManager zm, int wx, int wy)
    {
        const int size = ZoneManager.ZonesPerCell;
        int Away(Ruin r) => Math.Max(Math.Abs(r.WX / size - wx / size), Math.Abs(r.WY / size - wy / size));
        var ruins = zm.Ruins.All.OrderBy(Away).ThenBy(r => (r.WX, r.WY)).ToList();
        var near = ruins.Where(r => Away(r) <= RuinCells).ToList();
        if (near.Count == 0 && zm.Cards == null) near = ruins.Take(1).ToList();
        var groups = near.SelectMany(r => new[] { r.Name, r.Kingdom.Name }).ToList();
        if (zm.Cards != null) groups.Add(zm.NationAt(wx, wy).Name);
        var written = zm.Facts.Select(f => f.Group).ToHashSet();
        return groups.Distinct().Where(written.Contains).ToList();
    }
}
