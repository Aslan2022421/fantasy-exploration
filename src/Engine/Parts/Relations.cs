namespace FantasyExploration.Engine;

// 村裡的人跟誰有關係（G7）：配偶、戀人、朋友、對頭都是兩邊互相的，存對方編號；家人是搬去別村的親人，記名字與村莊座標。
// 只給對話與查看用，不影響好感與打鬥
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
            // 每一種至少一對、大約每五到六個人多一對；四種各從不同的位置開始配，才不會全是同一對
            var pairs = Math.Max(1, n / 5);
            Pair(people, rng, 0, pairs, "Spouse");
            Pair(people, rng, 1, pairs, "Lover");
            Pair(people, rng, 2, pairs, "Friend");
            Pair(people, rng, 3, pairs, "Rival");
        }
        var home = zm.HomeOf(zone.WX, zone.WY) ?? (zone.WX, zone.WY);
        var others = zm.Villages.Where(v => v != home).ToList();
        if (others.Count == 0) return;
        foreach (var o in people)
        {
            var part = relations[o];
            // 一半的人有家人搬去別的村子；名字跟本人同一族
            if (rng.Next(2) == 0) continue;
            var who = o.GetPart<Species>();
            var names = Names.People(who == null ? Races.All[0].Id : who.Race2.Length > 0 && rng.Next(2) == 0 ? who.Race2 : who.Race);
            var used = people.Select(p => p.GetPart<Person>()!.Name).ToHashSet();
            part.KinName = Names.Pick(names, used, rng);
            var (wx, wy) = others[rng.Next(others.Count)];
            (part.KinX, part.KinY) = (wx, wy);
        }
    }

    private static void Pair(List<GameObject> people, Random rng, int shift, int pairs, string kind)
    {
        var order = people.OrderBy(_ => rng.Next()).ToList();
        for (var i = 0; i < pairs && i * 2 + 1 < order.Count; i++)
        {
            var a = order[(i * 2 + shift) % order.Count];
            var b = order[(i * 2 + 1 + shift) % order.Count];
            if (a == b) continue;
            if (Get(a, kind).Length > 0 || Get(b, kind).Length > 0) continue;
            Set(a, kind, b.Id.ToString());
            Set(b, kind, a.Id.ToString());
        }
    }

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

    // 這個人的關係：種類、名字、在哪（村裡哪一邊，或搬去哪裡）。查不到對方就不列
    public static List<Relative> Of(GameState game, GameObject who)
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
        if (r.KinName.Length > 0 && r.KinX >= 0) list.Add(new Relative(KinKind, r.KinName, game.VillageName(r.KinX, r.KinY)));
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
public sealed record Relative(string Kind, string Name, string Where);
