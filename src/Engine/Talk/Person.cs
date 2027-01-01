namespace FantasyExploration.Engine;

// 脾氣：同一件事，三種人講得不一樣（參考第三之書：同伴照性格對同一件委託各有反應）。每個人是哪一種用抽的，村長一定熱心
public enum Temper { Warm, Timid, Cool }

// 有名字、會說話的人
public sealed class Person : Part
{
    public string Name { get; set; } = "";
    public Temper Temper { get; set; }

    // 同一種話有好幾句時從第幾句開始；同一村的人各差一，才不會每個人都講一樣
    public int Voice { get; set; }

    // 跟冒險者說過話了沒有、聊過幾次「最近怎麼樣」、拒絕過現在這件事幾次
    public bool Met { get; set; }
    public int Chats { get; set; }
    public int Refused { get; set; }

    // 冒險者知道他叫什麼：說過話了，或手上的委託要找他（GameState.IsSought）。知道了到處都寫名字，不然寫「混血村民」
    internal bool Known => Met || Parent.FindGame()?.IsSought(Parent) == true;

    internal void Rename(string name) => Name = name;

    // 拒絕現在這件事；第一次是 true。答應了就重新算
    internal bool Refuse() => Refused++ == 0;
    internal void Agreed() => Refused = 0;

    // 脾氣第二次抽用的 salt，不動取名字的亂數
    public const int TemperSalt = 41;

    // 日子過得怎樣（WorldCards 的 life），那一國比較多哪種脾氣的人；沒有影響的是 null
    public static Temper? LeanOf(string? life) => life switch
    {
        "kind" or "fun" => Temper.Warm,
        "hard" or "risky" => Temper.Timid,
        "busy" or "tired" => Temper.Cool,
        _ => null,
    };

    // 一村還沒有名字的人各取一個不重複的；混血的隨父母哪一邊都可以。
    // 名字先避開 world 裡別處已經有人用的，那一族的名單用完了才會重複。
    // lean 是這一國比較多的脾氣：每個人多抽一次（用 temperRng），兩次有一次抽到就是
    public static void NamePeople(Zone zone, ZoneManager world, Random rng, Temper? lean = null, Random? temperRng = null)
    {
        var (used, voice) = (zone.AllObjects().Select(o => o.GetPart<Person>()?.Name).OfType<string>().ToHashSet(), rng.Next(60));
        var elsewhere = world.Zones.Values.SelectMany(z => z.Creatures).Select(o => o.GetPart<Person>()?.Name).OfType<string>().ToHashSet();
        foreach (var o in zone.AllObjects().Where(o => o.HasPart<Talker>() && !o.HasPart<Person>()).ToList())
        {
            var person = Give(o, used, elsewhere, voice++, rng);
            used.Add(person.Name);
            if (lean is { } more && (Temper)temperRng!.Next(3) == more && o.GetPart<Talker>() is { QuestGiver: false }) person.Temper = more;
        }
    }

    // 這個人的名字與脾氣；還沒有的（不是村莊生成的）當場取一個
    public static Person Of(GameObject o) => o.GetPart<Person>() ?? Give(o, Array.Empty<string>(), Array.Empty<string>(), o.X + o.Y, new Random(unchecked(o.X * 397 ^ o.Y * 7919 ^ (o.Zone?.WX ?? 0) * 31 ^ (o.Zone?.WY ?? 0))));

    private static Person Give(GameObject o, ICollection<string> used, ICollection<string> elsewhere, int voice, Random rng)
    {
        var species = o.GetPart<Species>();
        var race = species == null ? Races.All[0].Id : species.Race2.Length > 0 && rng.Next(2) == 0 ? species.Race2 : species.Race;
        var name = Names.Pick(Names.People(race), used, elsewhere, rng);
        var temper = (Temper)rng.Next(3);
        return o.AddPart(new Person { Name = name, Temper = o.GetPart<Talker>() is { QuestGiver: true } ? Temper.Warm : temper, Voice = voice });
    }
}
