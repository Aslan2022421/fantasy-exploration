namespace FantasyExploration.Engine;

// 日誌裡玩家自己寫的一條：寫在哪一頁、什麼時候；寫在地點頁的記著是哪一區
public enum JournalPage { Places, Chronicle, Notes }

public sealed class JournalNote
{
    public JournalPage Page { get; set; }
    public string Text { get; set; } = "";
    public int Turn { get; set; }
    public int WX { get; set; }
    public int WY { get; set; }
}

// 日誌地點頁的一條；Category 是分類，Own 是玩家自己加的那一條，Marked 是世界地圖上標不標
public sealed record KnownPlace(string Id, string Category, string Name, int WX, int WY, bool Been, bool Marked, JournalNote? Own = null);

// 年表的一條，Own 是玩家自己加的那一條
public sealed record ChronicleEntry(int Turn, string Text, JournalNote? Own = null);

// 日誌（照 Qud 的 JournalScreen）：地點、史事（KnownHistory）、年表、筆記。
// 內容從知道的村莊、遺跡、據點與做過的事（Deeds）算出來，只有自己寫的和「世界地圖不標」的要存
public sealed partial class GameState
{
    public List<JournalNote> JournalNotes { get; } = new();

    // 世界地圖上不標的地點（KnownPlace.Id）
    public HashSet<string> HiddenPlaces { get; } = new();

    private static string PlaceId(string kind, int wx, int wy) => $"{kind}:{wx}.{wy}";

    internal bool IsMarked(string kind, int wx, int wy) => !HiddenPlaces.Contains(PlaceId(kind, wx, wy));

    internal IEnumerable<JournalNote> NotesOn(JournalPage page) => JournalNotes.Where(n => n.Page == page);

    // 照分類；同一類裡有標的、還沒去過的在前（照 Qud 的 GetRawEntriesFor）
    public List<KnownPlace> KnownPlaces()
    {
        KnownPlace Place(string kind, string category, string name, int wx, int wy, JournalNote? own = null) =>
            new(PlaceId(kind, wx, wy), category, name, wx, wy, kind == "Village" ? VisitedVillage(wx, wy) : VisitedZone(wx, wy), IsMarked(kind, wx, wy), own);
        return World.Villages.Where(v => KnowsVillage(v.x, v.y)).Select(v => Place("Village", ZoneManager.AnyName, VillageName(v.x, v.y), v.x, v.y))
            .Concat(World.Ruins.All.Where(r => KnowsRuin(r.WX, r.WY)).Select(r => Place("Ruin", "遺跡", r.Name, r.WX, r.WY)))
            .Concat(World.Lairs.All.Where(l => KnowsLair(l.WX, l.WY)).Select(l => Place("Lair", "據點", LairName(l), l.WX, l.WY)))
            .Concat(NotesOn(JournalPage.Places).Select(n => Place("Own", "自己記的", n.Text, n.WX, n.WY, n)))
            .GroupBy(p => p.Category).SelectMany(g => g.OrderByDescending(p => p.Marked).ThenBy(p => p.Been).ThenBy(p => p.Name, StringComparer.Ordinal)).ToList();
    }

    public void ToggleMark(KnownPlace place)
    {
        if (!HiddenPlaces.Remove(place.Id)) HiddenPlaces.Add(place.Id);
        RefreshWorldMap();
    }

    // 從早到晚
    public List<ChronicleEntry> Chronicle() => Deeds.Select(d => new ChronicleEntry(d.Turn, DeedText(d)))
        .Concat(NotesOn(JournalPage.Chronicle).Select(n => new ChronicleEntry(n.Turn, $"{DateOf(n.Turn)}，{n.Text}", n))).OrderBy(e => e.Turn).ToList();

    public List<JournalNote> OwnNotes() => NotesOn(JournalPage.Notes).ToList();

    private string DeedText(Deed d) => $"{DateOf(d.Turn)}，你" + d.Kind switch
    {
        DeedKind.Lair => $"清掉了{d.Foe}的據點。",
        DeedKind.Big => $"打倒了{d.Foe}。",
        DeedKind.Relic => $"在{d.Place}找到了{d.Thing}。",
        DeedKind.Slay => $"替{VillageName(d.WX, d.WY)}對付了{d.Foe}。",
        DeedKind.Site => $"替{VillageName(d.WX, d.WY)}找到了{d.Place}。",
        DeedKind.Letter => $"替{VillageName(d.WX, d.WY)}把信送到了{d.Place}。",
        DeedKind.Goods => $"替{VillageName(d.WX, d.WY)}把一箱{d.Thing}送到了{d.Place}。",
        DeedKind.Parcel => $"替{VillageName(d.WX, d.WY)}把{d.Thing}送到了{d.Place}。",
        DeedKind.Gather => $"替{VillageName(d.WX, d.WY)}找來了{d.Thing}。",
        DeedKind.Visit => $"第一次來到{d.Place}。",
        _ => $"替{VillageName(d.WX, d.WY)}找回了{d.Thing}。",
    };

    public string DateOf(int turn)
    {
        var at = Calendar.At(World.WorldSeed, turn);
        return $"{at.Year} 年 {at.DateText}";
    }

    // 自己寫一條；寫在地點頁的記的是現在這一區
    public void WriteJournal(JournalPage page, string text)
    {
        if (text.Trim() is not { Length: > 0 } line) return;
        const int size = ZoneManager.ZonesPerCell;
        var (wx, wy) = OnWorldMap ? (Player.X * size + size / 2, Player.Y * size + size / 2) : (Zone.WX, Zone.WY);
        JournalNotes.Add(new JournalNote { Page = page, Text = line, Turn = (int)TurnsSurvived, WX = wx, WY = wy });
        RefreshWorldMap();
    }

    public void EraseJournal(JournalNote note)
    {
        JournalNotes.Remove(note);
        RefreshWorldMap();
    }

    // ---- 記進日誌時的提示（Qud 的 JournalMapNote.Reveal、OptionPopupJournalNote）：畫面問這次多記了什麼 ----

    private HashSet<string>? noted;
    private int notedCount;

    private int LearnedCount => KnownVillages.Count + KnownRuins.Count + KnownLairs.Count + KnownFacts.Count;

    // 聽來的才提示：走到那裡自己看到的村莊與據點不算，遺跡第一次走進去也算（照引擎記進 KnownRuins 的時候）
    private bool IsHeard(KnownPlace p) => p.Category switch
    {
        ZoneManager.AnyName => !p.Been && KnownVillages.Contains($"{p.WX}.{p.WY}"),
        "據點" => !p.Been,
        "遺跡" => true,
        _ => false,
    };

    // 上次問過之後新記下的，一條一句；地點另外寫進訊息紀錄（史事在 Learn 寫過了）。第一次問只記下現在有哪些
    public List<string> NewJournalEntries()
    {
        if (noted != null && LearnedCount == notedCount) return new();
        var before = noted;
        var (places, facts) = NoteAll();
        if (before == null) return new();
        var lines = places.Where(p => !before.Contains(p.Id)).Select(p => $"你在日誌的「地點 > {p.Category}」記下{p.Name}的位置。").ToList();
        foreach (var line in lines) Log.Add(line);
        lines.AddRange(facts.Where(f => !before.Contains(f.Id)).GroupBy(f => f.Group).Select(g => LearnedText(g.Key)));
        return lines;
    }

    // 現在知道的都當成已經提示過
    private (List<KnownPlace> Places, List<Fact> Facts) NoteAll()
    {
        var places = KnownPlaces().Where(IsHeard).ToList();
        var facts = AllFacts.Where(f => KnownFacts.Contains(f.Id)).ToList();
        noted = places.Select(p => p.Id).Concat(facts.Select(f => f.Id)).ToHashSet();
        notedCount = LearnedCount;
        return (places, facts);
    }

    // 一次記下很多的時候（測試模式打開整張地圖）不提示
    internal void SkipJournalNews() => NoteAll();

    internal static string LearnedText(string group) => $"你在日誌的「史事」記下{group}的一段往事。";
}
