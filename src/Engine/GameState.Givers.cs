namespace FantasyExploration.Engine;

// 誰託哪一種事（使用者定：不只有村長會給任務，由碰到事情的人開口；design/PLAN.md「誰託哪一種」）。
// 一個聚落同時最多兩件，不同的人、不同種。開口的人都在聚落中心那一區，挑好就記著（Quest.GiverId），
// 問幾次、過幾天、存讀檔都是同一個人，直到接下、或那件事不成立了
public sealed partial class GameState
{
    public const int MostMatters = 2;

    // 挑誰開口用的亂數
    private const int GiverSalt = 125;

    // 各聚落有人要託、還沒接的
    public List<Quest> Offers { get; } = new();

    // 冒險者在哪個聚落，就是它中心那一區（郊外與市集也算那個聚落的）；野外就是這一區自己
    private Zone Town => !Zone.IsWorldMap && World.SettlementAt(Zone.WX, Zone.WY) is { } s ? World.GetZone(s.Home.x, s.Home.y, Zone.SurfaceZ) : Zone;

    public bool InSettlement => !Zone.IsWorldMap && World.SettlementAt(Zone.WX, Zone.WY) != null;

    // 這個聚落手上還沒結束的任務
    private IEnumerable<Quest> ActiveHere(string town) => Quests.Where(q => !q.TurnedIn && q.GiverZone == town);

    // 這個聚落現在有誰要託什麼。連同已經接下的最多兩件，不夠就補
    public List<Quest> OffersHere
    {
        get
        {
            if (!InSettlement) return new();
            var town = Town;
            Offers.RemoveAll(q => q.GiverZone == town.Id && !StillNeeded(q));
            var here = Offers.Where(q => q.GiverZone == town.Id).ToList();
            var active = ActiveHere(town.Id).ToList();
            var done = Quests.Count(q => q.GiverZone == town.Id);
            while (here.Count + active.Count < MostMatters && MakeOffer(done + here.Count, active.Concat(here).ToList()) is { } made)
            {
                Offers.Add(made);
                here.Add(made);
            }
            foreach (var q in here) q.Id = Quests.Count + 1;
            return here;
        }
    }

    // 同一種只算一件：狼、偷東西、偵查合起來是一種（IntrudersNear 也是合起來算）
    private static string GroupOf(Quest q) => q.Word is "slay" or "scout" or "fetch" ? "intruder" : q.Word;

    // 第 turn 件輪到什麼：三分之一是找地點，託過事以後偶爾是有名字的巨獸，附近有狼與哥布林就是牠們，再來是跑腿的事
    private Quest? MakeOffer(int turn, List<Quest> others)
    {
        var town = Town;
        var r = new Random(unchecked(World.ZoneSeed(town.WX, town.WY, town.Z, GiverSalt) * 31 + turn * 7919));
        bool Free(string group) => others.All(q => GroupOf(q) != group);
        Quest? Given(Quest? q) => q != null && Entrust(q, others, r) ? q : null;
        if (Free("site") && Given(OfferSite(turn)) is { } site) return site;
        if (Free("great") && Quests.Any(q => q.GiverZone == town.Id) && Given(OfferGreatBeast(turn)) is { } beast) return beast;
        if (Free("intruder") && Given(OfferIntruders(turn)) is { } intruders) return intruders;
        return OfferErrands(turn, Free).Select(Given).FirstOrDefault(q => q != null);
    }

    // 還沒接的那件事還在不在：開口的人還在，狼與哥布林還有來源，巨獸還活著而且沒拒絕過
    private bool StillNeeded(Quest q)
    {
        // 第 51 版以前只有村長會託
        if (q.GiverId == 0 && ElderOf(Town) is { } elder) SetGiver(q, elder);
        if (Gone(q.GiverId)) return false;
        return GroupOf(q) switch
        {
            "intruder" => IntrudersNear().Contains(q.Kind == QuestKind.Fetch ? Goblin : q.Target),
            "great" => !IsSlain(q.SiteId) && Town.CreatureWithId(q.GiverId)?.GetPart<Person>() is not { Refused: > 0 },
            _ => true,
        };
    }

    // 照 PLAN 的表挑一個人開口；已經有事的人不再挑，沒有合適的人是 false
    private bool Entrust(Quest q, List<Quest> others, Random r)
    {
        var folk = Town.Creatures.Where(o => o.HasPart<Talker>() && !o.IsDead && !o.IsCompanion && !IsHostile(o) && (o.Id == 0 || others.All(p => p.GiverId != o.Id))).ToList();
        List<GameObject> Those(Func<GameObject, bool> which) => folk.Where(which).ToList();
        bool Villager(GameObject o) => o.Blueprint == "Villager";
        bool Elder(GameObject o) => o.GetPart<Talker>()!.QuestGiver;
        List<GameObject> Keeper(string blueprint) => Those(o => o.Blueprint == blueprint) is { Count: > 0 } keepers ? keepers : Those(Villager);
        var from = q.Word switch
        {
            "scout" or "great" => Those(Elder),
            "site" => Those(o => Elder(o) || Villager(o)),
            "parcel" => Those(o => Villager(o) || IsMaker(o)),
            "goods" => Keeper(VillageTrades.SellerOf(World, Town.WX, Town.WY, q.Item)),
            "gather" => Keeper(IsOre(q.Item) ? "Blacksmith" : "Apothecary"),
            _ => Those(Villager),
        };
        if (from.Count == 0) return false;
        var who = from[r.Next(from.Count)];
        q.GiverZone = Town.Id;
        SetGiver(q, who);
        var name = $"{q.Giver}（{who.Name}）";
        q.Text += q.IsDelivery ? $"是{name}託的。" : q.Kind == QuestKind.Site ? $"找到以後，回{VillageName(Town.WX, Town.WY)}告訴{name}。" : $"做完回去告訴{name}。";
        return true;
    }

    // 做東西的人：鐵匠、木匠、皮匠
    public static bool IsMaker(GameObject o) => o.Blueprint is "Blacksmith" or "Carpenter" or "Tanner";

    private static void SetGiver(Quest q, GameObject who) => (q.GiverId, q.Giver) = (who.EnsureId(), Person.Of(who).Name);

    private static GameObject? ElderOf(Zone zone) => zone.Creatures.FirstOrDefault(o => !o.IsDead && !o.IsCompanion && o.GetPart<Talker>() is { QuestGiver: true });

    // ---- 找誰 ----

    // 人不在了：死了，或成了冒險者的同伴。舊存檔的任務沒有記是誰託的，也當成不在，找村長
    private bool Gone(int id) => PersonWith(id) == null;

    private GameObject? PersonWith(int id) => id == 0 ? null : World.Zones.Values.Select(z => z.CreatureWithId(id)).FirstOrDefault(o => o is { IsCompanion: false });

    // 要找的是 id 這個人、他在 zone 那一區。人不在了就由那一區的村長出面，村長也不在就誰都行
    private bool StandsFor(GameObject who, int id, string zone)
    {
        if (who.IsCompanion) return false;
        if (id != 0 && who.Id == id) return true;
        if (who.Zone?.Id != zone || !who.HasPart<Talker>() || !Gone(id)) return false;
        return ElderOf(who.Zone) is not { } elder || who == elder;
    }

    // 託這件事的人在哪；不在了是 null
    public GameObject? GiverOf(Quest q) => PersonWith(q.GiverId);

    // 這個人託的、還沒結束的；替不在了的人出面的也算
    public List<Quest> MattersOf(GameObject who) => Quests.Where(q => !q.TurnedIn && StandsFor(who, q.GiverId, q.GiverZone)).ToList();

    // 這個人想託你的事；沒有是 null
    public Quest? OfferOf(GameObject who) => who.Id == 0 && !InSettlement ? null : OffersHere.FirstOrDefault(q => q.GiverId != 0 && q.GiverId == who.Id);

    // 有事要託、或手上的事是他託的：重要地點清單列出來，也不能邀入隊
    public string MatterText(GameObject who) => MattersOf(who).FirstOrDefault() is { } q ? $"託了你「{q.Title}」" : OfferOf(who) != null ? "有事找人幫忙" : "";
}
