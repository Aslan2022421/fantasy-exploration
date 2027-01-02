namespace FantasyExploration.Engine;

// 存檔寫的是第幾個，新的加在後面
public enum DeedKind { Lair, Big, Relic, Slay, Fetch, Site, Visit, Letter, Goods, Parcel, Gather }

// 冒險者做過、會傳出去的一件事：在哪一區、第幾回合，跟什麼怪物、地方、東西有關。存檔直接序列化
public sealed class Deed
{
    public DeedKind Kind { get; set; }
    public int WX { get; set; }
    public int WY { get; set; }
    public int Turn { get; set; }
    public string Foe { get; set; } = "";
    public string Place { get; set; } = "";
    public string Thing { get; set; } = "";

    // 替誰做的；空的當成首領
    public string Who { get; set; } = "";

    // 接續的委託，傳的時候有自己的句子（news. 後面的字）；沒有是空的
    public string Tale { get; set; } = "";

    // 送東西的：送到哪個聚落（中心那一區的編號）、誰收的，那裡也記得；不是送東西的、或別人代收的是空的
    public string To { get; set; } = "";
    public string Receiver { get; set; } = "";
}

// 傳聞（照 v0.1 的 rumors.js）：事情照走路的速度傳到別的村子，隔壁區以內像親眼看到，更遠是聽來的，聽來的有兩成說錯；
// 同一個人講同一件事永遠同一種說法
public sealed partial class GameState
{
    // 替聚落裡的人做的事
    public static bool IsChore(DeedKind kind) => kind is DeedKind.Slay or DeedKind.Fetch or DeedKind.Site or DeedKind.Letter or DeedKind.Goods or DeedKind.Parcel or DeedKind.Gather;

    // 走過一區要幾回合（一區的寬）、最遠傳幾區、一個人最多講幾件、聽來的說錯的機率（%）；後三個沿用 v0.1
    public const int NewsTurnsPerZone = Zone.Width, NewsZones = 8, NewsCount = 2, NewsWrongPercent = 20;

    public List<Deed> Deeds { get; } = new();

    internal void AddDeed(DeedKind kind, int wx, int wy, string foe = "", string place = "", string thing = "", string who = "", string tale = "", string to = "", string receiver = "")
    {
        Deeds.Add(new Deed { Kind = kind, WX = wx, WY = wy, Turn = (int)Actions.Turns, Foe = foe, Place = place, Thing = thing, Who = who, Tale = tale, To = to, Receiver = receiver });
        Remark($"mate.deed.{kind}", ("foe", foe), ("thing", thing), ("here", World.SpokenKind(wx, wy)));
    }

    // 打倒的是據點最後一隻，或是獨居的大傢伙（九頭蛇、山丘巨人）
    internal void KillDeeds(GameObject dead)
    {
        var lair = dead.Tags.GetValueOrDefault(LairBuilder.Tag) is { } id ? World.Lairs.All.FirstOrDefault(l => l.Id == id) : null;
        if (dead.HasTag("Solitary"))
            AddDeed(DeedKind.Big, lair?.WX ?? Zone.WX, lair?.WY ?? Zone.WY,
                lair != null && GreatBeasts.Find(World, lair.Id) is { } beast ? beast.Name : GameObjectFactory.NameOf(dead.Blueprint));
        else if (lair != null && !ClearedByMe(lair) && IsCleared(lair))
        {
            AddDeed(DeedKind.Lair, lair.WX, lair.WY, GameObjectFactory.NameOf(lair.Owner));
            LearnSolved(lair);
        }
    }

    // 據點是冒險者清掉的；獨居的看有沒有打倒那一隻
    public bool ClearedByMe(Lair lair) => Deeds.Any(d => d.Kind is DeedKind.Lair or DeedKind.Big && (d.WX, d.WY) == (lair.WX, lair.WY));

    // 遺物第一次進背包
    internal void RelicDeed(GameObject item)
    {
        if (item.GetPart<Relic>() is not { } relic || Deeds.Any(d => d.Kind == DeedKind.Relic && d.Place == relic.Ruin)) return;
        if (World.Ruins.All.FirstOrDefault(r => r.Name == relic.Ruin) is { } ruin) AddDeed(DeedKind.Relic, ruin.WX, ruin.WY, place: ruin.Name, thing: ruin.RelicName);
    }

    // 這一區的人現在聽說了哪幾件，最新的在前；how 是 seen、heard、wrong
    public List<(Deed Deed, string How)> NewsFor(Person who)
    {
        var heard = new List<(Deed, string)>();
        for (var i = Deeds.Count - 1; i >= 0 && heard.Count < NewsCount; i--)
        {
            var d = Deeds[i];
            // R24：第一次到某個村子只記進年表，不算村民會傳的事
            if (d.Kind == DeedKind.Visit) continue;
            // 送來這個聚落的，這裡的人也算親眼看到
            var arrived = CameHere(d);
            var away = arrived ? 0 : Math.Max(Math.Abs(d.WX - Zone.WX), Math.Abs(d.WY - Zone.WY));
            if (away > NewsZones || Actions.Turns < d.Turn + Math.Max(1, away) * NewsTurnsPerZone) continue;
            var chore = IsChore(d.Kind);
            // 替這個聚落做的事，在它的每一區都算親眼看到
            if (chore && (d.WX, d.WY) == HomeHere) away = 0;
            // 託你的那個人不會說「我最近心情很好」
            if (chore && away == 0 && (d.Who == "" ? who.Parent.GetPart<Talker>() is { QuestGiver: true } : who.Name == (arrived ? d.Receiver : d.Who))) continue;
            var how = chore ? (away == 0 ? "seen" : "heard") : away <= 1 ? "seen" : Percent(who.Voice, i) < NewsWrongPercent ? "wrong" : "heard";
            heard.Add((d, how));
        }
        return heard;
    }

    // 這一件是送來這個聚落的
    internal bool CameHere(Deed d) => d.To != "" && HomeHere is { } home && d.To == ZoneManager.MakeId(home.x, home.y, Zone.SurfaceZ);

    // 兩個整數算出固定的 0～99
    private static int Percent(int a, int b) => (int)(unchecked((uint)((a + 1) * 73856093 ^ (b + 1) * 19349663) * 2654435761u) >> 16) % 100;
}
