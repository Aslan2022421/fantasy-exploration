namespace FantasyExploration.Engine;

// 村裡的人跟誰有關係（G7）：配偶、戀人、朋友、對頭都是兩邊互相的，存對方編號。
// 兩個人之間最多一種關係，有配偶的人沒有戀人。只給對話與查看用，不影響好感與打鬥。
// R24：不再配「搬去別村的家人」（KinName／KinX／KinY 留著只為了讀舊存檔，不再寫入也不顯示）
public sealed class Relations : Part
{
    public string Spouse { get; set; } = "";
    public string Lover { get; set; } = "";
    public string Friend { get; set; } = "";
    public string Rival { get; set; } = "";
    public string KinName { get; set; } = "";
    public int KinX { get; set; } = -1;
    public int KinY { get; set; } = -1;

    // 關係種類與顯示用的名字
    public const string SpouseKind = "配偶", LoverKind = "戀人", FriendKind = "朋友", RivalKind = "對頭", KinKind = "家人";

    // 一村的人配好的關係；rng 用自己的，不動村子生成的亂數
    public const int Salt = 102, MarketSalt = 103;

    public static void Assign(Zone zone, ZoneManager zm, Random rng)
    {
        var people = zone.AllObjects().Where(o => o.HasPart<Talker>() && o.HasPart<Person>()).ToList();
        var relations = people.ToDictionary(o => o, o => o.GetPart<Relations>() ?? o.AddPart(new Relations()));
        foreach (var o in people) o.EnsureId();
        var n = people.Count;
        if (n >= 2)
        {
            // 每一種至少一對、大約每五到六個人多一對；人太少配不出來就少一種
            var pairs = Math.Max(1, n / 5);
            foreach (var kind in new[] { "Spouse", "Lover", "Friend", "Rival" }) Pair(people, rng, pairs, kind);
        }
    }

    // 打亂順序，前面的先挑後面第一個配得上的
    private static void Pair(List<GameObject> people, Random rng, int pairs, string kind)
    {
        var free = people.OrderBy(_ => rng.Next()).Where(o => kind != "Lover" || Get(o, "Spouse").Length == 0).ToList();
        while (pairs > 0 && free.Count > 1)
        {
            var a = free[0];
            free.RemoveAt(0);
            if (free.FirstOrDefault(o => !Related(a, o)) is not { } b) continue;
            free.Remove(b);
            Set(a, kind, b.Id.ToString());
            Set(b, kind, a.Id.ToString());
            pairs--;
        }
    }

    private static bool Related(GameObject a, GameObject b) =>
        a.GetPart<Relations>() is { } r && new[] { r.Spouse, r.Lover, r.Friend, r.Rival }.Contains(b.Id.ToString());

    private static string Get(GameObject o, string kind) => o.GetPart<Relations>() is not { } r ? "" : kind switch
    {
        "Spouse" => r.Spouse, "Lover" => r.Lover, "Friend" => r.Friend, _ => r.Rival,
    };

    private static void Set(GameObject o, string kind, string id)
    {
        var r = o.GetPart<Relations>() ?? o.AddPart(new Relations());
        switch (kind)
        {
            case "Spouse": r.Spouse = id; break;
            case "Lover": r.Lover = id; break;
            case "Friend": r.Friend = id; break;
            default: r.Rival = id; break;
        }
    }

    // 這個人的關係：種類、名字、在哪（「村裡西邊」，搬走的是「西邊的村子」）。查不到對方就不列
    public static List<Relative> Of(GameObject who)
    {
        var list = new List<Relative>();
        if (who.GetPart<Relations>() is not { } r) return list;
        string? NameOf(string id)
        {
            if (!int.TryParse(id, out var n) || n == 0) return null;
            return who.Zone!.AllObjects().FirstOrDefault(o => o.Id == n)?.GetPart<Person>()?.Name;
        }
        void Add(string kind, string id)
        {
            if (NameOf(id) is { } name) list.Add(new Relative(kind, name, Side(who.Zone!, n: int.Parse(id))));
        }
        Add(SpouseKind, r.Spouse);
        Add(LoverKind, r.Lover);
        Add(FriendKind, r.Friend);
        Add(RivalKind, r.Rival);
        // R24：舊存檔裡的家人（KinName、KinX、KinY）不再顯示
        return list;
    }

    private static string Side(Zone zone, int n)
    {
        var target = zone.AllObjects().First(o => o.Id == n);
        int dx = target.X - Zone.Width / 2, dy = target.Y - Zone.Height / 2;
        return dx == 0 && dy == 0 ? "村裡中央" : $"村裡{GameState.Compass(dx, dy)}邊";
    }
}

// 一個關係：配偶、戀人、朋友、對頭，或搬去別村的家人
public sealed record Relative(string Kind, string Name, string Where)
{
    // 配偶、戀人、搬走的家人算家裡的人；朋友與對頭只在查看時看得到
    public bool IsFamily => Kind is Relations.SpouseKind or Relations.LoverKind or Relations.KinKind;

    // 查看視窗寫的：「朋友艾達（村裡西邊）」「家人艾達（搬去西邊的村子）」
    public string Text => $"{Kind}{Name}（{(Kind == Relations.KinKind ? "搬去" : "")}{Where}）";
}
