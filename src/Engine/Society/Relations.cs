namespace FantasyExploration.Engine;

// 村裡的人跟誰有關係（G7）：配偶、戀人、朋友、對頭都是兩邊互相的，存對方編號。
// 兩個人之間最多一種關係，有配偶的人沒有戀人。不影響好感與打鬥，冒險者也看不到；看到有人死了的時候，跟死者有關係的人先開口。
public sealed class Relations : Part
{
    public string Spouse { get; set; } = "";
    public string Lover { get; set; } = "";
    public string Friend { get; set; } = "";
    public string Rival { get; set; } = "";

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
}
