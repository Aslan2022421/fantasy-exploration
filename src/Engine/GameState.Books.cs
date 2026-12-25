namespace FantasyExploration.Engine;

// 讀書
public sealed partial class GameState
{
    // 挑寫的是哪一本用的亂數
    private const int BookSalt = 39;

    // 讀一本書，回傳書名與內容。第一次讀時決定寫的是什麼，名稱改成書名；一疊的只有拿來讀的那一本變。
    // 歷史記進日誌，村莊的位置標在世界地圖上。不花時間（照 Read）
    public BookText? ReadBook(GameObject o)
    {
        if (o.GetPart<Book>() is not { } book) return null;
        if (book.Kind == "" && !Decide(o, book))
        {
            Log.Add("書裡的字已經看不清楚了。");
            return null;
        }
        var text = Books.Write(World, book.Kind, book.Subject);
        if (book.Kind == Books.OfHistory)
            foreach (var fact in World.Facts.Where(f => f.Group == book.Subject).OrderBy(f => f.Year).ToList()) Learn(fact);
        if (book.Kind == Books.OfVillage) KnownVillages.Add(book.Subject);
        return text;
    }

    private bool Decide(GameObject o, Book book)
    {
        var zone = o.GroundSpot()?.zone ?? Zone;
        var rng = new Random(Mix(World.ZoneSeed(zone.WX, zone.WY, zone.Z, BookSalt), o.EnsureId()));
        if (Books.Pick(World, zone.WX, zone.WY, rng) is not { } pick) return false;
        var rest = o.Count > 1 ? o.Split(o.Count - 1) : null;
        (book.Kind, book.Subject) = pick;
        o.GetPart<Render>()!.DisplayName = $"《{Books.Write(World, book.Kind, book.Subject).Title}》";
        // 改完才放回去，才不會又併成一疊
        if (rest == null) return true;
        if (o.Zone is { } ground) ground.Add(rest, o.X, o.Y);
        else Bag.Add(rest);
        return true;

        static int Mix(int seed, int id) => unchecked(seed * 31 + id * 7919);
    }
}
