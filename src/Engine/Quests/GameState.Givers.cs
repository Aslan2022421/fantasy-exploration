namespace FantasyExploration.Engine;

// 誰託哪一種事（使用者定：不只有首領會給任務，由碰到事情的人開口；design/PLAN.md「誰託哪一種」）。
// 一個聚落同時最多兩件，不同的人、不同種。開口的人都在聚落中心那一區，挑好就記著（Quest.GiverId），
// 問幾次、過幾天、存讀檔都是同一個人，直到接下、或那件事不成立了
public sealed partial class GameState
{
    public const int MostMatters = 2;

    // 挑誰開口用的亂數、跑腿的事打散順序用的亂數
    private const int GiverSalt = 125, ErrandSalt = 124;

    // 各聚落有人要託、還沒接的；拒絕了的接續也留在這裡（Quest.Declined）
    public List<Quest> Offers { get; } = new();

    // 這個聚落手上還沒結束的任務
    private IEnumerable<Quest> ActiveHere(string town) => ActiveQuests.Where(q => q.GiverZone == town);

    // 這個聚落現在有誰要託什麼。連同已經接下的最多兩件，不夠就補
    public List<Quest> OffersHere
    {
        get
        {
            if (!InSettlement) return new();
            var town = Town;
            var here = Offers.Where(q => q.GiverZone == town.Id && q.Declined == 0).ToList();
            foreach (var q in here.Where(q => !StillNeeded(q)).ToList())
            {
                here.Remove(q);
                if (q.Type.IsSequel(this, q)) Decline(q);
                else Offers.Remove(q);
            }
            var active = ActiveHere(town.Id).ToList();
            int Turn() => Quests.Where(q => q.GiverZone == town.Id).Concat(here).Count(q => !q.Type.IsSequel(this, q));
            while (here.Count + active.Count < MostMatters && active.Concat(here).ToList() is var others && (MakeFollowup(others) ?? MakeOffer(Turn(), others)) is { } made)
            {
                Offers.Add(made);
                here.Add(made);
            }
            foreach (var q in here) q.Id = Quests.Count + 1;
            return here;
        }
    }

    // 第 turn 件輪到什麼：照 QuestType.All 的順序，三分之一是找地點，託過事以後偶爾是有名字的巨獸，附近有狼與哥布林就是牠們，再來是跑腿的事
    private Quest? MakeOffer(int turn, List<Quest> others)
    {
        var town = Town;
        var r = new Random(unchecked(World.ZoneSeed(town.WX, town.WY, town.Z, GiverSalt) * 31 + turn * 7919));
        bool Free(QuestType type) => others.All(q => q.Type.Group != type.Group) && !Stopped(type);
        Quest? Given(Quest? q) => q != null && Entrust(q, others, r) ? q : null;
        foreach (var type in QuestType.All.Where(t => !t.IsErrand))
            if (Free(type) && Given(type.Offer(this, turn)) is { } made) return made;
        return MakeErrands(turn, Free).Select(Given).FirstOrDefault(q => q != null);
    }

    // 現在託得出來的跑腿的事，順序打散
    private IEnumerable<Quest?> MakeErrands(int turn, Func<QuestType, bool> free)
    {
        var r = new Random(unchecked(World.ZoneSeed(Town.WX, Town.WY, Town.Z, ErrandSalt) * 31 + turn * 7919));
        var types = QuestType.All.Where(t => t.IsErrand && !JustDone(t.Kind) && free(t)).ToArray();
        r.Shuffle(types);
        return types.Select(t => t.Make(this, r));
    }

    // 這個村子最近才託過這一種：做完、放棄、逾期的都算。隔的天數跟狼與哥布林一樣
    private bool JustDone(QuestKind kind) => Quests.Any(q => q.Kind == kind && q.TurnedIn && q.GiverZone == Town.Id && IsRecent(q.EndTurn));

    // 還沒接的那件事還在不在：開口的人還在、肯說話，那件事也還成立
    private bool StillNeeded(Quest q) => !Unreachable(q.GiverId) && q.Type.StillNeeded(this, q);

    // 照 PLAN 的表挑一個人開口；已經有事的人不再挑，沒有合適的人是 false
    private bool Entrust(Quest q, List<Quest> others, Random r)
    {
        // 國王在城堡那一區，不在中心
        var leader = LeaderOf(Town.WX, Town.WY);
        var folk = (leader == null || leader.Zone == Town ? Town.Creatures : Town.Creatures.Append(leader)).Where(o => o.HasPart<Talker>() && !o.IsDead && !o.IsCompanion && !IsHostile(o) && (o.Id == 0 || others.All(p => p.GiverId != o.Id))).ToList();
        var from = q.Type.Givers(this, q, folk);
        if (from.Count == 0) return false;
        // 收件人跟託的人不同名
        if (from.Where(o => Person.Of(o).Name != q.Receiver).ToList() is { Count: > 0 } apart) from = apart;
        var who = from[r.Next(from.Count)];
        q.GiverZone = Town.Id;
        SetGiver(q, who);
        q.Text += q.Type.Closing(q, q.Giver, VillageName(Town.WX, Town.WY));
        return true;
    }

    private static void SetGiver(Quest q, GameObject who) => (q.GiverId, q.Giver) = (who.EnsureId(), Person.Of(who).Name);

    // ---- 找誰 ----

    // 人不在了：死了，或成了冒險者的同伴。沒有記是誰託的（0）也當成不在，找首領
    internal bool Gone(int id) => PersonWith(id) == null;

    // 找不了這個人：不在了，或翻臉了不肯說話（使用者定：都由首領出面）
    private bool Unreachable(int id) => PersonWith(id) is not { } who || IsHostile(who);

    // 託的人找不了，出面的首領也翻臉了：沒有人可以回報，冒險者在任務頁就能放棄
    public bool NobodyToTell(Quest q) => Unreachable(q.GiverId) && LeaderAt(q.GiverZone) is { } leader && IsHostile(leader);

    // 那個聚落的首領；zone 是它中心那一區的編號
    private GameObject? LeaderAt(string zone) => LeaderOf(ZoneOf(zone).WX, ZoneOf(zone).WY);

    private GameObject? PersonWith(int id) => id == 0 ? null : World.Zones.Values.Select(z => z.CreatureWithId(id)).FirstOrDefault(o => o is { IsCompanion: false });

    // 要找的是 id 這個人、他那個聚落的中心是 zone。人不在了或翻臉了就由那裡的首領出面，首領也不在就中心那一區的誰都行
    private bool StandsFor(GameObject who, int id, string zone)
    {
        if (who.IsCompanion) return false;
        if (id != 0 && who.Id == id) return true;
        if (who.Zone is not { } at || !who.HasPart<Talker>() || at.Id != zone && !who.GetPart<Talker>()!.QuestGiver || !Unreachable(id)) return false;
        return LeaderAt(zone) is { } leader ? who == leader : at.Id == zone;
    }

    // 託這件事的人在哪；不在了是 null
    public GameObject? GiverOf(Quest q) => PersonWith(q.GiverId);

    // 這個人託的、還沒結束的；替不在了的人出面的也算
    public List<Quest> MattersOf(GameObject who) => ActiveQuests.Where(q => StandsFor(who, q.GiverId, q.GiverZone)).ToList();

    // 手上的委託要找這個人：託的人、收件人
    internal bool IsSought(GameObject who) => who.Id != 0 && ActiveQuests.Any(q => q.ReceiverId == who.Id || q.GiverId == who.Id);

    // 這個人想託你的事；沒有是 null
    public Quest? OfferOf(GameObject who) => who.Id == 0 && !InSettlement ? null : OffersHere.FirstOrDefault(q => q.GiverId != 0 && q.GiverId == who.Id);

    // 有事要託、或手上的事是他託的：重要地點清單列出來，也不能邀入隊
    public string MatterText(GameObject who) => MattersOf(who).FirstOrDefault() is { } q ? $"託了你「{q.Title}」" : OfferOf(who) != null ? "有事找人幫忙" : "";
}
